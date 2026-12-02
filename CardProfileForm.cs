using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;

namespace KtelStudentCards;

/// <summary>
/// Card layout editor. The layout (fields, card size) belongs to a card template and is the same for every printer.
/// The printer section keeps a separate correction (X/Y, rotation, paper tray) for each printer.
/// </summary>
internal sealed class CardProfileForm : Form
{
    private sealed record FieldListItem(CardFieldPlacement Placement, string Label)
    {
        public override string ToString() => Label;
    }

    private const string DefaultSourceText = "Προεπιλεγμένη τροφοδοσία";

    private readonly SchoolData school;
    private readonly Action persist;
    private readonly CardTemplate template;
    private readonly Dictionary<string, PrinterCalibration> calibrations;
    private readonly string originalCarrier;
    private readonly CardCanvas canvas;
    private readonly ListBox fieldList = new() { Dock = DockStyle.Fill, IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 42 };
    private readonly ComboBox samplePicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private readonly Label warningLabel = new() { AutoSize = false, Dock = DockStyle.Fill, Tag = "warning", Visible = false };
    private readonly Panel advancedPanel = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly ContextMenuStrip fieldMenu = new();
    private RowStyle? warningRow;
    private readonly NumericUpDown xInput = Number(0, 300, 1, 0.5m);
    private readonly NumericUpDown yInput = Number(0, 300, 1, 0.5m);
    private readonly NumericUpDown fontInput = Number(4, 24, 1, 0.5m);
    private readonly NumericUpDown widthInput = Number(50, 300, 1, 0.5m);
    private readonly NumericUpDown heightInput = Number(30, 300, 1, 0.5m);
    private readonly NumericUpDown offsetXInput = Number(-20, 20, 1, 0.5m);
    private readonly NumericUpDown offsetYInput = Number(-20, 20, 1, 0.5m);
    private readonly CheckBox boldInput = new() { Text = "Έντονα", AutoSize = true };
    private static readonly int[] Rotations = [0, 90, 180, 270];
    private readonly ComboBox rotateInput = CreateRotationPicker();

