using System.Diagnostics;
using System.Reflection;

namespace KtelStudentCards;

internal sealed record HelpTopic(string Key, string Title, string[] Lines);

internal static class HelpContent
{
    // Lines starting with "# " are sub-headings, "• " bullets, "1. " steps, "! " notes.
    public static readonly HelpTopic[] Topics =
    [
        new("start", "Πρώτα βήματα",
        [
            "Η εφαρμογή τυπώνει τα στοιχεία των μαθητών πάνω στις κενές κάρτες ΚΤΕΛ. Τυπώνει μόνο τα κείμενα· η κάρτα μπαίνει στον εκτυπωτή.",
            "1. «Στοιχεία σχολείου»: σχολείο, διευθυντής/ντρια, σχολικό έτος (π.χ. 2026-2027), συγκοινωνιακός φορέας.",
            "2. «Εισαγωγή Excel»: φέρτε τη λίστα κάθε τάξης (.xlsx ή .csv).",
            "3. «Κάρτα & εκτυπωτής»: διαλέξτε εκτυπωτή και τροφοδοσία, κάντε δοκιμή ευθυγράμμισης.",
            "4. «Εκτύπωση καρτών»: διαλέξτε μαθητές, ελέγξτε την προεπισκόπηση και πατήστε τον εκτυπωτή μέσα σε αυτήν.",
            "! Όλα δουλεύουν χωρίς διαδίκτυο. Τα δεδομένα είναι κρυπτογραφημένα με τον κωδικό της εφαρμογής.",
        ]),
        new("import", "Εισαγωγή από Excel / MySchool",
        [
            "Πατήστε «Εισαγωγή Excel» και διαλέξτε το αρχείο. Η εφαρμογή αναγνωρίζει τις στήλες της λίστας ΚΤΕΛ (Συγκοινωνιακός φορέας, Ειδικό Μαθητικό Δελτίο Νο, Επώνυμο, Όνομα, Πατρώνυμο, Σχολείο, Τάξη, Α.Μ.Μ., Περιγραφή διαδρομής, Διαδρομή μονή / μετ' επιστροφής) και τις αναφορές MySchool.",
            "• Στο παράθυρο αντιστοίχισης φαίνεται η 1η γραμμή ως παράδειγμα. Αλλάξτε ό,τι δεν είναι σωστό.",
            "• Κόκκινη γραμμή = το ίδιο πεδίο δόθηκε σε δύο στήλες.",
            "• Κάθε στήλη πάει σε ένα από τα πεδία της κάρτας ή στην «Παράλειψη». Η εισαγωγή δεν φτιάχνει ποτέ μόνη της νέα πεδία. Αν χρειάζεστε δικό σας πεδίο: Ρυθμίσεις → Πεδία → «Νέο πεδίο».",
            "• Οι επιλογές σας θυμούνται: την επόμενη φορά, η ίδια στήλη (ακόμα κι από άλλο συνάδελφο) πάει αυτόματα στο ίδιο πεδίο. Διόρθωση: Ρυθμίσεις → Excel.",
            "# Πρότυπο Excel",
            "Ρυθμίσεις → Excel → «Κατέβασμα προτύπου Excel»: ένα αρχείο με τις σωστές στήλες και οδηγίες, για όσους συμπληρώνουν τη λίστα.",
            "# Έγινε λάθος αντιστοίχιση;",
            "Ρυθμίσεις → Excel → διαλέξτε το αρχείο → «Επανεισαγωγή με διόρθωση». Οι μαθητές του αρχείου φορτώνονται ξανά με τη σωστή αντιστοίχιση.",
            "• Αν ένας μαθητής υπάρχει ήδη, ενημερώνεται (δεν διπλογράφεται). Όσοι ταιριάζουν με περισσότερους από έναν αναφέρονται ονομαστικά για έλεγχο.",
            "! Πριν από κάθε εισαγωγή κρατιέται αυτόματα αντίγραφο ασφαλείας. Το αρχείο μπορεί να είναι ανοιχτό στο Excel.",
        ]),
        new("students", "Μαθητές: προβολή, επεξεργασία, διαγραφή",
        [
            "• Φίλτρο «Τάξη» και αναζήτηση πάνω από τον πίνακα. «Στήλες ▾» (ή δεξί κλικ στους τίτλους) = ποιες στήλες φαίνονται. Το «Τμήμα» είναι κρυφό από προεπιλογή· αν το εμφανίσετε, εμφανίζεται και το φίλτρο του.",
            "• Διπλό κλικ ή Enter = επεξεργασία. Delete = διαγραφή του επιλεγμένου.",
            "• Τα κουτάκια της πρώτης στήλης (τσεκ) επιλέγουν μαθητές για εκτύπωση ή διαγραφή. «Επιλογή όλων» βάζει τσεκ σε όσους φαίνονται.",
            "• Δεξί κλικ σε μαθητή → «Εκτύπωση κάρτας αυτού του μαθητή».",
            "! Οι κόκκινες ενέργειες ζητούν επιβεβαίωση και κρατούν αντίγραφο ασφαλείας.",
        ]),
        new("layout", "Διάταξη κάρτας",
        [
            "Στο αριστερό μέρος φαίνεται η κάρτα σε σωστή κλίμακα, με τα γράμματα στο μέγεθος που θα τυπωθούν.",
            "• Σύρετε ένα πεδίο με το ποντίκι ή επιλέξτε το και χρησιμοποιήστε τα βελάκια (0,5 mm, με Shift 0,1 mm).",
            "• «Θέση X» είναι πού αρχίζει το κείμενο. «Γραμμή Y» είναι η γραμμή πάνω στην οποία «κάθεται» (όπως οι διακεκομμένες γραμμές της κάρτας).",
            "• «Μέγεθος (pt)» και «Έντονα» για κάθε πεδίο. «＋ Προσθήκη» / «Αφαίρεση» πεδίων.",
            "• Η διάταξη είναι κοινή για όλους τους εκτυπωτές. Κάθε εκτυπωτής κρατά μόνο τη δική του «Διόρθωση X/Y», περιστροφή και τροφοδοσία.",
            "! Κλείνοντας με αλλαγές, η εφαρμογή ρωτά αν θέλετε αποθήκευση.",
        ]),
        new("newcard", "Νέα κάρτα από τα ΚΤΕΛ",
        [
            "Αν αλλάξει το σχέδιο της κάρτας, δεν χρειάζεται νέα εφαρμογή.",
            "1. Σαρώστε μια κενή κάρτα (σε σαρωτή ή πολυμηχάνημα) ως PDF ή εικόνα.",
            "2. Ρυθμίσεις → «Κάρτες» → «Νέα κάρτα από σάρωση…».",
            "3. Ανοίξτε τη σάρωση. Το πλαίσιο παίρνει το μέγεθος της κάρτας· σύρετέ το (ή βελάκια) ώστε να πέφτει στις άκρες της. Ελέγξτε πλάτος/ύψος σε mm.",
            "4. «Δημιουργία κάρτας» → ανοίγει η διάταξη με τις θέσεις της προηγούμενης κάρτας. Μετακινήστε τα πεδία στις νέες γραμμές και αποθηκεύστε.",
            "5. Ορίστε τη νέα κάρτα ως «Ενεργή». Οι παλιές κάρτες κρατιούνται και μπορείτε να γυρίσετε σε αυτές.",
        ]),
        new("fields", "Πεδία: τι τυπώνεται πού",
        [
            "Κάθε θέση στην κάρτα δείχνει σε ένα «πεδίο» των μαθητών (π.χ. Επώνυμο, Αριθμός δελτίου).",
            "• Στη «Διάταξη κάρτας» η λίστα δείχνει για κάθε πεδίο την τιμή του μαθητή-δείγματος και πόσοι μαθητές έχουν στοιχεία.",
            "• ⚠ και πορτοκαλί ‹κενό› σημαίνει ότι κανένας μαθητής δεν έχει τιμή σε αυτό το πεδίο: στην εκτύπωση θα βγει κενό.",
            "• Επιλέξτε το πεδίο και πατήστε «⇄ Αλλαγή πεδίου» για να διαλέξετε το σωστό (στο μενού φαίνεται πόσοι μαθητές έχουν στοιχεία).",
            "# Διπλά πεδία",
            "Αν το ίδιο στοιχείο υπάρχει με δύο ονόματα (π.χ. «Α.Μ.Μ.» και «Αριθμός μητρώου» από παλιότερες εισαγωγές), Ρυθμίσεις → «Πεδία» → «Συγχώνευση σε…».",
        ]),
        new("printer", "Ρύθμιση εκτυπωτή",
        [
            "Οι κάρτες μπαίνουν συνήθως στον Δίσκο 1 (πλαϊνός / χειροκίνητη τροφοδοσία).",
            "• Στην εφαρμογή: «Κάρτα & εκτυπωτής» → διαλέξτε εκτυπωτή → «Τροφοδοσία χαρτιού» = Tray 1 / χειροκίνητη → Αποθήκευση.",
            "• Στην οθόνη του εκτυπωτή, όταν βάζετε κάρτες στον Δίσκο 1: μέγεθος προσαρμοσμένο 152 × 95 mm (ή «Οποιοδήποτε») και τύπος «Χοντρό χαρτί / Cardstock», για να στερεώνεται σωστά το τόνερ.",
            "• Βάζετε λίγες κάρτες τη φορά (10–20).",
            "# Ποια όψη και ποια άκρη μπαίνει πρώτη",
            "Κόψτε ένα χαρτί 152 × 95 mm, σημαδέψτε ένα «Χ» πάνω αριστερά, τυπώστε «Δοκιμαστική κάρτα» και δείτε πού τυπώθηκε. Σημειώστε το δίπλα στον εκτυπωτή.",
            "# Η κάρτα μπαίνει όρθια ή βγαίνει ανάποδα",
            "«Κάρτα & εκτυπωτής» → «Περιστροφή»: «Ανάποδα 180°» αν τα στοιχεία βγαίνουν ανάποδα, «Στροφή 90° δεξιά/αριστερά» αν ο εκτυπωτής τραβά την κάρτα από τη στενή πλευρά (τότε στη ρύθμιση του δίσκου βάλτε μέγεθος 95 × 152 mm). Δοκιμάστε τη μία· αν βγει από την άλλη πλευρά, διαλέξτε την άλλη. Κάθε εκτυπωτής θυμάται τη δική του επιλογή.",
        ]),
        new("alignment", "Δοκιμή ευθυγράμμισης",
        [
            "1. «Δοκιμή σε A4»: τυπώνει σε απλό χαρτί το περίγραμμα της κάρτας με χάρακα. Βάλτε μια κενή κάρτα πάνω στο πλαίσιο και κοιτάξτε κόντρα στο φως. Αν ένα πεδίο δεν κάθεται στη γραμμή του, μετακινήστε το στη διάταξη.",
            "2. «Δοκιμαστική κάρτα»: τυπώνει μία κάρτα με δείγμα μαθητή. Πρώτα σε χαρτί κομμένο στο μέγεθος της κάρτας, μετά σε πραγματική κάρτα.",
            "3. Αν ΟΛΑ τα κείμενα έχουν μετακινηθεί μαζί, γράψτε πόσα mm στη «Διόρθωση X/Y» του εκτυπωτή (θετικό = δεξιά / κάτω). Αν βγαίνουν ανάποδα, τσεκάρετε «Η κάρτα βγαίνει ανάποδα».",
            "4. Αποθήκευση. Οι ρυθμίσεις κρατιούνται για τον συγκεκριμένο εκτυπωτή.",
        ]),
        new("print", "Εκτύπωση καρτών",
        [
            "1. «Εκτύπωση καρτών» → διαλέξτε ποιοι: με τσεκ, ένας μαθητής, όσοι φαίνονται, μία τάξη, ένα τμήμα ή όλοι.",
            "2. Ανοίγει το παράθυρο εκτύπωσης της εφαρμογής: αριστερά η προεπισκόπηση, δεξιά ο εκτυπωτής. Με ◀ ▶ βλέπετε όλες τις κάρτες.",
            "3. Η σαρωμένη κάρτα φαίνεται αχνά από πίσω μόνο για έλεγχο· δεν τυπώνεται. Αλλάζοντας εκτυπωτή, εφαρμόζεται αυτόματα η διόρθωσή του.",
            "4. Πατήστε «Εκτύπωση» μόνο αν όλα είναι σωστά. Το παράθυρο εκτύπωσης των Windows δεν χρησιμοποιείται πια.",
            "• Ο εκτυπωτής που προτείνεται αρχικά (Microsoft Print to PDF) αλλάζει από Ρυθμίσεις → Εκτυπωτές.",
            "! Για να ελέγξετε χωρίς να χαλάσετε κάρτα, διαλέξτε «Microsoft Print to PDF».",
        ]),
        new("security", "Κωδικός και ασφάλεια",
        [
            "• Τα δεδομένα αποθηκεύονται κρυπτογραφημένα (AES-256) στον φάκελο «Data» δίπλα στο πρόγραμμα. Χωρίς τον κωδικό δεν διαβάζονται.",
            "• Η εφαρμογή κλειδώνει μόνη της μετά από αδράνεια (Ρυθμίσεις → Ασφάλεια) ή με Ctrl+L.",
            "• Αλλαγή κωδικού: Ρυθμίσεις → Ασφάλεια. Ενημερώνονται και τα αντίγραφα ασφαλείας.",
            "# Αν ξεχαστεί ο κωδικός",
            "Στη σύνδεση πατήστε «Ξέχασα τον κωδικό» και γράψτε το κλειδί ανάκτησης που φυλάξατε. Μετά ορίζετε νέο κωδικό και παίρνετε νέο κλειδί.",
            "! Χωρίς κωδικό και χωρίς κλειδί ανάκτησης τα δεδομένα δεν ανοίγουν ποτέ. Φυλάξτε το κλειδί τυπωμένο σε ασφαλές μέρος.",
        ]),
        new("backup", "Αντίγραφα ασφαλείας και μεταφορά",
        [
            "• Πριν από κάθε εισαγωγή, διαγραφή, καθαρισμό ή επαναφορά κρατιέται αυτόματα αντίγραφο (Data\\Backups).",
            "• «Αντίγραφα ασφαλείας» → επιλέξτε ημερομηνία → δείτε τι περιέχει → «Επαναφορά».",
            "# Μεταφορά σε άλλον υπολογιστή",
            "Η εφαρμογή είναι portable: αντιγράψτε ολόκληρο τον φάκελό της (μαζί με τον «Data») σε USB ή άλλον υπολογιστή. Ανοίγει με τον ίδιο κωδικό.",
            "Ή: Ρυθμίσεις → Δεδομένα → «Εξαγωγή αντιγράφου…» και στον άλλο υπολογιστή, στην πρώτη εκκίνηση, «Άνοιγμα αρχείου δεδομένων».",
        ]),
        new("newyear", "Νέα σχολική χρονιά",
        [
            "1. «Καθαρισμός βάσης…» (κάτω δεξιά). Γράψτε ΔΙΑΓΡΑΦΗ για επιβεβαίωση. Σβήνονται οι μαθητές με όλα τους τα στοιχεία, τα αρχεία Excel της χρονιάς και τα δικά σας πεδία που δεν τυπώνονται. Τα πεδία της κάρτας μένουν άδεια. Από προεπιλογή κρατιούνται σχολείο, διάταξη κάρτας, εκτυπωτές και αντιστοίχιση στηλών.",
            "2. «Στοιχεία σχολείου» → νέο σχολικό έτος.",
            "3. Εισαγωγή των νέων λιστών.",
            "! Η προηγούμενη χρονιά μένει στα αντίγραφα ασφαλείας.",
        ]),
        new("problems", "Συχνά προβλήματα",
        [
            "# Τα κείμενα πέφτουν λίγο δίπλα από τις γραμμές",
            "Αν είναι όλα μαζί: «Διόρθωση X/Y» του εκτυπωτή. Αν είναι ένα πεδίο: μετακινήστε το στη διάταξη.",
            "# Ο εκτυπωτής σταματά με μήνυμα για μέγεθος/τύπο χαρτιού",
            "Ορίστε στον Δίσκο 1 μέγεθος 152 × 95 mm ή «Οποιοδήποτε μέγεθος / τύπος».",
            "# Λείπει ο αριθμός δελτίου ή ο Α.Μ.Μ. από την κάρτα",
            "Τα στοιχεία είναι σε πεδίο με άλλο όνομα. Ξανακάντε εισαγωγή του αρχείου (ενημερώνει τους υπάρχοντες) ή προσθέστε το σωστό πεδίο στη διάταξη.",
            "# «Λάθος κωδικός» ενώ είναι σωστός",
            "Ελέγξτε τη γλώσσα πληκτρολογίου (Ελληνικά/Αγγλικά) και τα κεφαλαία (Caps Lock).",
        ]),
        new("shortcuts", "Συντομεύσεις πληκτρολογίου",
        [
            "• Ctrl+N  νέος μαθητής",
            "• Ctrl+I  εισαγωγή Excel",
            "• Ctrl+P  εκτύπωση καρτών",
            "• Ctrl+F  αναζήτηση",
            "• Ctrl+L  κλείδωμα",
            "• F1      βοήθεια",
            "• Enter / Delete  επεξεργασία / διαγραφή του επιλεγμένου μαθητή",
        ]),
    ];
}

