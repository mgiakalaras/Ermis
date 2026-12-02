using System.ComponentModel;

namespace KtelStudentCards;

internal sealed class MainForm : Form
{
    private const string AllGrades = "Όλες οι τάξεις";
    private const string AllSections = "Όλα τα τμήματα";

    private SchoolData data;
    private readonly VaultSession session;
    private readonly DataGridView grid = new();
    private readonly System.Windows.Forms.Timer lockTimer = new() { Interval = 15000 };
    private bool locking;
    private bool exitConfirmed;
    private readonly HashSet<Guid> selectedIds = [];
    private readonly ComboBox gradeFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 6, 8, 0) };
    private readonly ComboBox sectionFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 6, 8, 0) };
    private readonly TextBox search = new() { Width = 230, PlaceholderText = "Αναζήτηση (όνομα, διαδρομή…)", Margin = new Padding(0, 6, 8, 0) };
    private readonly Label summary = new() { AutoSize = true, Padding = new Padding(2, 8, 0, 0), Tag = "muted" };
    private readonly Label schoolLabel = new() { AutoSize = true, Tag = "muted", Margin = new Padding(2, 0, 0, 0) };
    private readonly Label cardLabel = new() { AutoSize = true, Tag = "muted", Margin = new Padding(2, 2, 0, 0) };
    private readonly Label emptyState = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Tag = "muted",
        Font = new Font("Segoe UI", 12f), Text = "Δεν υπάρχουν ακόμη μαθητές.\n\nΠάτησε «Εισαγωγή Excel» για να φέρεις τη λίστα του ΚΤΕΛ / MySchool\nή «＋ Νέος μαθητής» για χειροκίνητη καταχώριση."
    };

    public MainForm(VaultSession session, SchoolData data)
    {
        this.session = session; this.data = data;
        session.BackupsToKeep = AppSettings.Current.BackupsToKeep;
        Ui.Prepare(this, "start");
        Text = AppInfo.Title; MinimumSize = new Size(1080, 660); Size = new Size(1320, 800);
        StartPosition = FormStartPosition.CenterScreen;
        Shown += (_, _) =>
        {
            if (data.RepairedFields.Count == 0) return;
            try { session.Save(data); } catch (Exception ex) { AppLog.Error("repair-save", ex); }
            Ui.Info(this, "Τα στοιχεία κάποιων στηλών του Excel ήταν σε πεδία με άλλο όνομα από αυτό που τυπώνει η κάρτα, και θα έβγαιναν κενά.\n\nΜεταφέρθηκαν αυτόματα:\n• " +
                string.Join("\n• ", data.RepairedFields) + "\n\nΔεν χάθηκε κανένα στοιχείο.", "Διόρθωση πεδίων");
            data.RepairedFields.Clear();
        };

        // ── Sidebar ─────────────────────────────────────────────
        var sidebar = new TableLayoutPanel { Dock = DockStyle.Left, Width = 232, ColumnCount = 1, Padding = new Padding(12, 14, 12, 12), Tag = "sidebar" };
        var brand = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(2, 0, 0, 18) };
        brand.Controls.Add(new BrandMark { Size = new Size(46, 46), Margin = new Padding(0, 0, 10, 0) });
        var brandText = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 2, 0, 0) };
        brandText.Controls.Add(new Label { Text = AppInfo.Name, AutoSize = true, Font = Ui.Bold(5), Tag = "heading", Margin = new Padding(0) });
        brandText.Controls.Add(new Label { Text = AppInfo.Tagline, AutoSize = true, Font = new Font("Segoe UI", Ui.BaseSize - 1.5f), Margin = new Padding(1, 0, 0, 0) });
        brand.Controls.Add(brandText);
        sidebar.Controls.Add(brand);
        Button Nav(string text, string glyph, Action action, string tip, bool active = false)
        {
            var b = new NavButton(text, glyph, active);
            b.Click += (_, _) => action(); Ui.Tips.SetToolTip(b, tip);
            sidebar.Controls.Add(b); return b;
        }
        Nav("Μαθητές", "\uE716", () => grid.Focus(), "Λίστα μαθητών", active: true);
        Nav("Εισαγωγή Excel", "\uE8B5", ImportExcel, "Εισαγωγή λίστας από .xlsx ή .csv (Ctrl+I)");
        Nav("Εκτύπωση καρτών", "\uE749", PrintCards, "Επιλογή μαθητών και προεπισκόπηση (Ctrl+P)");
        Nav("Κάρτα & εκτυπωτής", "\uE8A1", EditCardProfile, "Θέσεις πεδίων, εκτυπωτής, δοκιμή ευθυγράμμισης");
        Nav("Στοιχεία σχολείου", "\uE7BE", EditSchool, "Σχολείο, διευθυντής/ντρια, έτος, φορέας, επιπλέον πεδία");
        Nav("Αντίγραφα ασφαλείας", "\uE81C", ShowBackups, "Επαναφορά από αυτόματο αντίγραφο");
        Nav("Ρυθμίσεις", "\uE713", () => OpenSettings(), "Θέμα, ασφάλεια, κάρτες, πεδία, εκτυπωτές, δεδομένα");
        Nav("Βοήθεια", "\uE897", () => HelpForm.ShowTopic(this, "start"), "Οδηγίες χρήσης (F1)");
        Nav("Σχετικά", "\uE946", () => { using var f = new AboutForm(); f.ShowDialog(this); }, "Έκδοση, επικοινωνία, τι νέο");
        var spacer = new Panel { Dock = DockStyle.Fill };
        sidebar.Controls.Add(spacer);
        Nav("Κλείδωμα", "\uE72E", LockNow, "Κλειδώνει την εφαρμογή (Ctrl+L)");
        sidebar.RowStyles.Clear();
        for (var i = 0; i < sidebar.Controls.Count; i++) sidebar.RowStyles.Add(sidebar.Controls[i] == spacer ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));

        // ── Content ────────────────────────────────────────────
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(18, 14, 18, 10) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        Controls.Add(root); Controls.Add(sidebar);

        var header = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 6) };
        header.Controls.Add(new Label { Text = "Μαθητές", AutoSize = true, Font = Ui.Bold(9), Tag = "heading" });
        header.Controls.Add(schoolLabel); header.Controls.Add(cardLabel);
        root.Controls.Add(header, 0, 0);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(0, 4, 0, 6) };
        toolbar.Controls.Add(Ui.Button("＋ Νέος μαθητής", (_, _) => AddStudent(), "primary", "Χειροκίνητη προσθήκη μαθητή (Ctrl+N)"));
        toolbar.Controls.Add(new Label { Text = "Τάξη", AutoSize = true, Margin = new Padding(18, 10, 4, 0) }); toolbar.Controls.Add(gradeFilter);
        toolbar.Controls.Add(sectionLabel); toolbar.Controls.Add(sectionFilter);
        toolbar.Controls.Add(search);
        var columnsButton = Ui.Button("Στήλες ▾", null, null, "Ποιες στήλες φαίνονται στον πίνακα (ή δεξί κλικ στους τίτλους των στηλών)", 32);
        columnsButton.Margin = new Padding(10, 3, 0, 3);
        columnsButton.Click += (_, _) => ShowColumnMenu(columnsButton, new Point(0, columnsButton.Height));
        toolbar.Controls.Add(columnsButton);
        root.Controls.Add(toolbar, 0, 1);
        gradeFilter.SelectedIndexChanged += GradeChanged;
        sectionFilter.SelectedIndexChanged += (_, _) => RefreshGrid(); search.TextChanged += (_, _) => RefreshGrid();

        grid.Dock = DockStyle.Fill; grid.ReadOnly = false; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false;
        grid.AutoGenerateColumns = false; grid.MultiSelect = false; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.RowHeadersVisible = false; grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.RowTemplate.Height = 34;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "SelectRow", HeaderText = "✓", Width = 42, MinimumWidth = 42, FillWeight = .35f, ReadOnly = false, ThreeState = false, SortMode = DataGridViewColumnSortMode.NotSortable, ToolTipText = "Επιλογή για εκτύπωση ή διαγραφή" });
        AddColumn("LastName", "Επώνυμο", 1.2f); AddColumn("FirstName", "Όνομα", 1.1f); AddColumn("FatherName", "Πατρώνυμο", 1.1f);
        AddColumn("Grade", "Τάξη", .55f); AddColumn("Section", "Τμήμα", .55f); AddColumn("Destination", "Περιγραφή διαδρομής", 1.1f);
        grid.ColumnHeaderMouseClick += (_, e) => { if (e.Button == MouseButtons.Right) ShowColumnMenu(grid, grid.PointToClient(Cursor.Position)); };
        grid.CurrentCellDirtyStateChanged += (_, _) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        grid.CellValueChanged += (_, e) => { if (!fillingCells) UpdateRowSelection(e.RowIndex, e.ColumnIndex); };
        grid.DataBindingComplete += (_, _) => FillUnboundCells();
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex != 0) EditSelected(); };
        grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete) { DeleteCurrentStudent(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter) { EditSelected(); e.Handled = true; }
        };
        grid.CellMouseDown += (_, e) => { if (e.Button == MouseButtons.Right && e.RowIndex >= 0) grid.CurrentCell = grid.Rows[e.RowIndex].Cells[Math.Max(1, e.ColumnIndex)]; };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Επεξεργασία μαθητή", null, (_, _) => EditSelected());
        menu.Items.Add("Εκτύπωση κάρτας αυτού του μαθητή", null, (_, _) => PrintCurrentStudent());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Διαγραφή μαθητή", null, (_, _) => DeleteCurrentStudent());
        grid.ContextMenuStrip = menu;
        var gridHost = new Panel { Dock = DockStyle.Fill };
        gridHost.Controls.Add(grid); gridHost.Controls.Add(emptyState); emptyState.BringToFront();
        root.Controls.Add(gridHost, 0, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = true, Padding = new Padding(0, 6, 0, 0) };
        actions.Controls.Add(Ui.Button("Καθαρισμός βάσης…", (_, _) => ClearDatabase(), "danger", "Για νέα σχολική χρονιά: διαγράφει όλους τους μαθητές (κρατιέται αντίγραφο ασφαλείας)"));
        actions.Controls.Add(Ui.Button("Διαγραφή προβολής", (_, _) => DeleteCurrentView(), "danger", "Διαγράφει όσους μαθητές φαίνονται τώρα στον πίνακα (με βάση τα φίλτρα)"));
        actions.Controls.Add(Ui.Button("Διαγραφή επιλεγμένων", (_, _) => DeleteCheckedStudents(), "danger", "Διαγράφει τους μαθητές με τσεκ στην πρώτη στήλη"));
        actions.Controls.Add(new Label { AutoSize = false, Width = 14 });
        actions.Controls.Add(Ui.Button("Διαγραφή μαθητή", (_, _) => DeleteCurrentStudent(), null, "Διαγράφει τον μαθητή της γραμμής που είναι επιλεγμένη (Delete)"));
        actions.Controls.Add(Ui.Button("Επεξεργασία μαθητή", (_, _) => EditSelected(), null, "Αλλαγή στοιχείων (ή διπλό κλικ στη γραμμή)"));
        actions.Controls.Add(new Label { AutoSize = false, Width = 14 });
        actions.Controls.Add(Ui.Button("Καθαρισμός επιλογής", (_, _) => ClearSelection()));
        actions.Controls.Add(Ui.Button("Επιλογή όλων", (_, _) => SelectAllVisible(), null, "Βάζει τσεκ σε όλους τους μαθητές που φαίνονται τώρα"));
        root.Controls.Add(actions, 0, 3);
        root.Controls.Add(summary, 0, 4);

        lockTimer.Tick += (_, _) =>
        {
            var minutes = AppSettings.Current.AutoLockMinutes;
            if (minutes > 0 && !locking && Idle.Duration >= TimeSpan.FromMinutes(minutes)) LockNow();
        };
        lockTimer.Start();
        Theme.Changed += OnThemeChanged;
        FormClosing += OnClosing;
        FormClosed += (_, _) => { Theme.Changed -= OnThemeChanged; lockTimer.Dispose(); };
        RefreshAll();
    }

    private void OnThemeChanged() { FillUnboundCells(); Invalidate(true); }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (!exitConfirmed && e.CloseReason == CloseReason.UserClosing && AppSettings.Current.ConfirmBeforeExit &&
            !Ui.Confirm(this, "Κλείσιμο της εφαρμογής;", AppInfo.Name, warning: false)) { e.Cancel = true; return; }
        try { session.Save(data); }
        catch (Exception ex)
        {
            AppLog.Error("close-save", ex);
            if (!Ui.Confirm(this, "Δεν αποθηκεύτηκαν τα δεδομένα: " + ex.Message + "\n\nΝα κλείσει η εφαρμογή χωρίς αποθήκευση;", "Σφάλμα αποθήκευσης")) e.Cancel = true;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.N: AddStudent(); return true;
            case Keys.Control | Keys.I: ImportExcel(); return true;
            case Keys.Control | Keys.P: PrintCards(); return true;
            case Keys.Control | Keys.F: search.Focus(); search.SelectAll(); return true;
            case Keys.Control | Keys.L: LockNow(); return true;
            case Keys.F1: HelpForm.ShowTopic(this, "start"); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Persist() => session.Save(data);

    private void LockNow()
    {
        if (locking) return;
        locking = true;
        try
        {
            try { session.Save(data); } catch (Exception ex) { AppLog.Error("lock-save", ex); }
            var owner = Form.ActiveForm is { } active && active != this && active.Visible ? active : this;
            using var screen = new LockScreen(session);
            screen.ShowDialog(owner);
            if (screen.ExitRequested) { exitConfirmed = true; Close(); }
        }
        finally { locking = false; }
    }

    private void OpenSettings(string? tab = null)
    {
        using var form = new SettingsForm(data, session, Persist, tab);
        form.ShowDialog(this);
        RefreshAll();
        if (form.LockRequested) LockNow();
        else if (form.PendingReimport is { } record) Reimport(record);
    }

    private void AddColumn(string property, string title, float weight) => grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = property, Name = property, HeaderText = title, FillWeight = weight, ReadOnly = true });

    private void RefreshAll()
    {
        schoolLabel.Text = string.Join("   ·   ", new[] { data.SchoolName, "Σχολικό έτος " + data.SchoolYear, data.CarrierName }.Where(x => !string.IsNullOrWhiteSpace(x)));
        cardLabel.Text = $"Ενεργή κάρτα: {data.ActiveTemplate.Name}";
        RebuildExtraColumns();
        var old = gradeFilter.SelectedItem?.ToString(); gradeFilter.SelectedIndexChanged -= GradeChanged;
        gradeFilter.Items.Clear(); gradeFilter.Items.Add(AllGrades);
        foreach (var x in data.Students.Select(s => s.Grade).Where(s => s.Length > 0).Distinct().OrderBy(s => s, StringComparer.CurrentCulture)) gradeFilter.Items.Add(x);
        gradeFilter.SelectedItem = old is not null && gradeFilter.Items.Contains(old) ? old : AllGrades;
        gradeFilter.SelectedIndexChanged += GradeChanged;
        RefreshSections(); RefreshGrid();
    }

    private readonly Label sectionLabel = new() { Text = "Τμήμα", AutoSize = true, Margin = new Padding(6, 10, 4, 0) };

    private void ShowColumnMenu(Control anchor, Point location)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripLabel("Στήλες που φαίνονται:") { Font = Ui.Bold() });
        foreach (DataGridViewColumn column in grid.Columns)
        {
            if (column.Name == "SelectRow") continue;
            var name = column.Name;
            var item = new ToolStripMenuItem(column.HeaderText) { Checked = column.Visible, CheckOnClick = true, Enabled = name is not ("LastName" or "FirstName") };
            item.CheckedChanged += (_, _) =>
            {
                var hidden = AppSettings.Current.HiddenColumns;
                hidden.RemoveAll(h => h == name);
                if (!item.Checked) hidden.Add(name);
                AppSettings.Current.Save(); ApplyColumnVisibility();
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Εμφάνιση όλων", null, (_, _) => { AppSettings.Current.HiddenColumns.Clear(); AppSettings.Current.Save(); ApplyColumnVisibility(); });
        Theme.StyleStrip(menu);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        BeginInvoke(() => menu.Show(anchor, location));
    }

    private void ApplyColumnVisibility()
    {
        var hidden = AppSettings.Current.HiddenColumns;
        foreach (DataGridViewColumn column in grid.Columns)
            if (column.Name != "SelectRow") column.Visible = !hidden.Contains(column.Name) || column.Name is "LastName" or "FirstName";
        var showSection = grid.Columns["Section"]?.Visible == true;
        sectionLabel.Visible = showSection; sectionFilter.Visible = showSection;
        if (!showSection && sectionFilter.Items.Count > 0 && sectionFilter.SelectedItem?.ToString() != AllSections) sectionFilter.SelectedItem = AllSections;
    }

    private void RebuildExtraColumns()
    {
        var wanted = data.ExtraFields.Select(f => "extra:" + f).ToList();
        foreach (var column in grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Name.StartsWith("extra:", StringComparison.Ordinal) && !wanted.Contains(c.Name)).ToList())
            grid.Columns.Remove(column);
        foreach (var field in data.ExtraFields)
            if (!grid.Columns.Contains("extra:" + field))
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "extra:" + field, HeaderText = field, FillWeight = 0.9f, ReadOnly = true });
        ApplyColumnVisibility();
    }

    private void GradeChanged(object? sender, EventArgs e) { RefreshSections(); RefreshGrid(); }

    private void RefreshSections()
    {
        var old = sectionFilter.SelectedItem?.ToString(); sectionFilter.Items.Clear(); sectionFilter.Items.Add(AllSections);
        var grade = gradeFilter.SelectedItem?.ToString();
        foreach (var x in data.Students.Where(s => grade == AllGrades || s.Grade == grade).Select(s => s.Section).Where(s => s.Length > 0).Distinct().OrderBy(s => s, StringComparer.CurrentCulture)) sectionFilter.Items.Add(x);
        sectionFilter.SelectedItem = old is not null && sectionFilter.Items.Contains(old) ? old : AllSections;
    }

    private void RefreshGrid()
    {
        var currentId = Selected()?.Id;
        var firstRow = grid.FirstDisplayedScrollingRowIndex;
        var rows = CurrentViewStudents();
        grid.DataSource = new BindingList<Student>(rows);
        FillUnboundCells();
        foreach (DataGridViewRow row in grid.Rows)
            if (row.DataBoundItem is Student s && s.Id == currentId && grid.Columns.Count > 1) { grid.CurrentCell = row.Cells[1]; break; }
        if (firstRow >= 0 && firstRow < grid.RowCount) { try { grid.FirstDisplayedScrollingRowIndex = firstRow; } catch (InvalidOperationException) { } }
        emptyState.Visible = data.Students.Count == 0;
        UpdateSummary(rows.Count);
    }

    /// <summary>Check boxes and extra-field cells are not data-bound; the grid clears them when it (re)binds, so refill after every binding.</summary>
    private bool fillingCells;

    private void FillUnboundCells()
    {
        if (fillingCells) return;
        fillingCells = true;
        try
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.DataBoundItem is not Student s) continue;
                row.Cells["SelectRow"].Value = selectedIds.Contains(s.Id);
                foreach (var field in data.ExtraFields)
                    if (grid.Columns.Contains("extra:" + field)) row.Cells["extra:" + field].Value = s.Extra.TryGetValue(field, out var v) ? v : "";
            }
        }
        finally { fillingCells = false; }
    }

    private void UpdateSummary(int? visible = null)
    {
        var count = visible ?? CurrentViewStudents().Count;
        var grades = data.Students.Select(s => s.Grade).Where(x => x.Length > 0).Distinct().Count();
        summary.Text = $"{count} μαθητές στην προβολή  ·  {data.Students.Count} συνολικά  ·  {selectedIds.Count} με τσεκ  ·  {grades} τάξεις  ·  🔒 Κρυπτογραφημένα (AES-256){(Vault.IsPortable ? " · portable" : "")}";
    }

    private Student? Selected() => grid.CurrentRow?.DataBoundItem as Student;

    private Student? RequireSelected(string action)
    {
        var s = Selected();
        if (s is null) MessageBox.Show(this, $"Επίλεξε πρώτα έναν μαθητή από τον πίνακα για {action}.", "Δεν έχει επιλεγεί μαθητής", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return s;
    }

    private void AddStudent()
    {
        var s = new Student();
        if (gradeFilter.SelectedItem is string g && g != AllGrades) s.Grade = g;
        if (sectionFilter.SelectedItem is string sec && sec != AllSections) s.Section = sec;
        if (StudentDialog.Show(this, s, data.ExtraFields)) { data.Students.Add(s); SaveAndRefresh(); }
    }

    private void EditSelected() { var s = RequireSelected("επεξεργασία"); if (s is not null && StudentDialog.Show(this, s, data.ExtraFields)) SaveAndRefresh(); }

    private void DeleteCurrentStudent()
    {
        var s = RequireSelected("διαγραφή"); if (s is null) return;
        if (MessageBox.Show(this, $"Να διαγραφεί ο/η {s.LastName} {s.FirstName} ({s.Grade}{(s.Section.Length > 0 ? " " + s.Section : "")});", "Διαγραφή μαθητή",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        session.Backup($"Πριν τη διαγραφή {s.LastName} {s.FirstName}");
        data.Students.Remove(s); selectedIds.Remove(s.Id); SaveAndRefresh();
    }

    private void UpdateRowSelection(int rowIndex, int columnIndex)
    {
        if (columnIndex != 0 || rowIndex < 0 || rowIndex >= grid.Rows.Count || grid.Rows[rowIndex].DataBoundItem is not Student student) return;
        if (grid.Rows[rowIndex].Cells["SelectRow"].Value is true) selectedIds.Add(student.Id); else selectedIds.Remove(student.Id);
        UpdateSummary();
    }

    private void SelectAllVisible() { foreach (var student in CurrentViewStudents()) selectedIds.Add(student.Id); RefreshGrid(); }

    private void ClearSelection() { selectedIds.Clear(); RefreshGrid(); }

    private void DeleteCheckedStudents()
    {
        var ids = selectedIds.ToHashSet();
        var students = data.Students.Where(s => ids.Contains(s.Id)).ToList();
        if (students.Count == 0) { MessageBox.Show(this, "Δεν έχεις βάλει τσεκ σε κανέναν μαθητή. Χρησιμοποίησε τα κουτάκια της πρώτης στήλης.", "Διαγραφή επιλεγμένων", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        var visibleIds = CurrentViewStudents().Select(s => s.Id).ToHashSet();
        var hiddenNote = students.Count(s => !visibleIds.Contains(s.Id)) is var hidden and > 0 ? $"\n\nΠροσοχή: {hidden} από αυτούς δεν φαίνονται τώρα στον πίνακα (άλλη τάξη ή φίλτρο)." : "";
        if (MessageBox.Show(this, $"Να διαγραφούν οι {students.Count} μαθητές με τσεκ;{hiddenNote}\n\nΘα κρατηθεί αντίγραφο ασφαλείας.", "Διαγραφή επιλεγμένων",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        session.Backup($"Πριν τη διαγραφή {students.Count} επιλεγμένων");
        data.Students.RemoveAll(s => ids.Contains(s.Id)); selectedIds.Clear(); SaveAndRefresh();
    }

    private void DeleteCurrentView()
    {
        var students = CurrentViewStudents();
        if (students.Count == 0) { MessageBox.Show(this, "Η τρέχουσα προβολή δεν έχει μαθητές.", "Διαγραφή προβολής", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        var grade = gradeFilter.SelectedItem?.ToString() ?? AllGrades; var section = sectionFilter.SelectedItem?.ToString() ?? AllSections;
        var all = students.Count == data.Students.Count;
        if (MessageBox.Show(this, $"Να διαγραφούν {students.Count} μαθητές που φαίνονται τώρα στον πίνακα;\n\nΤάξη: {grade}\nΤμήμα: {section}\nΑναζήτηση: {(search.Text.Trim().Length == 0 ? "—" : search.Text.Trim())}" +
                (all ? "\n\nΠΡΟΣΟΧΗ: είναι ΟΛΟΙ οι μαθητές της βάσης." : "") + "\n\nΘα κρατηθεί αντίγραφο ασφαλείας.",
                "Διαγραφή προβολής", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        session.Backup($"Πριν τη διαγραφή προβολής ({students.Count})");
        var ids = students.Select(s => s.Id).ToHashSet(); data.Students.RemoveAll(s => ids.Contains(s.Id)); selectedIds.ExceptWith(ids); SaveAndRefresh();
    }

    private void ClearDatabase()
    {
        using var form = new Form { Text = "Καθαρισμός βάσης — νέα σχολική χρονιά", Width = 620, Height = 430, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
        Ui.Prepare(form, "newyear");
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), FlowDirection = FlowDirection.TopDown, WrapContents = false };
        layout.Controls.Add(new Label
        {
            Text = $"Θα διαγραφούν:\n• όλοι οι μαθητές ({data.Students.Count}) και όλα τα στοιχεία τους (αριθμοί δελτίων, μητρώα, διαδρομές)\n" +
                   $"• τα αρχεία Excel που έχουν εισαχθεί φέτος ({data.Imports.Count})\n• τα δικά σας πεδία που δεν τυπώνονται στην κάρτα\n\n" +
                   "Τα πεδία της κάρτας μένουν, άδεια, έτοιμα για τη νέα εισαγωγή. Πριν τη διαγραφή κρατιέται αυτόματα αντίγραφο ασφαλείας.",
            AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 10)
        });
        var keep = new CheckBox { Text = "Να κρατηθούν τα στοιχεία σχολείου, η διάταξη της κάρτας και οι εκτυπωτές (συνιστάται)", Checked = true, AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 6) };
        var forgetMap = new CheckBox { Text = "Να ξεχαστούν και οι αντιστοιχίσεις στηλών Excel (επιστροφή στις αρχικές του ΚΤΕΛ)", AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 12) };
        layout.Controls.Add(keep); layout.Controls.Add(forgetMap);
        layout.Controls.Add(new Label { Text = "Για επιβεβαίωση γράψε τη λέξη ΔΙΑΓΡΑΦΗ:", AutoSize = true });
        var confirm = new TextBox { Width = 220, CharacterCasing = CharacterCasing.Upper };
        layout.Controls.Add(confirm);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(10) };
        var ok = Ui.Button("Διαγραφή όλων", (_, _) => { form.DialogResult = DialogResult.OK; form.Close(); }, "danger"); ok.Enabled = false;
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => { form.DialogResult = DialogResult.Cancel; form.Close(); }));
        confirm.TextChanged += (_, _) => ok.Enabled = confirm.Text.Trim() is "ΔΙΑΓΡΑΦΗ" or "ΔΙΑΓΡΑΦΉ";
        form.Controls.Add(layout); form.Controls.Add(buttons);
        if (form.ShowDialog(this) != DialogResult.OK) return;

        var backupOk = session.Backup($"Πριν τον καθαρισμό βάσης ({data.Students.Count})");
        if (!backupOk && data.Students.Count > 0 &&
            MessageBox.Show(this, "Δεν ήταν δυνατό να κρατηθεί αντίγραφο ασφαλείας. Να συνεχιστεί ο καθαρισμός;", "Αντίγραφο ασφαλείας", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        var fresh = new SchoolData();
        if (keep.Checked)
        {
            fresh.SchoolName = data.SchoolName; fresh.Director = data.Director; fresh.CarrierName = data.CarrierName;
            fresh.Templates = data.Templates.Select(t => t.Clone()).ToList(); fresh.ActiveTemplateId = data.ActiveTemplateId;
            fresh.Printers = data.Printers.Select(p => p.Clone()).ToList(); fresh.LastPrinter = data.LastPrinter;
            // Only the school's own fields that the card prints are kept (empty).
            var onCard = fresh.Templates.SelectMany(t => t.Fields).Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            fresh.ExtraFields = StudentFields.Custom(data).Where(f => onCard.Contains("extra:" + f)).ToList();
        }
        if (!forgetMap.Checked) fresh.ColumnMap = new Dictionary<string, string>(data.ColumnMap, StringComparer.OrdinalIgnoreCase);
        fresh.Normalize();
        data = fresh; selectedIds.Clear(); search.Clear();
        if (!SaveAndRefresh()) return;
        MessageBox.Show(this, "Η βάση καθαρίστηκε. Αν χρειαστεί, μπορείς να γυρίσεις πίσω από «Αντίγραφα ασφαλείας».", "Καθαρισμός ολοκληρώθηκε", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowBackups()
    {
        using var dialog = new BackupDialog(session);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Restored is null) return;
        session.Backup("Πριν την επαναφορά αντιγράφου");
        data = dialog.Restored; selectedIds.Clear();
        if (SaveAndRefresh()) Ui.Info(this, $"Η επαναφορά ολοκληρώθηκε ({data.Students.Count} μαθητές).", "Αντίγραφα ασφαλείας");
    }

    private bool SaveAndRefresh()
    {
        var ok = true;
        try { session.Save(data); }
        catch (Exception ex)
        {
            ok = false;
            MessageBox.Show(this, "Η αλλαγή έγινε αλλά ΔΕΝ αποθηκεύτηκε στον δίσκο.\nΘα γίνει νέα προσπάθεια στο κλείσιμο της εφαρμογής.\n\nΛεπτομέρειες: " + ex.Message, "Σφάλμα αποθήκευσης", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        RefreshAll();
        return ok;
    }

    private void EditCardProfile()
    {
        using var form = new CardProfileForm(data, data.ActiveTemplate, Persist);
        form.ShowDialog(this);
        RefreshAll();
    }

    private void RememberPrinter(string? printer)
    {
        if (printer is null || printer == data.LastPrinter) return;
        data.LastPrinter = printer;
        try { session.Save(data); } catch (Exception ex) { AppLog.Error("printer-save", ex); }
    }

    private void PrintCards()
    {
        if (data.Students.Count == 0) { MessageBox.Show(this, "Δεν υπάρχουν μαθητές. Κάνε πρώτα «Εισαγωγή Excel».", "Εκτύπωση καρτών", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        using var selection = new PrintSelectionForm(data, CurrentViewStudents(), selectedIds, Selected(),
            gradeFilter.SelectedItem?.ToString(), sectionFilter.SelectedItem?.ToString());
        if (selection.ShowDialog(this) != DialogResult.OK) return;
        RememberPrinter(CardPrinting.PrintCards(this, data, data.ActiveTemplate, data.CalibrationFor, selection.SelectedStudents));
    }

    private void PrintCurrentStudent()
    {
        var s = RequireSelected("εκτύπωση"); if (s is null) return;
        RememberPrinter(CardPrinting.PrintCards(this, data, data.ActiveTemplate, data.CalibrationFor, [s], $"Κάρτα ΚΤΕΛ - {s.LastName} {s.FirstName}"));
    }

    private List<Student> CurrentViewStudents()
    {
        var grade = gradeFilter.SelectedItem?.ToString() ?? AllGrades; var section = sectionFilter.SelectedItem?.ToString() ?? AllSections; var term = search.Text.Trim();
        return data.Students.Where(s => (grade == AllGrades || s.Grade == grade) && (section == AllSections || s.Section == section))
            .Where(s => term.Length == 0 || string.Join(" ", s.FirstName, s.LastName, s.FatherName, s.Grade, s.Section, s.Destination, string.Join(" ", s.Extra.Values)).Contains(term, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(s => s.Grade, StringComparer.CurrentCulture).ThenBy(s => s.Section, StringComparer.CurrentCulture).ThenBy(s => s.LastName, StringComparer.CurrentCulture).ThenBy(s => s.FirstName, StringComparer.CurrentCulture).ToList();
    }

    private void EditSchool()
    {
        using var form = new Form { Text = "Στοιχεία σχολείου", Width = 580, Height = 420, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false };
        Ui.Prepare(form, "start");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 7 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var school = new TextBox { Text = data.SchoolName, Dock = DockStyle.Fill };
        var director = new TextBox { Text = data.Director, Dock = DockStyle.Fill };
        var year = new TextBox { Text = data.SchoolYear, Dock = DockStyle.Fill, PlaceholderText = "π.χ. 2026-2027" };
        var carrier = new TextBox { Text = data.CarrierName, Dock = DockStyle.Fill, PlaceholderText = "π.χ. ΚΤΕΛ ΣΑΜΟΥ" };
        AddLine(layout, 0, "Σχολείο", school); AddLine(layout, 1, "Διευθυντής/ντρια", director); AddLine(layout, 2, "Σχολικό έτος", year);
        AddLine(layout, 3, "Συγκοινωνιακός φορέας", carrier);
        var note = new Label { Text = "Τα πεδία των μαθητών (π.χ. αριθμός δελτίου) και η αντιστοίχιση των στηλών Excel ρυθμίζονται από Ρυθμίσεις → «Πεδία» και «Excel».", AutoSize = true, MaximumSize = new Size(500, 0), Tag = "muted", Margin = new Padding(0, 8, 0, 0) };
        layout.Controls.Add(note, 0, 5); layout.SetColumnSpan(note, 2);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(10) };
        var ok = Ui.Button("Αποθήκευση", (_, _) => { form.DialogResult = DialogResult.OK; form.Close(); }, "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => { form.DialogResult = DialogResult.Cancel; form.Close(); }));
        form.Controls.Add(layout); form.Controls.Add(buttons); form.AcceptButton = ok;
        form.FormClosing += (_, e) =>
        {
            if (form.DialogResult != DialogResult.OK) return;
            var y = year.Text.Trim();
            if (y.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(y, @"^\d{4}\s*[-–/]\s*\d{2,4}$") &&
                MessageBox.Show(form, "Το σχολικό έτος συνήθως γράφεται π.χ. 2026-2027, ώστε να τυπωθεί σωστά στην κάρτα. Να κρατηθεί όπως το έγραψες;", "Σχολικό έτος", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                e.Cancel = true;
        };
        if (form.ShowDialog(this) != DialogResult.OK) return;
        data.SchoolName = school.Text.Trim(); data.Director = director.Text.Trim(); data.SchoolYear = year.Text.Trim(); data.CarrierName = carrier.Text.Trim();
        SaveAndRefresh();
    }

    private static void AddLine(TableLayoutPanel p, int row, string label, Control input) { p.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 4, 4) }, 0, row); p.Controls.Add(input, 1, row); }

    private void ImportExcel()
    {
        using var picker = new OpenFileDialog { Title = "Επιλογή αρχείου μαθητών (ΚΤΕΛ / MySchool)", Filter = "Excel ή CSV (*.xlsx;*.csv)|*.xlsx;*.csv|Όλα τα αρχεία (*.*)|*.*" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        ExcelReader.ImportData importData;
        try { importData = ExcelReader.Read(picker.FileName); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Δεν έγινε εισαγωγή", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
        if (importData.Rows.Count < 2) { MessageBox.Show(this, "Το αρχείο χρειάζεται μια γραμμή με τίτλους στηλών και τουλάχιστον έναν μαθητή.", "Δεν έγινε εισαγωγή", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        var record = new ImportRecord { FileName = Path.GetFileName(picker.FileName), SchoolYear = importData.SchoolYear, Rows = importData.Rows };
        var same = data.Imports.FirstOrDefault(r => string.Equals(r.FileName, record.FileName, StringComparison.OrdinalIgnoreCase));
        if (same is not null) record.Id = same.Id; // the same file again: its students are updated, not duplicated
        RunImport(record, reimport: false);
    }

    /// <summary>Imports again a file kept from this year, with a corrected column matching. Its students are replaced.</summary>
    internal void Reimport(ImportRecord record)
    {
        var count = data.Students.Count(s => s.SourceId == record.Id);
        if (!Ui.Confirm(this, $"Οι {count} μαθητές του αρχείου «{record.FileName}» θα φορτωθούν ξανά, με την αντιστοίχιση στηλών που θα διαλέξετε τώρα.\n" +
            "Όσες αλλαγές κάνατε με το χέρι σε αυτούς τους μαθητές θα χαθούν. Κρατιέται αντίγραφο ασφαλείας.\n\nΣυνέχεια;", "Επανεισαγωγή", warning: false)) return;
        RunImport(record, reimport: true);
    }

    private void RunImport(ImportRecord record, bool reimport)
    {
        using var wizard = new ImportDialog(record.Rows, data, record.FileName, reimport);
        if (wizard.ShowDialog(this) != DialogResult.OK) return;
        session.Backup($"Πριν την {(reimport ? "επανεισαγωγή" : "εισαγωγή")} {Path.GetFileNameWithoutExtension(record.FileName)}");
        foreach (var (header, target) in wizard.Choices) StudentFields.Remember(data, header, target);
        var removed = 0;
        if (reimport)
        {
            var gone = data.Students.Where(s => s.SourceId == record.Id).Select(s => s.Id).ToHashSet();
            removed = data.Students.RemoveAll(s => gone.Contains(s.Id)); selectedIds.ExceptWith(gone);
        }
        var added = 0; var updated = 0; var noName = 0; var ambiguousNames = new List<string>();
        string? schoolFromFile = null, carrierFromFile = null;
        foreach (var values in record.Rows.Skip(1))
        {
            if (values.All(string.IsNullOrWhiteSpace)) continue;
            string Value(int col) => col < values.Count ? values[col].Trim() : "";
            var student = new Student { SourceId = record.Id };
            foreach (var (target, col) in wizard.Mapping)
            {
                if (target == StudentFields.SchoolTarget) schoolFromFile ??= NullIfEmpty(Value(col));
                else if (target == StudentFields.CarrierTarget) carrierFromFile ??= NullIfEmpty(Value(col));
                else StudentFields.Set(student, target, Value(col));
            }
            if (student.FirstName.Length == 0 || student.LastName.Length == 0) { noName++; continue; }
            var matches = data.Students.Where(existing => Same(existing.FirstName, student.FirstName) && Same(existing.LastName, student.LastName) &&
                (student.Grade.Length == 0 || existing.Grade.Length == 0 || Same(existing.Grade, student.Grade))).ToList();
            var exact = matches.Where(existing => student.FatherName.Length == 0 || existing.FatherName.Length == 0 || Same(existing.FatherName, student.FatherName)).ToList();
            if (exact.Count == 1) { MergeStudent(exact[0], student); exact[0].SourceId ??= record.Id; updated++; }
            else if (exact.Count > 1) ambiguousNames.Add($"{student.LastName} {student.FirstName} ({student.Grade})");
            else { data.Students.Add(student); added++; }
        }
        data.Imports.RemoveAll(r => r.Id == record.Id);
        data.Imports.Add(record);
        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(record.SchoolYear) && record.SchoolYear != data.SchoolYear) { data.SchoolYear = record.SchoolYear; notes.Add($"Σχολικό έτος: {record.SchoolYear}"); }
        // School and carrier are filled only when empty, so a name the school typed (e.g. with lower-case letters) is never replaced.
        if (schoolFromFile is not null && data.SchoolName.Length == 0) { data.SchoolName = schoolFromFile; notes.Add($"Σχολείο: {schoolFromFile}"); }
        if (carrierFromFile is not null && data.CarrierName.Length == 0) { data.CarrierName = carrierFromFile; notes.Add($"Συγκοινωνιακός φορέας: {carrierFromFile}"); }
        SaveAndRefresh();

        var message = reimport ? $"Ξαναφορτώθηκαν: {added + updated} μαθητές (πριν ήταν {removed})" : $"Νέοι μαθητές: {added}\nΕνημερώθηκαν υπάρχοντες: {updated}";
        if (noName > 0) message += $"\nΓραμμές χωρίς όνομα/επώνυμο (παραλείφθηκαν): {noName}";
        if (ambiguousNames.Count > 0)
            message += $"\n\nΔεν εισήχθησαν {ambiguousNames.Count} εγγραφές, επειδή ταιριάζουν με περισσότερους από έναν υπάρχοντες μαθητές. Έλεγξέ τες χειροκίνητα:\n• " +
                       string.Join("\n• ", ambiguousNames.Take(10)) + (ambiguousNames.Count > 10 ? $"\n… και άλλες {ambiguousNames.Count - 10}" : "");
        if (notes.Count > 0) message += "\n\nΣυμπληρώθηκαν από το αρχείο:\n" + string.Join("\n", notes);
        var empty = data.ActiveTemplate.Fields.Where(f => data.Students.Count > 0 && FieldTools.CountFilled(data, f.Key) == 0).Select(f => CardPrinting.FieldLabel(f.Key)).ToList();
        if (empty.Count > 0) message += $"\n\n⚠ Πεδία της κάρτας χωρίς στοιχεία: {string.Join(", ", empty)}.\nΑν κάποια στήλη πήγε σε λάθος πεδίο: Ρυθμίσεις → Excel → «Επανεισαγωγή».";
        MessageBox.Show(this, message, reimport ? "Ολοκλήρωση επανεισαγωγής" : "Ολοκλήρωση εισαγωγής", MessageBoxButtons.OK, ambiguousNames.Count > 0 || empty.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool Same(string left, string right) => string.Equals(string.Join(" ", left.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), string.Join(" ", right.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), StringComparison.CurrentCultureIgnoreCase);

    private static void MergeStudent(Student existing, Student incoming)
    {
        if (existing.FatherName.Length == 0) existing.FatherName = incoming.FatherName;
        if (incoming.Grade.Length > 0) existing.Grade = incoming.Grade;
        if (incoming.Section.Length > 0) existing.Section = incoming.Section;
        if (incoming.Destination.Length > 0) existing.Destination = incoming.Destination;
        foreach (var pair in incoming.Extra) if (pair.Value.Length > 0) existing.Extra[pair.Key] = pair.Value;
    }
}