    // Filled when the form is created, before the first printer is selected (which sets SelectedIndex).
    private static ComboBox CreateRotationPicker()
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        foreach (var r in Rotations)
            combo.Items.Add(r switch
            {
                90 => "Στροφή 90° δεξιά (η κάρτα μπαίνει όρθια)",
                180 => "Ανάποδα 180° (τα στοιχεία βγαίνουν ανάποδα)",
                270 => "Στροφή 90° αριστερά (η κάρτα μπαίνει όρθια)",
                _ => "Χωρίς περιστροφή"
            });
        return combo;
    }
    private readonly ComboBox printerPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox paperSourcePicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox carrierInput = new() { Dock = DockStyle.Fill, PlaceholderText = "π.χ. ΚΤΕΛ ΣΑΜΟΥ" };
    private readonly TextBox nameInput = new() { Dock = DockStyle.Fill };
    private readonly Label statusLabel = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private string currentPrinter = "";
    private bool loading;
    private bool dirty;
    private bool saved;

    public CardProfileForm(SchoolData school, CardTemplate source, Action persist)
    {
        this.school = school; this.persist = persist;
        template = source.Clone();
        calibrations = school.Printers.ToDictionary(p => p.PrinterName, p => p.Clone(), StringComparer.OrdinalIgnoreCase);
        originalCarrier = school.CarrierName;
        Ui.Prepare(this, "layout");
        Text = $"Διάταξη κάρτας — {template.Name}"; Width = 1300; Height = 820;
        MinimumSize = new Size(980, 620); StartPosition = FormStartPosition.CenterParent;

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, FixedPanel = FixedPanel.Panel2 };
        canvas = new CardCanvas(template, school) { Dock = DockStyle.Fill, Margin = new Padding(8) };
        split.Panel1.Padding = new Padding(8); split.Panel1.Controls.Add(canvas);
        var sampleBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Padding = new Padding(4, 2, 4, 6) };
        sampleBar.Controls.Add(new Label { Text = "Προβολή με τα στοιχεία του μαθητή:", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        sampleBar.Controls.Add(samplePicker);
        split.Panel1.Controls.Add(sampleBar);
        split.Panel2.Padding = new Padding(8);
        Controls.Add(split);
        Load += (_, _) =>
        {
            try { split.Panel2MinSize = 440; split.SplitterDistance = Math.Max(320, split.Width - 470); } catch (Exception) { /* keep default layout */ }
            canvas.Focus();
        };
        BuildControls(split.Panel2);
        PopulateFields(); PopulateSamples(); PopulatePrinters(); UpdateWarnings();
        fieldList.DrawItem += DrawFieldItem;
        samplePicker.SelectedIndexChanged += (_, _) => { canvas.PreviewStudent = (samplePicker.SelectedItem as SampleItem)?.Student; canvas.Invalidate(); fieldList.Invalidate(); };

        printerPicker.SelectedIndexChanged += (_, _) => SwitchPrinter();
        paperSourcePicker.SelectedIndexChanged += (_, _) => { if (!loading) { Calibration.PaperSourceName = SelectedSource(); MarkDirty(); } };
        canvas.FieldSelected += i => { if (i >= 0 && i < fieldList.Items.Count) fieldList.SelectedIndex = i; };
        canvas.FieldMoved += SyncMovedField;
        fieldList.SelectedIndexChanged += (_, _) => SelectField();
        xInput.ValueChanged += (_, _) => UpdatePlacement(); yInput.ValueChanged += (_, _) => UpdatePlacement();
        fontInput.ValueChanged += (_, _) => UpdatePlacement(); boldInput.CheckedChanged += (_, _) => UpdatePlacement();
        widthInput.ValueChanged += (_, _) => { if (!loading) { template.WidthMm = (double)widthInput.Value; MarkDirty(); } };
        heightInput.ValueChanged += (_, _) => { if (!loading) { template.HeightMm = (double)heightInput.Value; MarkDirty(); } };
        offsetXInput.ValueChanged += (_, _) => { if (!loading) { Calibration.OffsetXmm = (double)offsetXInput.Value; MarkDirty(); } };
        offsetYInput.ValueChanged += (_, _) => { if (!loading) { Calibration.OffsetYmm = (double)offsetYInput.Value; MarkDirty(); } };
        rotateInput.SelectedIndexChanged += (_, _) => { if (!loading && rotateInput.SelectedIndex >= 0) { Calibration.Rotation = Rotations[rotateInput.SelectedIndex]; MarkDirty(); } };
        carrierInput.TextChanged += (_, _) => { if (!loading) { school.CarrierName = carrierInput.Text; MarkDirty(); } };
        nameInput.TextChanged += (_, _) => { if (!loading) { template.Name = nameInput.Text.Trim(); Text = $"Διάταξη κάρτας — {template.Name}"; MarkDirty(); } };
        FormClosing += OnFormClosing;
        SelectField();
        UpdateStatus();
    }

    private PrinterCalibration Calibration
    {
        get
        {
            if (!calibrations.TryGetValue(currentPrinter, out var calibration))
                calibrations[currentPrinter] = calibration = new PrinterCalibration { PrinterName = currentPrinter };
            return calibration;
        }
    }

    private PrinterCalibration CalibrationFor(string printer) =>
        calibrations.TryGetValue(printer, out var c) ? c : new PrinterCalibration { PrinterName = printer };

    private void BuildControls(Control parent)
    {
        static TableLayoutPanel Column() => new() { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6), AutoScroll = true };
        static void Row(TableLayoutPanel layout, Control control, SizeType type, float height)
        {
            layout.RowStyles.Add(new RowStyle(type, height));
            control.Dock = control.Dock == DockStyle.None ? DockStyle.Fill : control.Dock;
            layout.Controls.Add(control, 0, layout.RowStyles.Count - 1);
        }

        // ── Tab 1: fields ──
        var fields = Column();
        Row(fields, new Label { Text = "① Επιλέξτε ένα πεδίο (στη λίστα ή πάνω στην κάρτα)  ② σύρετέ το πάνω στη γραμμή του  ③ «Αποθήκευση».", Tag = "muted", AutoSize = false }, SizeType.Absolute, 40);
        Row(fields, warningLabel, SizeType.Absolute, 0);
        warningRow = fields.RowStyles[^1];
        fieldList.MinimumSize = new Size(0, 130);
        Row(fields, fieldList, SizeType.Percent, 100);
        var fieldButtons = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, Padding = new Padding(0), Margin = new Padding(0) };
        fieldButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); fieldButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fieldButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); fieldButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        var add = Ui.Button("＋ Προσθήκη πεδίου ▾", null, "primary", "Διαλέξτε ποιο στοιχείο θα τυπωθεί στην κάρτα", 34);
        add.Click += (_, _) => ShowFieldMenu(add, replace: false);
        var change = Ui.Button("⇄ Αλλαγή πεδίου ▾", null, null, "Αντικαθιστά το επιλεγμένο πεδίο με άλλο, στην ίδια θέση", 34);
        change.Click += (_, _) => ShowFieldMenu(change, replace: true);
        var remove = Ui.Button("Αφαίρεση", (_, _) => RemoveField(), null, "Αφαιρεί το επιλεγμένο πεδίο από την κάρτα (τα στοιχεία των μαθητών δεν διαγράφονται)", 34);
        foreach (var b in new[] { add, change, remove }) { b.AutoSize = false; b.Dock = DockStyle.Fill; b.Margin = new Padding(0, 3, 6, 3); }
        fieldButtons.Controls.Add(add, 0, 0); fieldButtons.Controls.Add(change, 1, 0); fieldButtons.Controls.Add(remove, 0, 1);
        Row(fields, fieldButtons, SizeType.Absolute, 88);
        var position = new TableLayoutPanel { ColumnCount = 4, Padding = new Padding(0) };
        for (var i = 0; i < 4; i++) position.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        AddNumeric(position, 0, "Οριζόντια (mm)", xInput); AddNumeric(position, 1, "Γραμμή (mm)", yInput); AddNumeric(position, 2, "Γράμματα (pt)", fontInput);
        Ui.Tips.SetToolTip(xInput, "Πού αρχίζει το κείμενο, από την αριστερή άκρη της κάρτας");
        Ui.Tips.SetToolTip(yInput, "Η γραμμή πάνω στην οποία «κάθεται» το κείμενο, από την πάνω άκρη της κάρτας");
        boldInput.Anchor = AnchorStyles.Left | AnchorStyles.Bottom; boldInput.Margin = new Padding(6, 0, 0, 8); position.Controls.Add(boldInput, 3, 0);
        Row(fields, position, SizeType.Absolute, 58);
        var advancedToggle = new CheckBox { Text = "Προχωρημένα (όνομα και μέγεθος κάρτας, φορέας)", AutoSize = true };
        advancedToggle.CheckedChanged += (_, _) => advancedPanel.Visible = advancedToggle.Checked;
        Row(fields, advancedToggle, SizeType.Absolute, 30);
        var advanced = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        advanced.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); advanced.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var nameBox = Labeled("Όνομα κάρτας", nameInput); nameBox.Height = 54; advanced.Controls.Add(nameBox, 0, 0); advanced.SetColumnSpan(nameBox, 2);
        var dimensions = new TableLayoutPanel { ColumnCount = 2, Padding = new Padding(0), Dock = DockStyle.Fill, Height = 58 };
        dimensions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); dimensions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        AddNumeric(dimensions, 0, "Πλάτος κάρτας (mm)", widthInput); AddNumeric(dimensions, 1, "Ύψος κάρτας (mm)", heightInput);
        advanced.Controls.Add(dimensions, 0, 1); advanced.SetColumnSpan(dimensions, 2);
        var carrierBox = Labeled("Συγκοινωνιακός φορέας (σε όλες τις κάρτες)", carrierInput); carrierBox.Height = 54; advanced.Controls.Add(carrierBox, 0, 2); advanced.SetColumnSpan(carrierBox, 2);
        advancedPanel.Height = 180; advancedPanel.Controls.Add(advanced);
        Row(fields, advancedPanel, SizeType.AutoSize, 0);

        // ── Tab 2: printer and alignment test ──
        var printer = Column();
        Row(printer, Section("Εκτυπωτής — ο καθένας θυμάται τη δική του διόρθωση"), SizeType.Absolute, 30);
        Row(printer, printerPicker, SizeType.Absolute, 34);
        var offsets = new TableLayoutPanel { ColumnCount = 2, Padding = new Padding(0) };
        offsets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); offsets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        AddNumeric(offsets, 0, "Διόρθωση X (mm)", offsetXInput); AddNumeric(offsets, 1, "Διόρθωση Y (mm)", offsetYInput);
        Row(printer, offsets, SizeType.Absolute, 58);
        Row(printer, new Label { Text = "Μετακινεί όλα τα πεδία μαζί, μόνο στην εκτύπωση (θετικό = δεξιά / κάτω).", Tag = "muted", AutoSize = false }, SizeType.Absolute, 40);
        Row(printer, Labeled("Τροφοδοσία χαρτιού (π.χ. Tray 1 / χειροκίνητη)", paperSourcePicker), SizeType.Absolute, 54);
        Row(printer, Labeled("Περιστροφή (αν η κάρτα μπαίνει όρθια ή βγαίνει ανάποδα)", rotateInput), SizeType.Absolute, 54);
        Row(printer, Section("Δοκιμή ευθυγράμμισης πριν τη μαζική εκτύπωση"), SizeType.Absolute, 34);
        var tests = new FlowLayoutPanel { WrapContents = true, Margin = new Padding(0) };
        tests.Controls.Add(Ui.Button("1. Δοκιμή σε A4", (_, _) => RememberPrinterAfter(() => CardPrinting.PrintCalibration(this, school, template, CalibrationFor, currentPrinter)), null, "Σελίδα A4 με το περίγραμμα της κάρτας και χάρακα. Βάζετε την κάρτα από πάνω και ελέγχετε κόντρα στο φως."));
        tests.Controls.Add(Ui.Button("2. Δοκιμαστική κάρτα", (_, _) => RememberPrinterAfter(() => CardPrinting.PrintTestCard(this, school, template, CalibrationFor, currentPrinter)), null, "Τυπώνει μία κάρτα με δείγμα μαθητή, για έλεγχο της τροφοδοσίας και της «Διόρθωσης X/Y»."));
        tests.Controls.Add(Ui.Button("Οδηγίες", (_, _) => HelpForm.ShowTopic(this, "alignment")));
        tests.Controls.Add(Ui.Button("Ρύθμιση εκτυπωτή", (_, _) => HelpForm.ShowTopic(this, "printer")));
        Row(printer, tests, SizeType.Absolute, 92);
        Row(printer, new Panel(), SizeType.Percent, 100);

        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 5) };
        var tabFields = new TabPage("Πεδία κάρτας"); tabFields.Controls.Add(fields);
        var tabPrinter = new TabPage("Εκτυπωτής & δοκιμή"); tabPrinter.Controls.Add(printer);
        tabs.TabPages.Add(tabFields); tabs.TabPages.Add(tabPrinter);

        // ── Always visible: status and save ──
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); right.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.Controls.Add(tabs, 0, 0);
        statusLabel.Margin = new Padding(6, 4, 0, 0); right.Controls.Add(statusLabel, 0, 1);
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = true, Padding = new Padding(0, 4, 0, 0) };
        bottom.Controls.Add(Ui.Button("Αποθήκευση", (_, _) => Save(closeAfter: true), "primary"));
        bottom.Controls.Add(Ui.Button("Κλείσιμο", (_, _) => Close()));
        bottom.Controls.Add(Ui.Button("Αρχικές θέσεις", (_, _) => ResetPositions(), null, "Επαναφέρει τα πεδία στις αρχικές θέσεις της κάρτας ΚΤΕΛ"));
        right.Controls.Add(bottom, 0, 2);
        parent.Controls.Add(right);

        loading = true;
        nameInput.Text = template.Name;
        widthInput.Value = Clamp(widthInput, (decimal)template.WidthMm); heightInput.Value = Clamp(heightInput, (decimal)template.HeightMm);
        carrierInput.Text = school.CarrierName;
        loading = false;
    }

    private void RememberPrinterAfter(Func<string?> print)
    {
        var printer = print();
        if (printer is null) return;
        school.LastPrinter = printer;
        if (!string.Equals(printer, currentPrinter, StringComparison.OrdinalIgnoreCase) && printerPicker.Items.Contains(printer)) printerPicker.SelectedItem = printer;
    }

    private void MarkDirty()
    {
        if (loading) return;
        dirty = true; canvas.Invalidate(); UpdateStatus();
    }

    private void UpdateStatus()
    {
        statusLabel.Text = dirty ? "● Υπάρχουν αλλαγές που δεν έχουν αποθηκευτεί." : "✓ Όλες οι ρυθμίσεις είναι αποθηκευμένες.";
        statusLabel.Tag = dirty ? "warning" : "success";
        Theme.Apply(statusLabel);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (saved && !dirty) { DialogResult = DialogResult.OK; return; }
        if (!dirty) { DialogResult = DialogResult.Cancel; return; }
        var answer = MessageBox.Show(this, "Έχεις αλλαγές στη διάταξη ή στον εκτυπωτή που δεν αποθηκεύτηκαν.\n\nΝα αποθηκευτούν πριν κλείσει το παράθυρο;",
            "Μη αποθηκευμένες αλλαγές", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
        if (answer == DialogResult.Cancel) { e.Cancel = true; return; }
        if (answer == DialogResult.Yes && !Save(closeAfter: false)) { e.Cancel = true; return; }
        if (answer == DialogResult.No) school.CarrierName = originalCarrier;
        DialogResult = saved ? DialogResult.OK : DialogResult.Cancel;
    }

    private void PopulateFields()
    {
        var keep = Math.Max(0, fieldList.SelectedIndex);
        fieldList.Items.Clear();
        foreach (var field in template.Fields) fieldList.Items.Add(new FieldListItem(field, CardPrinting.FieldLabel(field.Key)));
        if (template.Fields.Count > 0) fieldList.SelectedIndex = Math.Clamp(keep, 0, template.Fields.Count - 1);
        else canvas.SelectedIndex = -1;
        canvas.Invalidate();
    }

    private sealed record SampleItem(Student Student)
    {
        public override string ToString() => $"{Student.LastName} {Student.FirstName} ({Student.Grade})";
    }

    private void PopulateSamples()
    {
        samplePicker.Items.Clear();
        foreach (var student in school.Students.OrderBy(s => s.Grade, StringComparer.CurrentCulture).ThenBy(s => s.LastName, StringComparer.CurrentCulture).Take(2000))
            samplePicker.Items.Add(new SampleItem(student));
        if (samplePicker.Items.Count > 0) samplePicker.SelectedIndex = 0;
        else samplePicker.Enabled = false;
    }

    private Student? Sample => (samplePicker.SelectedItem as SampleItem)?.Student;

    private string ValueFor(CardFieldPlacement field) =>
        CardPrinting.GetValue(field.Key, school, CardPrintProfile.Compose(template, new PrinterCalibration(), school.CarrierName), Sample);

    private void DrawFieldItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= fieldList.Items.Count || fieldList.Items[e.Index] is not FieldListItem item) return;
        var p = Theme.Current;
        var selected = (e.State & DrawItemState.Selected) != 0;
        using (var back = new SolidBrush(selected ? p.Selection : p.Input)) e.Graphics.FillRectangle(back, e.Bounds);
        var value = ValueFor(item.Placement);
        var filled = FieldTools.CountFilled(school, item.Placement.Key);
        var empty = filled == 0 && school.Students.Count > 0;
        var main = selected ? p.SelectionText : p.Text;
        var sub = selected ? p.SelectionText : empty ? p.Warning : p.TextMuted;
        using var bold = Ui.Bold(); using var small = new Font("Segoe UI", Ui.BaseSize - 1);
        var r = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 3, e.Bounds.Width - 14, e.Bounds.Height / 2);
        TextRenderer.DrawText(e.Graphics, (empty ? "⚠ " : "") + item.Label, bold, r, main, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        var detail = empty ? "Κανένας μαθητής δεν έχει στοιχεία σε αυτό το πεδίο → θα τυπωθεί κενό"
            : string.IsNullOrWhiteSpace(value) ? $"(κενό για αυτόν τον μαθητή) · έχουν στοιχεία: {FieldTools.Describe(school, item.Placement.Key)}"
            : $"«{value}» · έχουν στοιχεία: {FieldTools.Describe(school, item.Placement.Key)}";
        r.Y += e.Bounds.Height / 2 - 2;
        TextRenderer.DrawText(e.Graphics, detail, small, r, sub, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var line = new Pen(p.Border); e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private void ShowFieldMenu(Control anchor, bool replace)
    {
        if (replace && fieldList.SelectedItem is not FieldListItem) { Ui.Info(this, "Επιλέξτε πρώτα από τη λίστα το πεδίο που θέλετε να αλλάξετε.", "Αλλαγή πεδίου"); return; }
        fieldMenu.Items.Clear();
        fieldMenu.Items.Add(new ToolStripLabel(replace ? "Αντικατάσταση με:" : "Τι θα τυπωθεί;") { Font = Ui.Bold() });
        foreach (var (key, label) in FieldTools.AllChoices(school))
        {
            var onCard = template.Fields.Any(f => string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));
            var describe = FieldTools.Describe(school, key);
            var item = new ToolStripMenuItem($"{label}{(describe.Length > 0 ? "   —   " + describe : "")}{(onCard ? "   (ήδη στην κάρτα)" : "")}") { Enabled = !onCard, Tag = (key, label) };
            if (FieldTools.CountFilled(school, key) == 0 && school.Students.Count > 0) item.ForeColor = Theme.Current.Warning;
            item.Click += (_, _) => { if (replace) ReplaceField(key, label); else AddField(key); };
            fieldMenu.Items.Add(item);
        }
        Theme.StyleStrip(fieldMenu);
        // Shown after the click finishes, and opened towards the free side, so the menu never appears under the mouse and closes at once.
        BeginInvoke(() =>
        {
            var area = Screen.FromControl(anchor).WorkingArea;
            var left = anchor.PointToScreen(Point.Empty).X + fieldMenu.PreferredSize.Width > area.Right;
            fieldMenu.Show(anchor, new Point(left ? anchor.Width : 0, anchor.Height), left ? ToolStripDropDownDirection.BelowLeft : ToolStripDropDownDirection.BelowRight);
        });
    }

    private void UpdateWarnings()
    {
        if (school.Students.Count == 0) { warningLabel.Visible = false; if (warningRow is not null) warningRow.Height = 0; return; }
        var empty = template.Fields.Where(f => FieldTools.CountFilled(school, f.Key) == 0).Select(f => CardPrinting.FieldLabel(f.Key)).ToList();
        warningLabel.Visible = empty.Count > 0;
        warningLabel.Text = empty.Count == 0 ? "" : $"⚠ Θα τυπωθούν κενά (κανένας μαθητής δεν έχει στοιχεία): {string.Join(", ", empty)}. Επιλέξτε το πεδίο και πατήστε «Αλλαγή πεδίου» για να διαλέξετε το σωστό.";
        if (warningRow is not null) warningRow.Height = empty.Count == 0 ? 0 : 68;
    }

    private void PopulatePrinters()
    {
        loading = true;
        printerPicker.Items.Clear();
        try { foreach (string printer in PrinterSettings.InstalledPrinters) printerPicker.Items.Add(printer); } catch { }
        string preferred = school.LastPrinter;
        if (string.IsNullOrEmpty(preferred) || !printerPicker.Items.Contains(preferred)) { try { preferred = new PrinterSettings().PrinterName; } catch { preferred = ""; } }
        if (printerPicker.Items.Count == 0) printerPicker.Items.Add(preferred.Length > 0 ? preferred : "(κανένας εκτυπωτής)");
        printerPicker.SelectedItem = printerPicker.Items.Contains(preferred) ? preferred : printerPicker.Items[0];
        loading = false;
        SwitchPrinter();
    }

    private void SwitchPrinter()
    {
        if (loading) return;
        currentPrinter = printerPicker.SelectedItem?.ToString() ?? "";
        var calibration = CalibrationFor(currentPrinter);
        loading = true;
        offsetXInput.Value = Clamp(offsetXInput, (decimal)calibration.OffsetXmm);
        offsetYInput.Value = Clamp(offsetYInput, (decimal)calibration.OffsetYmm);
        rotateInput.SelectedIndex = Math.Max(0, Array.IndexOf(Rotations, calibration.Rotation));
        paperSourcePicker.Items.Clear(); paperSourcePicker.Items.Add(DefaultSourceText);
        // Keep the saved tray visible even before the printer answers.
        if (calibration.PaperSourceName.Length > 0) paperSourcePicker.Items.Add(calibration.PaperSourceName);
        paperSourcePicker.SelectedIndex = paperSourcePicker.Items.Count - 1;
        loading = false;
        LoadPaperSources(currentPrinter, calibration.PaperSourceName);
    }

    /// <summary>Asks the printer for its trays in the background, so a network printer that is off cannot freeze the window.</summary>
    private async void LoadPaperSources(string printerName, string saved)
    {
        var task = Task.Run(() =>
        {
            var settings = new PrinterSettings { PrinterName = printerName };
            return settings.PaperSources.Cast<PaperSource>().Select(s => s.SourceName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
        });
        List<string> sources;
        try { sources = await Task.WhenAny(task, Task.Delay(6000)) == task ? await task : []; }
        catch { sources = []; }
        if (IsDisposed || printerName != currentPrinter || sources.Count == 0) return;
        loading = true;
        paperSourcePicker.Items.Clear(); paperSourcePicker.Items.Add(DefaultSourceText);
        foreach (var s in sources) paperSourcePicker.Items.Add(s);
        if (saved.Length > 0 && !paperSourcePicker.Items.Contains(saved)) paperSourcePicker.Items.Add(saved);
        var index = paperSourcePicker.Items.IndexOf(saved);
        paperSourcePicker.SelectedIndex = index > 0 ? index : 0;
        loading = false;
    }

    private string SelectedSource() => paperSourcePicker.SelectedItem?.ToString() is { } s && s != DefaultSourceText ? s : "";

    private void SelectField()
    {
        if (fieldList.SelectedItem is not FieldListItem item) return;
        var field = item.Placement; canvas.SelectedIndex = fieldList.SelectedIndex; canvas.Invalidate();
        var wasLoading = loading; loading = true;
        xInput.Value = Clamp(xInput, (decimal)field.Xmm); yInput.Value = Clamp(yInput, (decimal)field.Ymm);
        fontInput.Value = Clamp(fontInput, (decimal)field.FontSizePt); boldInput.Checked = field.Bold;
        loading = wasLoading;
    }

    private void UpdatePlacement()
    {
        if (loading || fieldList.SelectedItem is not FieldListItem item) return;
        item.Placement.Xmm = (double)xInput.Value; item.Placement.Ymm = (double)yInput.Value;
        item.Placement.FontSizePt = (double)fontInput.Value; item.Placement.Bold = boldInput.Checked;
        MarkDirty();
    }

    private void SyncMovedField(int index)
    {
        if (index < 0 || index >= template.Fields.Count) return;
        if (fieldList.SelectedIndex != index) fieldList.SelectedIndex = index;
        var field = template.Fields[index];
        loading = true;
        xInput.Value = Clamp(xInput, (decimal)Math.Round(field.Xmm, 1));
        yInput.Value = Clamp(yInput, (decimal)Math.Round(field.Ymm, 1));
        loading = false;
        MarkDirty();
    }

    private void AddField(string key)
    {
        if (template.Fields.Any(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase))) return;
        template.Fields.Add(new CardFieldPlacement(key, template.WidthMm / 2, template.HeightMm / 2, template.Fields.LastOrDefault()?.FontSizePt ?? 10));
        PopulateFields(); fieldList.SelectedIndex = template.Fields.Count - 1; UpdateWarnings(); MarkDirty();
    }

    private void ReplaceField(string key, string label)
    {
        if (fieldList.SelectedItem is not FieldListItem item) return;
        item.Placement.Key = key;
        var index = fieldList.SelectedIndex;
        PopulateFields(); fieldList.SelectedIndex = index; UpdateWarnings(); MarkDirty();
    }

    private void RemoveField()
    {
        if (fieldList.SelectedItem is not FieldListItem item) return;
        if (!Ui.Confirm(this, $"Να αφαιρεθεί το πεδίο «{item.Label}» από την κάρτα;\nΤα στοιχεία των μαθητών δεν θα διαγραφούν.", "Αφαίρεση πεδίου", warning: false)) return;
        template.Fields.Remove(item.Placement); PopulateFields(); UpdateWarnings(); MarkDirty();
    }

    private void ResetPositions()
    {
        if (!Ui.Confirm(this, "Να επανέλθουν όλα τα πεδία στις αρχικές θέσεις της κάρτας ΚΤΕΛ (μετρημένες στη σαρωμένη κάρτα);\nΟ εκτυπωτής και οι διορθώσεις X/Y δεν αλλάζουν.", "Αρχικές θέσεις", warning: false)) return;
        template.Fields = CardTemplate.DefaultFields();
        canvas.SelectedIndex = 0; PopulateFields(); UpdateWarnings(); MarkDirty();
    }

    private bool Save(bool closeAfter)
    {
        var outside = template.Fields.Where(x => x.Xmm < 0 || x.Ymm < 0 || x.Xmm >= template.WidthMm || x.Ymm >= template.HeightMm).Select(x => CardPrinting.FieldLabel(x.Key)).ToList();
        if (outside.Count > 0)
        { Ui.Info(this, "Αυτά τα πεδία είναι έξω από την κάρτα. Μετακίνησέ τα μέσα στην κάρτα πριν την αποθήκευση:\n" + string.Join(", ", outside), "Έλεγχος θέσεων"); return false; }
        if (template.Name.Length == 0) template.Name = "Κάρτα";
        var index = school.Templates.FindIndex(t => t.Id == template.Id);
        var previousTemplate = index >= 0 ? school.Templates[index] : null;
        var previousPrinters = school.Printers;
        if (index >= 0) school.Templates[index] = template.Clone(); else school.Templates.Add(template.Clone());
        school.Printers = calibrations.Values.Where(c => !c.IsDefault).Select(c => c.Clone()).ToList();
        school.CarrierName = carrierInput.Text.Trim();
        try { persist(); }
        catch (Exception ex)
        {
            if (previousTemplate is not null) school.Templates[index] = previousTemplate;
            school.Printers = previousPrinters;
            AppLog.Error("layout-save", ex);
            Ui.Error(this, "Δεν ήταν δυνατή η αποθήκευση.\n\nΛεπτομέρειες: " + ex.Message, "Σφάλμα αποθήκευσης");
            return false;
        }
        saved = true; dirty = false; UpdateStatus();
        if (closeAfter) Close();
        return true;
    }

    private static Label Section(string text) => new()
    {
        Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft, Font = Ui.Bold(-0.5f), Tag = "accent"
    };

    private static Control Labeled(string label, Control input)
    {
        var holder = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0) };
        holder.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); holder.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        holder.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 4, 0, 0) }, 0, 0);
        holder.Controls.Add(input, 0, 1);
        return holder;
    }

    private static NumericUpDown Number(decimal min, decimal max, int decimals, decimal increment = 1) => new()
    { Minimum = min, Maximum = max, DecimalPlaces = decimals, Increment = increment, Dock = DockStyle.Fill, TextAlign = HorizontalAlignment.Center };

    private static decimal Clamp(NumericUpDown input, decimal value) => Math.Min(input.Maximum, Math.Max(input.Minimum, value));

    private static void AddNumeric(TableLayoutPanel panel, int column, string label, NumericUpDown input)
    {
        var holder = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(2) };
        holder.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); holder.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        holder.Controls.Add(new Label { Text = label, AutoSize = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        holder.Controls.Add(input, 0, 1); panel.Controls.Add(holder, column, 0);
    }
}