internal sealed class HelpForm : Form
{
    private readonly ListBox topics = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly RichTextBox body = new() { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false };

    private HelpForm(string? topic)
    {
        Ui.Prepare(this);
        Text = "Βοήθεια — " + AppInfo.Name; Width = 980; Height = 680; MinimumSize = new Size(760, 480); StartPosition = FormStartPosition.CenterParent;
        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
        split.Panel1.Padding = new Padding(10); split.Panel2.Padding = new Padding(18, 12, 18, 12);
        split.Panel1.Controls.Add(topics); split.Panel2.Controls.Add(body);
        Controls.Add(split);
        foreach (var t in HelpContent.Topics) topics.Items.Add(t.Title);
        topics.SelectedIndexChanged += (_, _) => Render();
        Load += (_, _) => { try { split.SplitterDistance = 280; } catch { } };
        var index = Array.FindIndex(HelpContent.Topics, t => t.Key == topic);
        Shown += (_, _) => topics.SelectedIndex = Math.Max(0, index);
        Theme.Changed += Render;
        FormClosed += (_, _) => Theme.Changed -= Render;
    }

    private void Render()
    {
        if (topics.SelectedIndex < 0) return;
        var topic = HelpContent.Topics[topics.SelectedIndex];
        var p = Theme.Current;
        body.Clear(); body.BackColor = p.Surface;
        void Add(string text, Font font, Color color, int indent = 0, int spacing = 6)
        {
            body.SelectionStart = body.TextLength; body.SelectionFont = font; body.SelectionColor = color; body.SelectionIndent = indent; body.SelectionHangingIndent = indent > 0 ? 14 : 0;
            body.AppendText(text + "\n");
            body.SelectionStart = body.TextLength; body.SelectionFont = new Font(font.FontFamily, spacing); body.AppendText("\n");
        }
        Add(topic.Title, Ui.Bold(6), p.Accent, 0, 4);
        foreach (var line in topic.Lines)
        {
            if (line.StartsWith("# ")) Add(line[2..], Ui.Bold(1.5f), p.Text, 0, 3);
            else if (line.StartsWith("! ")) Add("ⓘ  " + line[2..], new Font("Segoe UI", Ui.BaseSize, FontStyle.Italic), p.Warning, 0);
            else if (line.StartsWith("• ") || char.IsDigit(line[0])) Add(line, Ui.BaseFont, p.Text, 12, 3);
            else Add(line, Ui.BaseFont, p.Text);
        }
        body.SelectionStart = 0;
    }

