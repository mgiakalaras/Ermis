using System.Diagnostics;

namespace KtelStudentCards;

internal sealed class SettingsForm : Form
{
    private readonly SchoolData data;
    private readonly VaultSession session;
    private readonly Action persist;
    private readonly ListBox templateList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly ListBox printerList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly ListView fieldView = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
    private readonly DataGridView mapGrid = new();
    private readonly ListBox importList = new() { Width = 520, Height = 110, IntegralHeight = false };
    public bool LockRequested { get; private set; }
    /// <summary>Set when the user asked to import a file again; the main window does it after Settings closes.</summary>
    public ImportRecord? PendingReimport { get; private set; }
    public bool DataChanged { get; private set; }

    public SettingsForm(SchoolData data, VaultSession session, Action persist, string? startTab = null)
    {
        this.data = data; this.session = session; this.persist = persist;
        Ui.Prepare(this, "start");
        Text = "Ρυθμίσεις"; Width = 840; Height = 720; MinimumSize = new Size(720, 560); StartPosition = FormStartPosition.CenterParent;
        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
        tabs.TabPages.Add(AppearanceTab()); tabs.TabPages.Add(SecurityTab()); tabs.TabPages.Add(CardsTab()); tabs.TabPages.Add(FieldsTab()); tabs.TabPages.Add(ExcelTab()); tabs.TabPages.Add(PrintersTab()); tabs.TabPages.Add(DataTab());
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 54, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 8, 12, 8) };
        var close = Ui.Button("Κλείσιμο", (_, _) => Close(), "primary");
        buttons.Controls.Add(close); buttons.Controls.Add(Ui.Button("Βοήθεια", (_, _) => HelpForm.ShowTopic(this, tabs.SelectedIndex switch { 1 => "security", 2 => "newcard", 3 => "fields", 4 => "import", 5 => "printer", 6 => "backup", _ => "start" })));
        Controls.Add(tabs); Controls.Add(buttons); CancelButton = close;
        if (startTab is not null) foreach (TabPage page in tabs.TabPages) if (page.Name == startTab) tabs.SelectedTab = page;
        RefreshTemplates(); RefreshPrinters(); RefreshFields(); RefreshMap(); RefreshImports();
        FormClosing += (_, _) => SaveMap();
    }

    private static TabPage Page(string name, string title, out FlowLayoutPanel body)
    {
        var page = new TabPage(title) { Name = name, Padding = new Padding(18) };
        body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Tag = "surface" };
        page.Controls.Add(body);
        return page;
    }

    private static Label Heading(string text) => new() { Text = text, AutoSize = true, Font = Ui.Bold(1), Tag = "accent", Margin = new Padding(0, 10, 0, 6) };
    private static Label Note(string text) => new() { Text = text, AutoSize = true, MaximumSize = new Size(700, 0), Tag = "muted", Margin = new Padding(0, 2, 0, 8) };

    private TabPage AppearanceTab()
    {
        var page = Page("appearance", "Εμφάνιση", out var body);
        body.Controls.Add(Heading("Θέμα εμφάνισης"));
        var tiles = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(740, 0), WrapContents = true, Margin = new Padding(0) };
        foreach (var (mode, name, hint) in Theme.Choices)
        {
            var tile = new ThemeTile(mode, name, hint) { Selected = AppSettings.Current.Theme == mode };
            tile.Click += (_, _) =>
            {
                AppSettings.Current.Theme = mode; AppSettings.Current.Save(); Theme.Set(mode);
                foreach (var t in tiles.Controls.OfType<ThemeTile>()) { t.Selected = t.Mode == mode; t.Invalidate(); }
            };
            tiles.Controls.Add(tile);
        }
        body.Controls.Add(tiles);
        body.Controls.Add(Heading("Γράμματα"));
        var large = new CheckBox { Text = "Μεγαλύτερα γράμματα (για ευκολότερη ανάγνωση)", AutoSize = true, Checked = AppSettings.Current.LargeText };
        large.CheckedChanged += (_, _) => { AppSettings.Current.LargeText = large.Checked; AppSettings.Current.Save(); };
        body.Controls.Add(large);
        body.Controls.Add(Note("Τα μεγαλύτερα γράμματα εφαρμόζονται πλήρως στην επόμενη εκκίνηση της εφαρμογής."));
        body.Controls.Add(Heading("Κλείσιμο"));
        var confirmExit = new CheckBox { Text = "Ερώτηση πριν το κλείσιμο της εφαρμογής", AutoSize = true, Checked = AppSettings.Current.ConfirmBeforeExit };
        confirmExit.CheckedChanged += (_, _) => { AppSettings.Current.ConfirmBeforeExit = confirmExit.Checked; AppSettings.Current.Save(); };
        body.Controls.Add(confirmExit);
        return page;
    }

    private TabPage SecurityTab()
    {
        var page = Page("security", "Ασφάλεια", out var body);
        body.Controls.Add(Heading("Αυτόματο κλείδωμα"));
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.Add(new Label { Text = "Κλείδωμα μετά από", AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
        var minutes = new NumericUpDown { Minimum = 0, Maximum = 240, Value = Math.Clamp(AppSettings.Current.AutoLockMinutes, 0, 240), Width = 70 };
        minutes.ValueChanged += (_, _) => { AppSettings.Current.AutoLockMinutes = (int)minutes.Value; AppSettings.Current.Save(); };
        row.Controls.Add(minutes);
        row.Controls.Add(new Label { Text = "λεπτά αδράνειας (0 = ποτέ)", AutoSize = true, Margin = new Padding(6, 6, 0, 0) });
        body.Controls.Add(row);
        body.Controls.Add(Ui.Button("Κλείδωμα τώρα (Ctrl+L)", (_, _) => { LockRequested = true; Close(); }));
        body.Controls.Add(Heading("Κωδικός"));
        body.Controls.Add(Ui.Button("Αλλαγή κωδικού…", (_, _) => { using var f = new ChangePasswordForm(session, requireCurrent: true); f.ShowDialog(this); }));
        body.Controls.Add(Heading("Κλειδί ανάκτησης"));
        body.Controls.Add(Note("Αν χαθεί το κλειδί ανάκτησης, δημιουργήστε νέο. Το προηγούμενο σταματά να ισχύει."));
        body.Controls.Add(Ui.Button("Νέο κλειδί ανάκτησης…", (_, _) =>
        {
            using var check = new PasswordCheckForm(session);
            if (check.ShowDialog(this) != DialogResult.OK) return;
            try { var key = session.NewRecoveryKey(); using var show = new RecoveryKeyForm(key, firstTime: false); show.ShowDialog(this); }
            catch (Exception ex) { AppLog.Error("recovery", ex); Ui.Error(this, ex.Message, "Κλειδί ανάκτησης"); }
        }));
        body.Controls.Add(Note("Τα δεδομένα κρυπτογραφούνται με AES-256-GCM. Το κλειδί προκύπτει από τον κωδικό με PBKDF2-SHA256 (600.000 επαναλήψεις)."));
        return page;
    }

    private TabPage CardsTab()
    {
        var page = Page("cards", "Κάρτες", out var body);
        body.Controls.Add(Note("Η ενεργή κάρτα χρησιμοποιείται στην εκτύπωση. Αν τα ΚΤΕΛ αλλάξουν την κάρτα, δημιουργήστε νέα από σάρωση· οι παλιές κρατιούνται."));
        var holder = new TableLayoutPanel { Width = 740, Height = 330, ColumnCount = 2 };
        holder.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); holder.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        holder.Controls.Add(templateList, 0, 0);
        var actions = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        actions.Controls.Add(Ui.Button("Ορισμός ως ενεργή", (_, _) => SetActive(), "primary"));
        actions.Controls.Add(Ui.Button("Διάταξη πεδίων…", (_, _) => EditTemplate()));
        actions.Controls.Add(Ui.Button("Νέα κάρτα από σάρωση…", (_, _) => ImportTemplate()));
        actions.Controls.Add(Ui.Button("Αντίγραφο", (_, _) => DuplicateTemplate()));
        actions.Controls.Add(Ui.Button("Μετονομασία", (_, _) => RenameTemplate()));
        actions.Controls.Add(Ui.Button("Διαγραφή", (_, _) => DeleteTemplate(), "danger"));
        foreach (Control c in actions.Controls) c.MinimumSize = new Size(210, 36);
        holder.Controls.Add(actions, 1, 0);
        body.Controls.Add(holder);
        templateList.DoubleClick += (_, _) => EditTemplate();
        return page;
    }

    private TabPage FieldsTab()
    {
        var page = Page("fields", "Πεδία", out var body);
        body.Controls.Add(Note("Τα πεδία της κάρτας (αριθμός δελτίου, αριθμός μητρώου, μονή διαδρομή, διαδρομή με επιστροφή) είναι μόνιμα. Μπορείτε να προσθέσετε και δικά σας πεδία. " +
            "Αν κάποια στοιχεία βρίσκονται σε πεδίο με άλλο όνομα (π.χ. «Α.Μ.Μ.»), «Συγχώνευση σε…» το σωστό πεδίο. Το Excel ρυθμίζεται στην καρτέλα «Excel»."));
        var holder = new TableLayoutPanel { Width = 740, Height = 330, ColumnCount = 2 };
        holder.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); holder.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fieldView.Columns.Add("Πεδίο", 250); fieldView.Columns.Add("Μαθητές με στοιχεία", 140); fieldView.Columns.Add("Στην κάρτα", 90); fieldView.Columns.Add("Είδος", 110);
        holder.Controls.Add(fieldView, 0, 0);
        var actions = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        actions.Controls.Add(Ui.Button("Συγχώνευση σε…", (_, _) => MergeField(), "primary", "Μεταφέρει τις τιμές σε άλλο πεδίο (όπου εκείνο είναι κενό) και καταργεί αυτό"));
        actions.Controls.Add(Ui.Button("Μετονομασία", (_, _) => RenameField()));
        actions.Controls.Add(Ui.Button("Νέο πεδίο", (_, _) => NewField()));
        actions.Controls.Add(Ui.Button("Διαγραφή πεδίου", (_, _) => DeleteField(), "danger"));
        foreach (Control c in actions.Controls) c.MinimumSize = new Size(190, 36);
        holder.Controls.Add(actions, 1, 0);
        body.Controls.Add(holder);
        return page;
    }

    private void RefreshFields()
    {
        fieldView.Items.Clear();
        var onCard = data.ActiveTemplate.Fields.Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var name in FieldTools.ExtraNames(data))
        {
            var count = FieldTools.ExtraCount(data, name);
            var kind = StudentFields.IsStandard(name) ? "της κάρτας" : data.ExtraFields.Contains(name, StringComparer.OrdinalIgnoreCase) ? "δικό σας" : "παλιό (κρυφό)";
            var item = new ListViewItem([name, $"{count} από {data.Students.Count}", onCard.Contains("extra:" + name) ? "ναι" : "", kind]) { Tag = name };
            if (count == 0) item.ForeColor = Theme.Current.Warning;
            fieldView.Items.Add(item);
        }
        fieldView.BackColor = Theme.Current.Input; fieldView.ForeColor = Theme.Current.Text;
    }

    private string? SelectedField => fieldView.SelectedItems.Count > 0 ? fieldView.SelectedItems[0].Tag as string : null;

    private void MergeField()
    {
        if (SelectedField is not { } from) { Ui.Info(this, "Επιλέξτε πρώτα το πεδίο που θα συγχωνευτεί.", "Πεδία"); return; }
        if (StudentFields.IsStandard(from)) { Ui.Info(this, $"Το «{from}» είναι πεδίο της κάρτας και δεν καταργείται. Συγχωνεύστε σε αυτό το άλλο πεδίο (επιλέξτε εκείνο και πατήστε «Συγχώνευση σε…»).", "Πεδία"); return; }
        var targets = FieldTools.ExtraNames(data).Where(n => !string.Equals(n, from, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var standard in new[] { "Αριθμός δελτίου", "Αριθμός μητρώου", "Μονή διαδρομή", "Διαδρομή με επιστροφή" })
            if (!targets.Contains(standard, StringComparer.OrdinalIgnoreCase)) targets.Add(standard);
        var to = Choose($"Σε ποιο πεδίο να μεταφερθούν οι τιμές του «{from}»;", targets.Select(t => $"{t}  ({FieldTools.ExtraCount(data, t)} μαθητές)").ToList());
        if (to < 0) return;
        var target = targets[to];
        if (!Ui.Confirm(this, $"Οι τιμές του «{from}» θα μεταφερθούν στο «{target}» (μόνο όπου είναι κενό) και το «{from}» θα καταργηθεί.\nΗ κάρτα θα χρησιμοποιεί το «{target}». Κρατιέται αντίγραφο ασφαλείας.", "Συγχώνευση πεδίων", warning: false)) return;
        session.Backup($"Πριν τη συγχώνευση {from} σε {target}");
        var moved = FieldTools.Merge(data, from, target);
        if (Persist()) Ui.Info(this, $"Ολοκληρώθηκε. Μεταφέρθηκαν τιμές σε {moved} μαθητές.", "Συγχώνευση πεδίων");
        RefreshFields(); RefreshTemplates();
    }

    private void RenameField()
    {
        if (SelectedField is not { } from) return;
        if (StudentFields.IsStandard(from)) { Ui.Info(this, $"Το «{from}» είναι πεδίο της κάρτας και δεν μετονομάζεται.", "Πεδία"); return; }
        var to = Prompt("Νέο όνομα πεδίου", from);
        if (to is null || to == from) return;
        if (FieldTools.ExtraNames(data).Any(n => string.Equals(n, to, StringComparison.OrdinalIgnoreCase) && !string.Equals(n, from, StringComparison.OrdinalIgnoreCase)))
        { Ui.Info(this, "Υπάρχει ήδη πεδίο με αυτό το όνομα. Χρησιμοποιήστε «Συγχώνευση σε…».", "Πεδία"); return; }
        FieldTools.Rename(data, from, to); Persist(); RefreshFields();
    }

    private void NewField()
    {
        var name = Prompt("Όνομα νέου πεδίου", "");
        if (name is null) return;
        if (StudentFields.ImportTargets(data).Contains(name, StringComparer.OrdinalIgnoreCase)) { Ui.Info(this, "Υπάρχει ήδη πεδίο με αυτό το όνομα.", "Πεδία"); return; }
        data.ExtraFields.Add(name);
        Persist(); RefreshFields(); RefreshMap();
    }

    private void DeleteField()
    {
        if (SelectedField is not { } field) return;
        if (StudentFields.IsStandard(field)) { Ui.Info(this, $"Το «{field}» είναι πεδίο της κάρτας και δεν διαγράφεται. (Για νέα χρονιά: «Καθαρισμός βάσης».)", "Πεδία"); return; }
        var count = FieldTools.ExtraCount(data, field);
        if (!Ui.Confirm(this, count == 0 ? $"Να διαγραφεί το κενό πεδίο «{field}»;" : $"Το πεδίο «{field}» έχει τιμές σε {count} μαθητές. Να διαγραφεί μαζί με τις τιμές του; (κρατιέται αντίγραφο ασφαλείας)", "Διαγραφή πεδίου")) return;
        session.Backup($"Πριν τη διαγραφή πεδίου {field}");
        FieldTools.Delete(data, field); Persist(); RefreshFields();
    }

    private int Choose(string title, List<string> options)
    {
        using var form = new Form { Text = "Επιλογή", Width = 520, Height = 420, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
        Ui.Prepare(form);
        var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        foreach (var o in options) list.Items.Add(o);
        var label = new Label { Text = title, Dock = DockStyle.Top, Height = 44 };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var ok = Ui.Button("OK", (_, _) => { if (list.SelectedIndex >= 0) { form.DialogResult = DialogResult.OK; form.Close(); } }, "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => form.Close()));
        list.DoubleClick += (_, _) => ok.PerformClick();
        form.Padding = new Padding(12); form.Controls.Add(list); form.Controls.Add(label); form.Controls.Add(buttons); form.AcceptButton = ok;
        return form.ShowDialog(this) == DialogResult.OK ? list.SelectedIndex : -1;
    }

    private TabPage ExcelTab()
    {
        var page = Page("excel", "Excel", out var body);
        body.Controls.Add(Heading("Πρότυπο για συναδέλφους"));
        body.Controls.Add(Note("Ένα Excel με τις σωστές στήλες και οδηγίες. Δώστε το σε όποιον συμπληρώνει τη λίστα, ώστε η εισαγωγή να γίνεται χωρίς διορθώσεις."));
        body.Controls.Add(Ui.Button("⬇  Κατέβασμα προτύπου Excel…", (_, _) => SaveTemplate(), "primary"));
        body.Controls.Add(Heading("Αντιστοίχιση στηλών"));
        body.Controls.Add(Note("Πού πάει κάθε στήλη του Excel. Τη συμπληρώνει μόνη της η εφαρμογή σε κάθε εισαγωγή· εδώ τη διορθώνετε ή προσθέτετε άλλα ονόματα στηλών " +
            "(π.χ. «Αρ. Δελτίου» → Αριθμός δελτίου). Κεφαλαία/μικρά, τόνοι και λατινικά γράμματα δεν πειράζουν."));
        mapGrid.Width = 740; mapGrid.Height = 250; mapGrid.RowHeadersVisible = false; mapGrid.AllowUserToAddRows = true; mapGrid.AllowUserToDeleteRows = true;
        mapGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; mapGrid.RowTemplate.Height = 30; mapGrid.EditMode = DataGridViewEditMode.EditOnEnter;
        mapGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Τίτλος στήλης στο Excel", FillWeight = 55 });
        var combo = new DataGridViewComboBoxColumn { HeaderText = "Πάει στο πεδίο", FillWeight = 45, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton };
        mapGrid.Columns.Add(combo);
        mapGrid.DataError += (_, e) => e.ThrowException = false;
        mapGrid.CurrentCellDirtyStateChanged += (_, _) => { if (mapGrid.IsCurrentCellDirty) mapGrid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        body.Controls.Add(mapGrid);
        var mapButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        mapButtons.Controls.Add(Ui.Button("Αφαίρεση γραμμής", (_, _) => { if (mapGrid.CurrentRow is { IsNewRow: false } r) mapGrid.Rows.Remove(r); }));
        mapButtons.Controls.Add(Ui.Button("Επαναφορά αρχικών (ΚΤΕΛ)", (_, _) =>
        {
            if (!Ui.Confirm(this, "Να σβηστούν οι αλλαγές σας και να μείνουν μόνο οι αρχικές στήλες του ΚΤΕΛ;", "Αντιστοίχιση στηλών")) return;
            data.ColumnMap.Clear(); StudentFields.SeedColumnMap(data); Persist(); RefreshMap();
        }, "danger"));
        body.Controls.Add(mapButtons);
        body.Controls.Add(Heading("Αρχεία που εισήχθησαν φέτος"));
        body.Controls.Add(Note("Αν μια στήλη πήγε σε λάθος πεδίο, ξαναφορτώστε το αρχείο με σωστή αντιστοίχιση. Οι μαθητές του αρχείου αντικαθίστανται (κρατιέται αντίγραφο ασφαλείας)."));
        var importRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        importRow.Controls.Add(importList);
        importRow.Controls.Add(Ui.Button("Επανεισαγωγή με διόρθωση…", (_, _) =>
        {
            if (importList.SelectedIndex < 0 || importList.SelectedIndex >= data.Imports.Count) { Ui.Info(this, "Επιλέξτε πρώτα ένα αρχείο από τη λίστα.", "Επανεισαγωγή"); return; }
            SaveMap(); PendingReimport = data.Imports[importList.SelectedIndex]; Close();
        }, "primary"));
        body.Controls.Add(importRow);
        return page;
    }

    private void RefreshMap()
    {
        if (mapGrid.Columns.Count < 2) return;
        var combo = (DataGridViewComboBoxColumn)mapGrid.Columns[1];
        combo.Items.Clear(); combo.Items.Add(StudentFields.Skip);
        foreach (var t in StudentFields.ImportTargets(data)) combo.Items.Add(t);
        mapGrid.Rows.Clear();
        foreach (var (header, target) in data.ColumnMap.OrderBy(p => p.Key, StringComparer.CurrentCulture))
        {
            var value = combo.Items.Cast<string>().FirstOrDefault(i => string.Equals(i, target, StringComparison.OrdinalIgnoreCase))
                ?? combo.Items.Cast<string>().FirstOrDefault(i => string.Equals(i, StudentFields.Suggest(data, header), StringComparison.OrdinalIgnoreCase)) ?? StudentFields.Skip;
            mapGrid.Rows.Add(header, value);
        }
    }

    private void SaveMap()
    {
        if (mapGrid.Columns.Count < 2) return;
        if (mapGrid.IsCurrentCellInEditMode) mapGrid.EndEdit();
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DataGridViewRow row in mapGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var header = row.Cells[0].Value?.ToString()?.Trim() ?? "";
            var target = row.Cells[1].Value?.ToString() ?? StudentFields.Skip;
            if (header.Length == 0) continue;
            if (map.Keys.Any(k => StudentFields.Normalize(k) == StudentFields.Normalize(header))) continue;
            map[header] = target;
        }
        var changed = map.Count != data.ColumnMap.Count || map.Any(p => !data.ColumnMap.TryGetValue(p.Key, out var v) || v != p.Value);
        if (!changed) return;
        data.ColumnMap = map; Persist();
    }

    private void RefreshImports()
    {
        importList.Items.Clear();
        foreach (var r in data.Imports)
            importList.Items.Add($"{r.FileName}   ·   {r.Date:dd/MM/yyyy HH:mm}   ·   {data.Students.Count(s => s.SourceId == r.Id)} μαθητές");
        if (data.Imports.Count == 0) importList.Items.Add("(καμία εισαγωγή από την έκδοση 2.2 και μετά)");
    }

    private void SaveTemplate()
    {
        using var dialog = new SaveFileDialog { Title = "Αποθήκευση προτύπου Excel", FileName = $"Πρότυπο λίστας μαθητών ΚΤΕΛ {data.SchoolYear}.xlsx", Filter = "Excel (*.xlsx)|*.xlsx" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            XlsxWriter.WriteTemplate(dialog.FileName, StudentFields.TemplateHeaders(data), StudentFields.TemplateInstructions(data), "Μαθητές", "Οδηγίες");
            if (Ui.Confirm(this, "Το πρότυπο αποθηκεύτηκε. Να ανοίξει τώρα;", "Πρότυπο Excel", warning: false))
                Process.Start(new ProcessStartInfo { FileName = dialog.FileName, UseShellExecute = true });
        }
        catch (Exception ex) { Ui.Error(this, "Δεν αποθηκεύτηκε το πρότυπο: " + ex.Message, "Πρότυπο Excel"); }
    }

    private TabPage PrintersTab()
    {
        var page = Page("printers", "Εκτυπωτές", out var body);
        body.Controls.Add(Heading("Εκτυπωτής που προτείνεται στην εκτύπωση"));
        var picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
        const string lastUsed = "(ο τελευταίος που χρησιμοποιήθηκε)";
        picker.Items.Add(lastUsed);
        foreach (var name in PrintWindow.InstalledPrinters()) picker.Items.Add(name);
        var current = AppSettings.Current.DefaultPrinter;
        picker.SelectedItem = string.IsNullOrWhiteSpace(current) || !picker.Items.Contains(current) ? lastUsed : current;
        picker.SelectedIndexChanged += (_, _) => { AppSettings.Current.DefaultPrinter = picker.SelectedItem as string is { } v && v != lastUsed ? v : ""; AppSettings.Current.Save(); };
        body.Controls.Add(picker);
        body.Controls.Add(Note("Αρχικά είναι το «Microsoft Print to PDF» (φτιάχνει αρχείο PDF, χωρίς να κολλάει). Στο παράθυρο εκτύπωσης μπορείτε πάντα να διαλέξετε άλλον."));
        body.Controls.Add(Heading("Διόρθωση ανά εκτυπωτή"));
        body.Controls.Add(Note("Κάθε εκτυπωτής θυμάται τη δική του διόρθωση θέσης, περιστροφή και τροφοδοσία. Η διάταξη της κάρτας είναι κοινή. Αλλαγές γίνονται από «Κάρτα & εκτυπωτής»."));
        var holder = new TableLayoutPanel { Width = 740, Height = 300, ColumnCount = 2 };
        holder.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); holder.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        holder.Controls.Add(printerList, 0, 0);
        var actions = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        actions.Controls.Add(Ui.Button("Μηδενισμός διόρθωσης", (_, _) => ResetPrinter(), "danger"));
        holder.Controls.Add(actions, 1, 0);
        body.Controls.Add(holder);
        return page;
    }

    private TabPage DataTab()
    {
        var page = Page("data", "Δεδομένα", out var body);
        body.Controls.Add(Heading("Φάκελος δεδομένων"));
        body.Controls.Add(new TextBox { Text = Vault.DataFolder, ReadOnly = true, Width = 700 });
        body.Controls.Add(Note(Vault.IsPortable
            ? "Portable: τα δεδομένα είναι δίπλα στο πρόγραμμα. Αντιγράφοντας ολόκληρο τον φάκελο της εφαρμογής, μεταφέρονται και τα δεδομένα (ανοίγουν με τον ίδιο κωδικό)."
            : "Ο φάκελος της εφαρμογής δεν επιτρέπει εγγραφή, οπότε τα δεδομένα είναι στον φάκελο του χρήστη των Windows."));
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        row.Controls.Add(Ui.Button("Άνοιγμα φακέλου", (_, _) => { try { Process.Start(new ProcessStartInfo { FileName = Vault.DataFolder, UseShellExecute = true }); } catch { } }));
        row.Controls.Add(Ui.Button("Εξαγωγή αντιγράφου…", (_, _) => ExportCopy(), null, "Αποθηκεύει το κρυπτογραφημένο αρχείο δεδομένων π.χ. σε USB. Ανοίγει μόνο με τον κωδικό."));
        body.Controls.Add(row);
        body.Controls.Add(Heading("Αντίγραφα ασφαλείας"));
        var keepRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        keepRow.Controls.Add(new Label { Text = "Να κρατιούνται τα", AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
        var keep = new NumericUpDown { Minimum = 5, Maximum = 200, Value = Math.Clamp(AppSettings.Current.BackupsToKeep, 5, 200), Width = 70 };
        keep.ValueChanged += (_, _) => { AppSettings.Current.BackupsToKeep = (int)keep.Value; AppSettings.Current.Save(); session.BackupsToKeep = (int)keep.Value; };
        keepRow.Controls.Add(keep);
        keepRow.Controls.Add(new Label { Text = "πιο πρόσφατα αντίγραφα", AutoSize = true, Margin = new Padding(6, 6, 0, 0) });
        body.Controls.Add(keepRow);
        body.Controls.Add(Note($"Υπάρχουν {VaultSession.ListBackups().Count} αντίγραφα. Η επαναφορά γίνεται από το κουμπί «Αντίγραφα ασφαλείας» του κεντρικού παραθύρου."));
        return page;
    }

    private void RefreshTemplates()
    {
        var selected = templateList.SelectedIndex;
        templateList.Items.Clear();
        foreach (var t in data.Templates)
            templateList.Items.Add($"{(t.Id == data.ActiveTemplate.Id ? "★ " : "    ")}{t.Name}   ·   {t.WidthMm:0.#}×{t.HeightMm:0.#} mm   ·   {t.Fields.Count} πεδία   ·   {t.Created:dd/MM/yyyy}");
        if (templateList.Items.Count > 0) templateList.SelectedIndex = Math.Clamp(selected, 0, templateList.Items.Count - 1);
    }

    private void RefreshPrinters()
    {
        printerList.Items.Clear();
        foreach (var p in data.Printers)
            printerList.Items.Add($"{(p.PrinterName.Length == 0 ? "(προεπιλεγμένος)" : p.PrinterName)}   ·   X {p.OffsetXmm:+0.0;-0.0;0} mm, Y {p.OffsetYmm:+0.0;-0.0;0} mm{(p.Rotation != 0 ? ", " + PrinterCalibration.RotationText(p.Rotation) : "")}{(p.PaperSourceName.Length > 0 ? ", " + p.PaperSourceName : "")}");
        if (printerList.Items.Count == 0) printerList.Items.Add("Δεν υπάρχουν διορθώσεις ακόμη.");
    }

    private CardTemplate? SelectedTemplate => templateList.SelectedIndex >= 0 && templateList.SelectedIndex < data.Templates.Count ? data.Templates[templateList.SelectedIndex] : null;

    private bool Persist()
    {
        try { persist(); DataChanged = true; return true; }
        catch (Exception ex) { AppLog.Error("settings-save", ex); Ui.Error(this, "Δεν ήταν δυνατή η αποθήκευση.\n\n" + ex.Message, "Σφάλμα"); return false; }
    }

    private void SetActive()
    {
        if (SelectedTemplate is not { } t) return;
        data.ActiveTemplateId = t.Id; Persist(); RefreshTemplates();
    }

    private void EditTemplate()
    {
        if (SelectedTemplate is not { } t) return;
        using var form = new CardProfileForm(data, t, persist);
        if (form.ShowDialog(this) == DialogResult.OK) DataChanged = true;
        RefreshTemplates(); RefreshPrinters();
    }

    private void ImportTemplate()
    {
        using var import = new TemplateImportForm(data.ActiveTemplate);
        if (import.ShowDialog(this) != DialogResult.OK || import.Result is null) return;
        data.Templates.Add(import.Result);
        var makeActive = Ui.Confirm(this, "Να γίνει η νέα κάρτα η ενεργή (αυτή που θα τυπώνεται);", "Νέα κάρτα", warning: false);
        if (makeActive) data.ActiveTemplateId = import.Result.Id;
        if (!Persist()) { data.Templates.Remove(import.Result); return; }
        RefreshTemplates();
        templateList.SelectedIndex = data.Templates.Count - 1;
        Ui.Info(this, "Η κάρτα δημιουργήθηκε. Τώρα θα ανοίξει η διάταξη: μετακινήστε τα πεδία στις γραμμές της νέας κάρτας και πατήστε «Αποθήκευση».", "Νέα κάρτα");
        EditTemplate();
    }

    private void DuplicateTemplate()
    {
        if (SelectedTemplate is not { } t) return;
        var name = Prompt("Όνομα αντιγράφου", t.Name + " (αντίγραφο)");
        if (name is null) return;
        data.Templates.Add(t.Clone(name)); Persist(); RefreshTemplates();
    }

    private void RenameTemplate()
    {
        if (SelectedTemplate is not { } t) return;
        var name = Prompt("Νέο όνομα κάρτας", t.Name);
        if (name is null) return;
        t.Name = name; Persist(); RefreshTemplates();
    }

    private void DeleteTemplate()
    {
        if (SelectedTemplate is not { } t) return;
        if (data.Templates.Count == 1) { Ui.Info(this, "Πρέπει να υπάρχει τουλάχιστον μία κάρτα.", "Διαγραφή κάρτας"); return; }
        if (t.Id == data.ActiveTemplate.Id) { Ui.Info(this, "Αυτή είναι η ενεργή κάρτα. Ορίστε πρώτα άλλη ως ενεργή.", "Διαγραφή κάρτας"); return; }
        if (!Ui.Confirm(this, $"Να διαγραφεί η κάρτα «{t.Name}»; (κρατιέται αντίγραφο ασφαλείας)", "Διαγραφή κάρτας")) return;
        session.Backup($"Πριν τη διαγραφή κάρτας {t.Name}");
        data.Templates.Remove(t); Persist(); RefreshTemplates();
    }

    private void ResetPrinter()
    {
        var index = printerList.SelectedIndex;
        if (index < 0 || index >= data.Printers.Count) return;
        var p = data.Printers[index];
        if (!Ui.Confirm(this, $"Να μηδενιστεί η διόρθωση του εκτυπωτή «{p.PrinterName}»;", "Εκτυπωτές")) return;
        data.Printers.RemoveAt(index); Persist(); RefreshPrinters();
    }

    private void ExportCopy()
    {
        using var dialog = new SaveFileDialog { Title = "Εξαγωγή κρυπτογραφημένου αντιγράφου", FileName = $"{AppInfo.Name} - {DateTime.Now:yyyy-MM-dd}.vault", Filter = "Δεδομένα " + AppInfo.Name + " (*.vault)|*.vault" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { persist(); session.ExportCopy(dialog.FileName); Ui.Info(this, "Το αντίγραφο αποθηκεύτηκε. Ανοίγει μόνο με τον κωδικό της εφαρμογής.", "Εξαγωγή"); }
        catch (Exception ex) { Ui.Error(this, ex.Message, "Εξαγωγή"); }
    }

    private string? Prompt(string title, string value)
    {
        using var form = new Form { Text = title, Width = 440, Height = 170, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
        Ui.Prepare(form);
        var box = new TextBox { Text = value, Dock = DockStyle.Top };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var ok = Ui.Button("OK", (_, _) => { form.DialogResult = DialogResult.OK; form.Close(); }, "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => form.Close()));
        form.Padding = new Padding(12); form.Controls.Add(box); form.Controls.Add(buttons); form.AcceptButton = ok;
        return form.ShowDialog(this) == DialogResult.OK && box.Text.Trim().Length > 0 ? box.Text.Trim() : null;
    }
}

/// <summary>Asks for the current password before a sensitive action.</summary>
internal sealed class PasswordCheckForm : Form
{
    public PasswordCheckForm(VaultSession session)
    {
        Ui.Prepare(this, "security");
        Text = "Επιβεβαίωση κωδικού"; Width = 420; Height = 190; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; MaximizeBox = false; MinimizeBox = false;
        var box = new TextBox { UseSystemPasswordChar = true, Dock = DockStyle.Top };
        var label = new Label { Text = "Γράψτε τον τωρινό κωδικό:", Dock = DockStyle.Top, Height = 28 };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var ok = Ui.Button("OK", (_, _) =>
        {
            if (session.VerifyPassword(box.Text)) { DialogResult = DialogResult.OK; Close(); }
            else Ui.Info(this, "Λάθος κωδικός.", "Επιβεβαίωση");
        }, "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => Close()));
        Padding = new Padding(14); Controls.Add(box); Controls.Add(label); Controls.Add(buttons); AcceptButton = ok;
    }
}

/// <summary>Clickable preview of a theme: window, sidebar and accent colours with its name.</summary>
internal sealed class ThemeTile : Control
{
    public ThemeMode Mode { get; }
    private readonly string name, hint;
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Selected { get; set; }

    public ThemeTile(ThemeMode mode, string name, string hint)
    {
        Mode = mode; this.name = name; this.hint = hint;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(172, 112); Margin = new Padding(0, 0, 10, 10); Cursor = Cursors.Hand; Tag = "keep";
        Ui.Tips.SetToolTip(this, hint);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme.Resolve(Mode); var ui = Theme.Current;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? ui.Surface);
        var preview = new Rectangle(4, 4, Width - 8, 62);
        using (var w = new SolidBrush(p.Window)) g.FillRectangle(w, preview);
        using (var side = new SolidBrush(p.Sidebar)) g.FillRectangle(side, preview.X, preview.Y, 34, preview.Height);
        using (var surf = new SolidBrush(p.Surface)) g.FillRectangle(surf, preview.X + 42, preview.Y + 8, preview.Width - 50, 26);
        using (var text = new SolidBrush(p.Text)) g.FillRectangle(text, preview.X + 48, preview.Y + 14, 60, 5);
        using (var muted = new SolidBrush(p.TextMuted)) g.FillRectangle(muted, preview.X + 48, preview.Y + 23, 40, 4);
        using (var accent = new SolidBrush(p.Accent)) g.FillRectangle(accent, preview.X + 42, preview.Y + 42, 52, 12);
        using (var danger = new SolidBrush(p.Danger)) g.FillRectangle(danger, preview.X + 100, preview.Y + 42, 24, 12);
        using (var navText = new SolidBrush(p.SidebarText)) { for (var i = 0; i < 4; i++) g.FillRectangle(navText, preview.X + 8, preview.Y + 10 + i * 12, 18, 3); }
        var hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
        using (var border = new Pen(Selected ? ui.Accent : hover ? ui.TextMuted : ui.Border, Selected ? 3f : 1f)) g.DrawRectangle(border, 2, 2, Width - 5, Height - 5);
        using var bold = Ui.Bold(-0.5f); using var small = new Font("Segoe UI", Ui.BaseSize - 2f);
        TextRenderer.DrawText(g, (Selected ? "✓ " : "") + name, bold, new Rectangle(6, 70, Width - 12, 20), ui.Text, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, hint, small, new Rectangle(6, 89, Width - 12, 18), ui.TextMuted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
