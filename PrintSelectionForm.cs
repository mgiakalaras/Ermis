namespace KtelStudentCards;

internal sealed class PrintSelectionForm : Form
{
    private const string AllGrades = "Όλες οι τάξεις";
    private const string AllSections = "Όλα τα τμήματα";

    private sealed record StudentChoice(Student Student)
    {
        public override string ToString()
        {
            var group = string.Join(" ", new[] { Student.Grade, Student.Section }.Where(x => !string.IsNullOrWhiteSpace(x)));
            return $"{Student.LastName} {Student.FirstName}{(group.Length == 0 ? "" : $" ({group})")}";
        }
    }

    private readonly SchoolData school;
    private readonly List<Student> currentView;
    private readonly HashSet<Guid> selectedIds;
    private readonly RadioButton selectedOption = new() { AutoSize = true };
    private readonly RadioButton singleOption = new() { Text = "Ένας μαθητής", AutoSize = true };
    private readonly RadioButton viewOption = new() { AutoSize = true };
    private readonly RadioButton gradeOption = new() { Text = "Ολόκληρη τάξη", AutoSize = true };
    private readonly RadioButton sectionOption = new() { Text = "Ένα τμήμα", AutoSize = true };
    private readonly RadioButton allOption = new() { AutoSize = true };
    private readonly ComboBox studentPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AutoCompleteSource = AutoCompleteSource.ListItems, AutoCompleteMode = AutoCompleteMode.Append };
    private readonly ComboBox gradePicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    private readonly ComboBox sectionPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    private readonly Label count = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = Ui.Bold(1), Tag = "accent" };
    private readonly Button preview = Ui.Button("Προεπισκόπηση →", null, "primary", height: 38);
    private bool filling;

    public List<Student> SelectedStudents { get; private set; } = [];

    public PrintSelectionForm(SchoolData school, List<Student> currentView, IEnumerable<Guid> selectedIds, Student? current, string? currentGrade, string? currentSection)
    {
        this.school = school; this.currentView = currentView; this.selectedIds = selectedIds.ToHashSet();
        Ui.Prepare(this, "print");
        Text = "Εκτύπωση καρτών — ποιοι μαθητές;"; Width = 740; Height = 580;
        FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; MaximizeBox = false; MinimizeBox = false;
        selectedOption.Text = $"Οι μαθητές με τσεκ στον πίνακα ({this.selectedIds.Count})";
        viewOption.Text = $"Όσοι φαίνονται τώρα στον πίνακα ({currentView.Count})";
        allOption.Text = $"Όλοι οι μαθητές ({school.Students.Count})";

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.Controls.Add(new Label
        {
            Text = "Διάλεξε ποιες κάρτες θα τυπωθούν. Στο επόμενο βήμα ανοίγει προεπισκόπηση με όλες τις κάρτες· τίποτα δεν τυπώνεται πριν πατήσεις τον εκτυπωτή μέσα στην προεπισκόπηση.",
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var options = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(2) };
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320)); options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 6; i++) options.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        options.Controls.Add(selectedOption, 0, 0); options.SetColumnSpan(selectedOption, 2);
        options.Controls.Add(singleOption, 0, 1); options.Controls.Add(studentPicker, 1, 1);
        options.Controls.Add(viewOption, 0, 2); options.SetColumnSpan(viewOption, 2);
        options.Controls.Add(gradeOption, 0, 3); options.Controls.Add(gradePicker, 1, 3);
        var sectionPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
        sectionPanel.Controls.Add(new Label { Text = "της τάξης όπως επάνω:", AutoSize = true, Margin = new Padding(0, 8, 6, 0), Tag = "muted" }); sectionPanel.Controls.Add(sectionPicker);
        options.Controls.Add(sectionOption, 0, 4); options.Controls.Add(sectionPanel, 1, 4);
        // «Τμήμα» is not on the KTEL card: offer it only when the column is shown and the students have sections.
        var showSections = !AppSettings.Current.HiddenColumns.Contains("Section") && school.Students.Any(st => !string.IsNullOrWhiteSpace(st.Section));
        sectionOption.Visible = showSections; sectionPanel.Visible = showSections;
        options.Controls.Add(allOption, 0, 5); options.SetColumnSpan(allOption, 2);
        root.Controls.Add(options, 0, 1);
        root.Controls.Add(count, 0, 2);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(2) };
        var cancel = Ui.Button("Ακύρωση", null, height: 38); cancel.DialogResult = DialogResult.Cancel;
        preview.Click += (_, _) =>
        {
            SelectedStudents = GetSelection();
            if (SelectedStudents.Count == 0) { MessageBox.Show(this, "Η επιλογή δεν περιέχει μαθητές.", "Εκτύπωση καρτών", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (SelectedStudents.Count > 60 && MessageBox.Show(this, $"Επέλεξες {SelectedStudents.Count} κάρτες. Έχεις κάνει δοκιμή ευθυγράμμισης με μία κάρτα (Κάρτα & εκτυπωτής → Δοκιμαστική κάρτα);\n\nΝα συνεχίσω στην προεπισκόπηση;",
                    "Μεγάλη εκτύπωση", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            DialogResult = DialogResult.OK; Close();
        };
        buttons.Controls.Add(preview); buttons.Controls.Add(cancel); root.Controls.Add(buttons, 0, 3);
        Controls.Add(root); AcceptButton = preview; CancelButton = cancel;

        foreach (var student in school.Students.OrderBy(s => s.LastName, StringComparer.CurrentCulture).ThenBy(s => s.FirstName, StringComparer.CurrentCulture))
            studentPicker.Items.Add(new StudentChoice(student));
        filling = true;
        gradePicker.Items.Add(AllGrades);
        foreach (var grade in school.Students.Select(s => s.Grade).Where(g => !string.IsNullOrWhiteSpace(g)).Distinct().OrderBy(g => g, StringComparer.CurrentCulture)) gradePicker.Items.Add(grade);
        gradePicker.SelectedItem = currentGrade is not null && currentGrade != AllGrades && gradePicker.Items.Contains(currentGrade) ? currentGrade
            : gradePicker.Items.Count > 1 ? gradePicker.Items[1] : gradePicker.Items[0];
        PopulateSections(currentSection);
        var currentIndex = current is null ? -1 : studentPicker.Items.Cast<StudentChoice>().ToList().FindIndex(c => c.Student.Id == current.Id);
        if (studentPicker.Items.Count > 0) studentPicker.SelectedIndex = Math.Max(0, currentIndex);
        selectedOption.Enabled = this.selectedIds.Count > 0;
        if (this.selectedIds.Count > 0) selectedOption.Checked = true;
        else if (currentView.Count > 0) viewOption.Checked = true;
        else allOption.Checked = true;
        filling = false;

        gradePicker.SelectedIndexChanged += (_, _) => { if (!filling) { PopulateSections(null); UpdateCount(); } };
        sectionPicker.SelectedIndexChanged += (_, _) => UpdateCount(); studentPicker.SelectedIndexChanged += (_, _) => UpdateCount();
        foreach (var option in new[] { selectedOption, singleOption, viewOption, gradeOption, sectionOption, allOption }) option.CheckedChanged += (_, _) => UpdateControls();
        studentPicker.Enter += (_, _) => singleOption.Checked = true;
        UpdateControls();
    }

    private void PopulateSections(string? preferred)
    {
        var wasFilling = filling; filling = true;
        sectionPicker.Items.Clear(); sectionPicker.Items.Add(AllSections);
        var grade = gradePicker.SelectedItem?.ToString();
        var students = school.Students.Where(s => grade == AllGrades || s.Grade == grade);
        foreach (var section in students.Select(s => s.Section).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x, StringComparer.CurrentCulture)) sectionPicker.Items.Add(section);
        sectionPicker.SelectedItem = preferred is not null && sectionPicker.Items.Contains(preferred) ? preferred : sectionPicker.Items.Count > 1 ? sectionPicker.Items[1] : AllSections;
        filling = wasFilling;
    }

    private void UpdateControls()
    {
        studentPicker.Enabled = true;
        gradePicker.Enabled = gradeOption.Checked || sectionOption.Checked;
        sectionPicker.Enabled = sectionOption.Checked;
        UpdateCount();
    }

    private void UpdateCount()
    {
        var n = GetSelection().Count;
        count.Text = n == 1 ? "Θα ετοιμαστεί 1 κάρτα." : $"Θα ετοιμαστούν {n} κάρτες.";
        preview.Enabled = n > 0;
    }

    private List<Student> GetSelection()
    {
        IEnumerable<Student> result = [];
        var grade = gradePicker.SelectedItem?.ToString();
        if (selectedOption.Checked) result = school.Students.Where(s => selectedIds.Contains(s.Id));
        else if (singleOption.Checked && studentPicker.SelectedItem is StudentChoice choice) result = [choice.Student];
        else if (viewOption.Checked) result = currentView;
        else if (gradeOption.Checked) result = school.Students.Where(s => grade == AllGrades || s.Grade == grade);
        else if (sectionOption.Checked)
        {
            var section = sectionPicker.SelectedItem?.ToString();
            result = school.Students.Where(s => (grade == AllGrades || s.Grade == grade) && (section == AllSections || s.Section == section));
        }
        else if (allOption.Checked) result = school.Students;
        return result.OrderBy(s => s.Grade, StringComparer.CurrentCulture).ThenBy(s => s.Section, StringComparer.CurrentCulture)
            .ThenBy(s => s.LastName, StringComparer.CurrentCulture).ThenBy(s => s.FirstName, StringComparer.CurrentCulture).ToList();
    }
}
