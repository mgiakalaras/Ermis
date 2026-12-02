namespace KtelStudentCards;

internal sealed class StudentDialog : Form
{
    private StudentDialog(Student source, IReadOnlyList<string> extraFields)
    {
        Text = source.FirstName.Length == 0 && source.LastName.Length == 0 ? "Νέος μαθητής" : "Στοιχεία μαθητή";
        Ui.Prepare(this, "students");
        Width = 500; Height = Math.Min(780, 400 + Math.Max(0, extraFields.Count - 1) * 40);
        FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; MaximizeBox = false; MinimizeBox = false;
        var fields = new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
        var names = new[] { "Όνομα", "Επώνυμο", "Πατρώνυμο", "Τάξη", "Τμήμα", "Περιγραφή διαδρομής" }.Concat(extraFields).ToList();
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Όνομα"] = source.FirstName, ["Επώνυμο"] = source.LastName, ["Πατρώνυμο"] = source.FatherName,
            ["Τάξη"] = source.Grade, ["Τμήμα"] = source.Section, ["Περιγραφή διαδρομής"] = source.Destination
        };
        foreach (var name in extraFields) values[name] = source.Extra.GetValueOrDefault(name, "");
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 8), ColumnCount = 2, RowCount = names.Count, AutoScroll = true };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150)); panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < names.Count; i++)
        {
            var required = i < 2;
            var label = new Label { Text = names[i] + (required ? " *" : ""), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 9, 6, 4) };
            var box = new TextBox { Text = values.GetValueOrDefault(names[i], ""), Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
            panel.Controls.Add(label, 0, i); panel.Controls.Add(box, 1, i); fields[names[i]] = box;
        }
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(10) };
        var save = Ui.Button("Αποθήκευση", null, "primary"); save.DialogResult = DialogResult.OK;
        var cancel = Ui.Button("Ακύρωση", null); cancel.DialogResult = DialogResult.Cancel;
        var hint = new Label { Text = "* υποχρεωτικό", AutoSize = true, Tag = "muted", Margin = new Padding(0, 9, 20, 0) };
        buttons.Controls.Add(save); buttons.Controls.Add(cancel); buttons.Controls.Add(hint);
        Controls.Add(panel); Controls.Add(buttons); AcceptButton = save; CancelButton = cancel;
        Shown += (_, _) => fields.GetValueOrDefault("Όνομα")?.Focus();
        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK) return;
            if (string.IsNullOrWhiteSpace(fields["Όνομα"].Text) || string.IsNullOrWhiteSpace(fields["Επώνυμο"].Text))
            { MessageBox.Show(this, "Συμπλήρωσε το όνομα και το επώνυμο του μαθητή.", "Λείπουν στοιχεία", MessageBoxButtons.OK, MessageBoxIcon.Information); e.Cancel = true; return; }
            source.FirstName = fields["Όνομα"].Text.Trim(); source.LastName = fields["Επώνυμο"].Text.Trim(); source.FatherName = fields["Πατρώνυμο"].Text.Trim();
            source.Grade = fields["Τάξη"].Text.Trim(); source.Section = fields["Τμήμα"].Text.Trim(); source.Destination = fields["Περιγραφή διαδρομής"].Text.Trim();
            // Keep values of fields that are not shown any more (e.g. a field removed from the list), so nothing is lost.
            foreach (var name in extraFields) source.Extra[name] = fields[name].Text.Trim();
        };
    }

    public static bool Show(IWin32Window owner, Student student, IReadOnlyList<string> extraFields)
    {
        using var form = new StudentDialog(student, extraFields);
        return form.ShowDialog(owner) == DialogResult.OK;
    }
}