    public static void ShowTopic(IWin32Window? owner, string? topic = null)
    {
        var form = new HelpForm(topic);
        if (owner is Form parent) { form.Owner = parent; }
        form.Show();
    }
}

internal sealed class AboutForm : Form
{
    public static string VersionText => AppInfo.Version;

    private const string MitLicense =
        "MIT License\r\n\r\nCopyright (c) 2026 Μάριος Γιακαλάρας (Nyx Systems)\r\n\r\n" +
        "Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the \"Software\"), " +
        "to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, " +
        "and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:\r\n\r\n" +
        "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.\r\n\r\n" +
        "THE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, " +
        "FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER " +
        "LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.";

    public AboutForm()
    {
        Ui.Prepare(this);
        Text = "Σχετικά με " + AppInfo.Name; Width = 720; Height = 560; MinimumSize = new Size(620, 480); StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false; MinimizeBox = false;

        // Header
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 132, ColumnCount = 2, Padding = new Padding(20, 14, 22, 8), Tag = "sidebar" };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.Controls.Add(new Wordmark { Size = new Size(330, 104), Margin = new Padding(0) }, 0, 0);
        var titles = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Anchor = AnchorStyles.Left, Margin = new Padding(8, 0, 0, 0) };
        titles.Controls.Add(new Label { Text = $"Έκδοση {AppInfo.Version}", AutoSize = true, Font = Ui.Bold(2), Tag = "heading" });
        titles.Controls.Add(new Label { Text = $"{AppInfo.Brand}  ·  Άδεια {AppInfo.License}", AutoSize = true, Margin = new Padding(0, 4, 0, 0) });
        titles.Controls.Add(new Label { Text = AppInfo.Author, AutoSize = true, Margin = new Padding(0, 2, 0, 0) });
        header.Controls.Add(titles, 1, 0);

        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
        tabs.TabPages.Add(InfoTab()); tabs.TabPages.Add(TextTab("Τι νέο", PlainText(AppInfo.ReadResource("CHANGELOG.md")))); tabs.TabPages.Add(DataTab()); tabs.TabPages.Add(TextTab("Άδεια χρήσης", MitLicense));

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(14, 9, 14, 8) };
        var ok = Ui.Button("Κλείσιμο", (_, _) => Close(), "primary");
        buttons.Controls.Add(ok);
        buttons.Controls.Add(Ui.Button("Αντιγραφή πληροφοριών", (_, _) =>
        {
            Clipboard.SetText($"{AppInfo.Title} {AppInfo.Version}\r\nWindows {Environment.OSVersion.Version} · .NET {Environment.Version}\r\nΔεδομένα: {Vault.DataFolder} ({(Vault.IsPortable ? "portable" : "φάκελος χρήστη")})");
            Ui.Info(this, "Οι πληροφορίες έκδοσης αντιγράφηκαν. Επικολλήστε τις σε email αν αναφέρετε κάποιο πρόβλημα.", "Σχετικά");
        }, null, "Για αναφορά προβλήματος"));
        Controls.Add(tabs); Controls.Add(header); Controls.Add(buttons); AcceptButton = ok; CancelButton = ok;
    }

    private static TabPage InfoTab()
    {
        var page = new TabPage("Πληροφορίες") { Padding = new Padding(20, 14, 20, 10) };
        var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Tag = "surface" };
        body.Controls.Add(new Label
        {
            Text = "Ο Ερμής τυπώνει τα στοιχεία των μαθητών πάνω στις κενές κάρτες ΚΤΕΛ (Ειδικό Μαθητικό Δελτίο). " +
                   "Εισάγει τις λίστες από Excel / MySchool, δείχνει προεπισκόπηση πάνω στη σαρωμένη κάρτα και θυμάται τη ρύθμιση κάθε εκτυπωτή. " +
                   "Λειτουργεί χωρίς διαδίκτυο και κρατά τα δεδομένα κρυπτογραφημένα με κωδικό.",
            AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(0, 0, 0, 14)
        });
        void Row(string label, string value, string? link = null)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
            row.Controls.Add(new Label { Text = label, Width = 150, Tag = "muted", Margin = new Padding(0, 3, 0, 0) });
            if (link is null) row.Controls.Add(new Label { Text = value, AutoSize = true, Margin = new Padding(0, 3, 0, 0) });
            else { var l = new LinkLabel { Text = value, AutoSize = true, Margin = new Padding(0, 3, 0, 0) }; l.LinkClicked += (_, _) => Open(link); row.Controls.Add(l); }
            body.Controls.Add(row);
        }
        Row("Ανάπτυξη", $"{AppInfo.Author}, {AppInfo.AuthorRole}");
        Row("Σχολείο", AppInfo.School);
        Row("Επικοινωνία", AppInfo.Email, $"mailto:{AppInfo.Email}?subject={Uri.EscapeDataString(AppInfo.Name + " " + AppInfo.Version)}");
        Row("Νέες εκδόσεις", "github.com/mgiakalaras", AppInfo.GitHub);
        Row("Έκδοση", $"{AppInfo.Version} (Windows {Environment.OSVersion.Version.Major}.{Environment.OSVersion.Version.Build}, .NET {Environment.Version.Major})");
        Row("Οικογένεια", $"{AppInfo.Brand} — «Silent systems. Relentless uptime.»");
        body.Controls.Add(new Label { Text = "Η εφαρμογή δεν συνδέεται ποτέ μόνη της στο διαδίκτυο. Οι σύνδεσμοι ανοίγουν στον browser ή στο email μόνο αν τους πατήσετε. Για αναβάθμιση αντικαταστήστε μόνο το αρχείο .exe· ο φάκελος Data μένει ως έχει.", AutoSize = true, MaximumSize = new Size(620, 0), Tag = "muted", Margin = new Padding(0, 14, 0, 0) });
        page.Controls.Add(body);
        return page;
    }

    private static TabPage DataTab()
    {
        var page = new TabPage("Δεδομένα & ασφάλεια") { Padding = new Padding(20, 14, 20, 10) };
        var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Tag = "surface" };
        body.Controls.Add(new Label { Text = "Φάκελος δεδομένων", AutoSize = true, Font = Ui.Bold(), Tag = "accent" });
        body.Controls.Add(new TextBox { Text = Vault.DataFolder, ReadOnly = true, Width = 620 });
        var open = new LinkLabel { Text = "Άνοιγμα φακέλου", AutoSize = true, Margin = new Padding(0, 4, 0, 12) };
        open.LinkClicked += (_, _) => Open(Vault.DataFolder);
        body.Controls.Add(open);
        body.Controls.Add(new Label
        {
            Text = "• Κρυπτογράφηση AES-256-GCM. Κλειδί από τον κωδικό με PBKDF2-SHA256 (600.000 επαναλήψεις).\n" +
                   "• Κλειδί ανάκτησης για την περίπτωση που ξεχαστεί ο κωδικός.\n" +
                   "• Αυτόματο κλείδωμα μετά από αδράνεια (Ρυθμίσεις → Ασφάλεια).\n" +
                   $"• Αυτόματα αντίγραφα ασφαλείας πριν από κάθε αλλαγή ({VaultSession.ListBackups().Count} αυτή τη στιγμή).\n" +
                   "• Τα στοιχεία δεν φεύγουν ποτέ από τον υπολογιστή. Η σαρωμένη κάρτα δεν τυπώνεται.",
            AutoSize = true, MaximumSize = new Size(620, 0)
        });
        page.Controls.Add(body);
        return page;
    }

    private static TabPage TextTab(string title, string text)
    {
        var page = new TabPage(title) { Padding = new Padding(10) };
        page.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"), Font = new Font("Segoe UI", Ui.BaseSize - 0.5f), BorderStyle = BorderStyle.None });
        return page;
    }

    private static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true }); } catch { }
    }

    /// <summary>Markdown changelog → readable plain text.</summary>
    private static string PlainText(string markdown) => string.Join("\n", markdown.Replace("\r", "").Split('\n').Select(line =>
    {
        var l = line.Replace("**", "").Replace("`", "");
        if (l.StartsWith("# ")) return "";
        if (l.StartsWith("## ")) return "▌ Έκδοση " + l[3..].ToUpperInvariant();
        if (l.StartsWith("### ")) return "  " + l[4..];
        if (l.StartsWith("- ")) return "     • " + l[2..];
        return l;
    })).Trim();
}