/// <summary>On-screen card designer. Uses the same drawing routine as the printer, scaled to fit.</summary>
internal sealed class CardCanvas : Control
{
    private readonly CardTemplate template;
    private readonly SchoolData school;
    private CardPrintProfile profile => CardPrintProfile.Compose(template, Empty, school.CarrierName);
    private static readonly PrinterCalibration Empty = new();
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Student? PreviewStudent { get; set; }
    private readonly List<RectangleF> hitAreas = [];
    private RectangleF cardRect;
    private float pixelsPerUnit = 1;
    private bool dragging;
    private PointF dragStartMouse;
    private double dragStartX, dragStartY;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex { get; set; } = -1;
    public event Action<int>? FieldSelected;
    public event Action<int>? FieldMoved;

    public CardCanvas(CardTemplate template, SchoolData school)
    {
        this.template = template; this.school = school; PreviewStudent = school.Students.FirstOrDefault();
        Tag = "keep";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleName = "Προεπισκόπηση θέσεων εκτύπωσης κάρτας";
    }

    private string TextFor(CardFieldPlacement field)
    {
        var text = CardPrinting.GetValue(field.Key, school, profile, PreviewStudent);
        return string.IsNullOrWhiteSpace(text) ? "‹" + CardPrinting.FieldLabel(field.Key) + " — κενό›" : text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); var g = e.Graphics;
        var p = profile;
        g.Clear(Theme.Current.Canvas); hitAreas.Clear();
        var avail = new RectangleF(16, 16, Math.Max(1, Width - 32), Math.Max(1, Height - 48));
        var cardW = CardPrinting.MmToUnits(p.WidthMm); var cardH = CardPrinting.MmToUnits(p.HeightMm);
        pixelsPerUnit = Math.Min(avail.Width / cardW, avail.Height / cardH);
        cardRect = new RectangleF(avail.X + (avail.Width - cardW * pixelsPerUnit) / 2, avail.Y + (avail.Height - cardH * pixelsPerUnit) / 2, cardW * pixelsPerUnit, cardH * pixelsPerUnit);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shadow = new SolidBrush(Color.FromArgb(45, 28, 43, 55))) g.FillRectangle(shadow, cardRect.X + 4, cardRect.Y + 5, cardRect.Width, cardRect.Height);
        g.FillRectangle(Brushes.White, cardRect);

        // Switch to card units: identical coordinates and font sizes to the printed page.
        var state = g.Save();
        g.TranslateTransform(cardRect.X, cardRect.Y);
        g.ScaleTransform(pixelsPerUnit, pixelsPerUnit);
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        CardPrinting.DrawTemplate(g, p, opacity: 1f);
        for (var i = 0; i < p.Fields.Count; i++)
        {
            var field = p.Fields[i];
            using var font = CardPrinting.CreateFieldFont(field);
            var layout = CardPrinting.FieldLayout(p, field, font, applyOffsets: false);
            var size = g.MeasureString(TextFor(field), font, layout.Size, CardPrinting.FieldFormat);
            var area = new RectangleF(layout.X - 2, layout.Y - 1, Math.Max(18, size.Width + 4), Math.Max(font.Size * 1.2f, size.Height + 2));
            hitAreas.Add(new RectangleF(cardRect.X + area.X * pixelsPerUnit, cardRect.Y + area.Y * pixelsPerUnit, area.Width * pixelsPerUnit, area.Height * pixelsPerUnit));
            if (i == SelectedIndex)
            {
                using var fill = new SolidBrush(Color.FromArgb(45, 18, 105, 166));
                using var pen = new Pen(Color.FromArgb(18, 105, 166), 1f / pixelsPerUnit);
                g.FillRectangle(fill, area); g.DrawRectangle(pen, area.X, area.Y, area.Width, area.Height);
            }
        }
        using (var textBrush = new SolidBrush(Color.FromArgb(10, 40, 120)))
            CardPrinting.DrawCardFields(g, p, f => CardPrinting.GetValue(f.Key, school, p, PreviewStudent), applyOffsets: false, textBrush);
        // Fields without a value: show the field name in orange italics inside a dashed box (nothing will be printed there).
        using (var placeholder = new SolidBrush(Color.FromArgb(200, 110, 0)))
        using (var dash = new Pen(Color.FromArgb(200, 110, 0), 1f / pixelsPerUnit) { DashStyle = DashStyle.Dash })
        {
            foreach (var field in p.Fields.Where(f => string.IsNullOrWhiteSpace(CardPrinting.GetValue(f.Key, school, p, PreviewStudent))))
            {
                using var font = new Font("Arial", (float)(field.FontSizePt * 100.0 / 72.0), FontStyle.Italic, GraphicsUnit.World);
                var layout = CardPrinting.FieldLayout(p, field, font, applyOffsets: false);
                var text = "‹" + CardPrinting.FieldLabel(field.Key) + " — κενό›";
                var size = g.MeasureString(text, font, layout.Size, CardPrinting.FieldFormat);
                g.DrawRectangle(dash, layout.X - 1, layout.Y, size.Width + 2, size.Height);
                g.DrawString(text, font, placeholder, layout, CardPrinting.FieldFormat);
            }
        }
        g.Restore(state);

        using var noteFont = new Font("Segoe UI", 9, FontStyle.Regular);
        using var noteBrush = new SolidBrush(Theme.Current.TextMuted);
        g.DrawString($"Κάρτα {p.WidthMm:0.#} × {p.HeightMm:0.#} mm  ·  Μπλε = θα τυπωθεί   ·   Πορτοκαλί ‹κενό› = δεν υπάρχει τιμή   ·   Η εικόνα της κάρτας δεν τυπώνεται", noteFont, noteBrush, 18, Height - 26);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        var hit = -1;
        for (var i = hitAreas.Count - 1; i >= 0; i--) if (hitAreas[i].Contains(e.Location)) { hit = i; break; }
        if (hit < 0) return;
        SelectedIndex = hit; FieldSelected?.Invoke(hit);
        dragging = true; dragStartMouse = e.Location; dragStartX = profile.Fields[hit].Xmm; dragStartY = profile.Fields[hit].Ymm;
        Cursor = Cursors.SizeAll; Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging) { Cursor = hitAreas.Any(a => a.Contains(e.Location)) ? Cursors.Hand : Cursors.Default; return; }
        if (SelectedIndex < 0 || SelectedIndex >= profile.Fields.Count || pixelsPerUnit <= 0) return;
        var field = profile.Fields[SelectedIndex];
        var pxPerMm = pixelsPerUnit * CardPrinting.UnitsPerMm;
        field.Xmm = Math.Round(Math.Clamp(dragStartX + (e.X - dragStartMouse.X) / pxPerMm, 0, profile.WidthMm - 1), 1);
        field.Ymm = Math.Round(Math.Clamp(dragStartY + (e.Y - dragStartMouse.Y) / pxPerMm, 2, profile.HeightMm - 1), 1);
        Invalidate(); FieldMoved?.Invoke(SelectedIndex);
    }

    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragging = false; Cursor = Cursors.Default; }

    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (SelectedIndex < 0 || SelectedIndex >= profile.Fields.Count) return;
        var step = e.Shift ? 0.1 : 0.5;
        var field = profile.Fields[SelectedIndex];
        switch (e.KeyCode)
        {
            case Keys.Left: field.Xmm = Math.Max(0, field.Xmm - step); break;
            case Keys.Right: field.Xmm = Math.Min(profile.WidthMm - 1, field.Xmm + step); break;
            case Keys.Up: field.Ymm = Math.Max(2, field.Ymm - step); break;
            case Keys.Down: field.Ymm = Math.Min(profile.HeightMm - 1, field.Ymm + step); break;
            default: return;
        }
        field.Xmm = Math.Round(field.Xmm, 1); field.Ymm = Math.Round(field.Ymm, 1);
        e.Handled = true; Invalidate(); FieldMoved?.Invoke(SelectedIndex);
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
}