internal sealed class ImportDialog : Form
{
    public const string Skip = StudentFields.Skip;
    private readonly DataGridView grid = new();
    private readonly List<string> headers = [];
    /// <summary>Field → column index, for the columns that are imported.</summary>
    public Dictionary<string, int> Mapping { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Every column title with the field chosen for it (also «skip»), to remember for next time.</summary>
    public List<(string Header, string Target)> Choices { get; } = [];

    public ImportDialog(List<List<string>> rows, SchoolData data, string fileName, bool reimport = false)
    {
        Ui.Prepare(this, "import");
        Text = reimport ? $"Επανεισαγωγή «{fileName}» — διόρθωση αντιστοίχισης" : $"Εισαγωγή «{fileName}» — αντιστοίχιση στηλών";
        Width = 940; Height = 660; MinimumSize = new Size(780, 500); StartPosition = FormStartPosition.CenterParent;
        var targets = StudentFields.ImportTargets(data);
        var firstRow = rows[0];
        var sample = rows.Skip(1).FirstOrDefault(r => r.Any(v => !string.IsNullOrWhiteSpace(v))) ?? [];
        var instructions = new Label
        {
            Text = $"Βρέθηκαν {firstRow.Count} στήλες και {rows.Count - 1} γραμμές. Για κάθε στήλη του Excel διαλέξτε σε ποιο πεδίο της κάρτας πηγαίνει " +
                   "(η εφαρμογή έχει ήδη προτείνει). Ό,τι δεν χρειάζεται → «Παράλειψη». Υποχρεωτικά: Επώνυμο και Όνομα. Οι επιλογές σας θυμούνται για την επόμενη φορά.",
            Dock = DockStyle.Top, Height = 66, Padding = new Padding(16, 12, 12, 4)
        };
        grid.Dock = DockStyle.Fill; grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; grid.RowTemplate.Height = 34;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Στήλη του Excel", ReadOnly = true, FillWeight = 34 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Παράδειγμα (1η γραμμή)", ReadOnly = true, FillWeight = 30 });
        var combo = new DataGridViewComboBoxColumn { HeaderText = "Πάει στο πεδίο", FillWeight = 36, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton };
        combo.Items.Add(Skip); foreach (var target in targets) combo.Items.Add(target); grid.Columns.Add(combo);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < firstRow.Count; i++)
        {
            var header = string.IsNullOrWhiteSpace(firstRow[i]) ? $"Στήλη {i + 1}" : firstRow[i].Trim();
            headers.Add(header);
            var suggestion = StudentFields.Suggest(data, header);
            if (suggestion != Skip && !used.Add(suggestion)) suggestion = Skip; // never pre-fill the same field twice
            grid.Rows.Add(header, i < sample.Count ? sample[i] : "", suggestion);
        }
        grid.DataError += (_, e) => e.ThrowException = false;
        grid.CurrentCellDirtyStateChanged += (_, _) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        grid.CellValueChanged += (_, _) => HighlightDuplicates();
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12) };
        var ok = Ui.Button(reimport ? "Επανεισαγωγή" : "Εισαγωγή", null, "primary"); ok.DialogResult = DialogResult.OK;
        var cancel = Ui.Button("Ακύρωση", null); cancel.DialogResult = DialogResult.Cancel;
        bottom.Controls.Add(ok); bottom.Controls.Add(cancel);
        bottom.Controls.Add(new Label { Text = "Λείπει κάποιο πεδίο; Προσθέστε το από Ρυθμίσεις → Πεδία → «Νέο πεδίο».", AutoSize = true, Tag = "muted", Margin = new Padding(0, 10, 18, 0) });
        Controls.Add(grid); Controls.Add(bottom); Controls.Add(instructions); AcceptButton = ok; CancelButton = cancel;
        Shown += (_, _) => HighlightDuplicates();
        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK) return;
            if (grid.IsCurrentCellInEditMode) grid.EndEdit();
            Mapping.Clear(); Choices.Clear();
            for (var i = 0; i < grid.Rows.Count; i++)
            {
                var target = grid.Rows[i].Cells[2].Value?.ToString();
                if (string.IsNullOrWhiteSpace(target)) target = Skip;
                Choices.Add((headers[i], target));
                if (target == Skip) continue;
                if (Mapping.TryGetValue(target, out var other))
                {
                    MessageBox.Show(this, $"Το πεδίο «{target}» έχει δοθεί σε δύο στήλες:\n• {grid.Rows[other].Cells[0].Value}\n• {grid.Rows[i].Cells[0].Value}\n\nΆλλαξε τη μία σε άλλο πεδίο ή σε «Παράλειψη».",
                        "Διπλή αντιστοίχιση", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    e.Cancel = true; return;
                }
                Mapping[target] = i;
            }
            if (!Mapping.ContainsKey(StudentFields.FirstName) || !Mapping.ContainsKey(StudentFields.LastName))
            { MessageBox.Show(this, "Διάλεξε ποια στήλη είναι το «Όνομα» και ποια το «Επώνυμο».", "Λείπει αντιστοίχιση", MessageBoxButtons.OK, MessageBoxIcon.Information); e.Cancel = true; }
        };
    }

    private void HighlightDuplicates()
    {
        var counts = grid.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[2].Value?.ToString() ?? Skip).Where(v => v != Skip)
            .GroupBy(v => v, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (DataGridViewRow row in grid.Rows)
        {
            var value = row.Cells[2].Value?.ToString() ?? Skip;
            var p = Theme.Current;
            row.DefaultCellStyle.BackColor = counts.Contains(value) ? (p.IsDark ? Color.FromArgb(90, 40, 40) : Color.FromArgb(255, 225, 220)) : value == Skip ? p.SurfaceAlt : p.Surface;
            row.DefaultCellStyle.ForeColor = value == Skip ? p.TextMuted : p.Text;
        }
    }
}

/// <summary>Lists the automatic encrypted backups and restores one after confirmation.</summary>
internal sealed class BackupDialog : Form
{
    private readonly VaultSession session;
    private readonly ListBox list = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly Label details = new() { Dock = DockStyle.Bottom, Height = 46, Tag = "muted", Padding = new Padding(4, 6, 4, 0) };
    public SchoolData? Restored { get; private set; }

    public BackupDialog(VaultSession session)
    {
        this.session = session;
        Ui.Prepare(this, "backup");
        Text = "Αντίγραφα ασφαλείας"; Width = 680; Height = 500; MinimumSize = new Size(540, 380); StartPosition = FormStartPosition.CenterParent;
        var top = new Label
        {
            Text = "Η εφαρμογή κρατά αυτόματα κρυπτογραφημένο αντίγραφο πριν από κάθε εισαγωγή, διαγραφή ή καθαρισμό. " +
                   "Επίλεξε ένα αντίγραφο για να δεις τι περιέχει και πάτησε «Επαναφορά».",
            Dock = DockStyle.Top, Height = 56, Padding = new Padding(4, 8, 4, 0)
        };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 54, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4, 8, 4, 4) };
        var restore = Ui.Button("Επαναφορά επιλεγμένου", (_, _) => Restore(), "primary");
        var close = Ui.Button("Κλείσιμο", (_, _) => Close());
        var folder = Ui.Button("Άνοιγμα φακέλου", (_, _) =>
        {
            Directory.CreateDirectory(Vault.BackupFolder);
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = Vault.BackupFolder, UseShellExecute = true }); } catch { }
        });
        buttons.Controls.Add(restore); buttons.Controls.Add(close); buttons.Controls.Add(folder);
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 0, 12, 0) };
        body.Controls.Add(list); body.Controls.Add(details); body.Controls.Add(top);
        Controls.Add(body); Controls.Add(buttons); CancelButton = close;
        foreach (var backup in VaultSession.ListBackups()) list.Items.Add(backup);
        if (list.Items.Count == 0) { details.Text = "Δεν υπάρχουν ακόμη αντίγραφα ασφαλείας."; restore.Enabled = false; }
        else list.SelectedIndex = 0;
        list.SelectedIndexChanged += (_, _) => ShowDetails();
        ShowDetails();
    }

    private void ShowDetails()
    {
        if (list.SelectedItem is not BackupInfo backup) return;
        try
        {
            var data = session.ReadBackup(backup);
            details.Text = $"Περιέχει {data.Students.Count} μαθητές · {data.Students.Select(s => s.Grade).Where(g => g.Length > 0).Distinct().Count()} τάξεις · {data.Templates.Count} κάρτες · Σχολείο: {(data.SchoolName.Length == 0 ? "—" : data.SchoolName)} · Έτος {data.SchoolYear}";
        }
        catch (Exception ex) { details.Text = "Δεν μπορεί να διαβαστεί: " + ex.Message; }
    }

    private void Restore()
    {
        if (list.SelectedItem is not BackupInfo backup) return;
        SchoolData data;
        try { data = session.ReadBackup(backup); }
        catch (Exception ex) { Ui.Error(this, "Το αντίγραφο δεν μπορεί να διαβαστεί.\n\n" + ex.Message, "Επαναφορά"); return; }
        if (!Ui.Confirm(this, $"Τα τρέχοντα δεδομένα θα αντικατασταθούν από το αντίγραφο της {backup.Created:dd/MM/yyyy HH:mm} ({data.Students.Count} μαθητές).\n" +
                "Πριν την επαναφορά θα κρατηθεί αντίγραφο της τωρινής κατάστασης, ώστε να μπορείς να γυρίσεις πίσω.\n\nΝα γίνει η επαναφορά;", "Επιβεβαίωση επαναφοράς")) return;
        Restored = data; DialogResult = DialogResult.OK; Close();
    }
}
