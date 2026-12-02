using System.Drawing.Printing;

namespace KtelStudentCards;

internal static class PasswordRules
{
    public const int MinLength = 8;

    public static string? Problem(string password, string confirm)
    {
        if (password.Length < MinLength) return $"Ο κωδικός πρέπει να έχει τουλάχιστον {MinLength} χαρακτήρες.";
        if (password != confirm) return "Οι δύο κωδικοί δεν είναι ίδιοι.";
        if (password.Distinct().Count() < 4) return "Ο κωδικός είναι πολύ απλός. Χρησιμοποίησε πιο διαφορετικούς χαρακτήρες.";
        return null;
    }

    public static string Strength(string password)
    {
        if (password.Length == 0) return "";
        var score = 0;
        if (password.Length >= 8) score++;
        if (password.Length >= 12) score++;
        if (password.Any(char.IsDigit)) score++;
        if (password.Any(char.IsUpper) && password.Any(char.IsLower)) score++;
        if (password.Any(c => !char.IsLetterOrDigit(c))) score++;
        return score switch { <= 1 => "Αδύναμος", 2 or 3 => "Μέτριος", _ => "Καλός" };
    }
}

/// <summary>Shown once when there is no data file: new setup, move data from version 1, or open a copied data file.</summary>
internal sealed class FirstRunForm : Form
{
    private readonly RadioButton newOption = new() { Text = "Νέα εγκατάσταση (ξεκινάμε από την αρχή)", AutoSize = true, Checked = true };
    private readonly RadioButton migrateOption = new() { AutoSize = true };
    private readonly RadioButton openOption = new() { Text = "Άνοιγμα αρχείου δεδομένων από άλλον υπολογιστή ή USB (school.vault)", AutoSize = true };
    private readonly TextBox password = new() { UseSystemPasswordChar = true, Width = 300 };
    private readonly TextBox confirm = new() { UseSystemPasswordChar = true, Width = 300 };
    private readonly Label strength = Ui.Label("", "muted");
    private SchoolData? legacy;
    public VaultSession? Session { get; private set; }
    public SchoolData? Data { get; private set; }

    public FirstRunForm()
    {
        Ui.Prepare(this, "security");
        Text = AppInfo.Name + " — πρώτη ρύθμιση"; Width = 680; Height = 560; StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(26, 20, 26, 10), AutoScroll = true };
        var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
        header.Controls.Add(new BrandMark { Size = new Size(52, 52), Margin = new Padding(0, 0, 12, 0) });
        var title = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        title.Controls.Add(new Label { Text = "Καλώς ήρθατε στον " + AppInfo.Name, AutoSize = true, Font = Ui.Bold(7), Tag = "heading" });
        title.Controls.Add(Ui.Label("Τα στοιχεία των μαθητών θα προστατεύονται με κωδικό.", "muted"));
        header.Controls.Add(title);
        layout.Controls.Add(header);

        try { if (LegacyStore.Exists) legacy = LegacyStore.Load(); } catch (Exception ex) { AppLog.Error("legacy", ex); }
        layout.Controls.Add(newOption);
        if (legacy is not null)
        {
            migrateOption.Text = $"Μεταφορά των στοιχείων από την προηγούμενη έκδοση ({legacy.Students.Count} μαθητές, προφίλ κάρτας)";
            layout.Controls.Add(migrateOption); migrateOption.Checked = true;
        }
        layout.Controls.Add(openOption);

        var pwPanel = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 16, 0, 0) };
        pwPanel.Controls.Add(Ui.Label("Νέος κωδικός"), 0, 0); pwPanel.Controls.Add(password, 1, 0);
        pwPanel.Controls.Add(Ui.Label("Ξανά ο κωδικός"), 0, 1); pwPanel.Controls.Add(confirm, 1, 1);
        pwPanel.Controls.Add(strength, 1, 2);
        foreach (Control c in pwPanel.Controls) c.Margin = new Padding(0, 6, 10, 0);
        layout.Controls.Add(pwPanel);
        layout.Controls.Add(new Label
        {
            Text = $"Τουλάχιστον {PasswordRules.MinLength} χαρακτήρες. Ο κωδικός είναι κοινός για όσους χρησιμοποιούν την εφαρμογή στο σχολείο.\n" +
                   "Στο επόμενο βήμα θα πάρετε ένα κλειδί ανάκτησης για την περίπτωση που ξεχαστεί ο κωδικός.",
            AutoSize = true, MaximumSize = new Size(600, 0), Tag = "muted", Margin = new Padding(0, 10, 0, 0)
        });
        layout.Controls.Add(new Label { Text = "Φάκελος δεδομένων: " + Vault.DataFolder + (Vault.IsPortable ? "" : "\n(Ο φάκελος της εφαρμογής δεν επιτρέπει εγγραφή· χρησιμοποιείται ο φάκελος του χρήστη.)"), AutoSize = true, MaximumSize = new Size(600, 0), Tag = "muted", Margin = new Padding(0, 14, 0, 0) });

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(16, 10, 16, 10) };
        var ok = Ui.Button("Συνέχεια", (_, _) => Continue(), "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Έξοδος", (_, _) => { DialogResult = DialogResult.Cancel; Close(); }));
        Controls.Add(layout); Controls.Add(buttons); AcceptButton = ok;
        password.TextChanged += (_, _) => strength.Text = PasswordRules.Strength(password.Text) is { Length: > 0 } s ? "Ισχύς: " + s : "";
        foreach (var option in new[] { newOption, migrateOption, openOption })
            option.CheckedChanged += (_, _) => { password.Enabled = confirm.Enabled = !openOption.Checked; };
    }

    private void Continue()
    {
        if (openOption.Checked) { OpenExisting(); return; }
        var problem = PasswordRules.Problem(password.Text, confirm.Text);
        if (problem is not null) { Ui.Info(this, problem, "Κωδικός"); password.Focus(); return; }
        var data = migrateOption.Checked && legacy is not null ? legacy : new SchoolData().Normalize();
        UseWaitCursor = true;
        try
        {
            Session = Vault.Create(password.Text, data, out var recovery);
            Data = data;
            UseWaitCursor = false;
            using (var form = new RecoveryKeyForm(recovery, firstTime: true)) form.ShowDialog(this);
            if (migrateOption.Checked)
                Ui.Info(this, "Τα στοιχεία μεταφέρθηκαν. Το παλιό αρχείο της προηγούμενης έκδοσης δεν άλλαξε· μπορείτε να το κρατήσετε ως αντίγραφο:\n" + LegacyStore.FilePath, "Μεταφορά");
            DialogResult = DialogResult.OK; Close();
        }
        catch (Exception ex) { UseWaitCursor = false; AppLog.Error("create", ex); Ui.Error(this, "Δεν ήταν δυνατή η δημιουργία του αρχείου δεδομένων.\n\n" + ex.Message, "Σφάλμα"); }
    }

    private void OpenExisting()
    {
        using var picker = new OpenFileDialog { Title = "Επιλογή αρχείου δεδομένων", Filter = "Δεδομένα " + AppInfo.Name + " (*.vault)|*.vault" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        if (!Vault.LooksLikeVault(picker.FileName)) { Ui.Info(this, "Το αρχείο δεν είναι αρχείο δεδομένων της εφαρμογής.", "Άνοιγμα"); return; }
        try { File.Copy(picker.FileName, Vault.VaultPath, false); }
        catch (Exception ex) { Ui.Error(this, "Δεν ήταν δυνατή η αντιγραφή του αρχείου.\n\n" + ex.Message, "Άνοιγμα"); return; }
        using var login = new LoginForm();
        if (login.ShowDialog(this) == DialogResult.OK) { Session = login.Session; Data = login.Data; DialogResult = DialogResult.OK; Close(); }
    }
}

internal sealed class LoginForm : Form
{
    private readonly TextBox password = new() { UseSystemPasswordChar = true, Width = 300 };
    private readonly Label message = Ui.Label("", "warning");
    private int failures;
    public VaultSession? Session { get; private set; }
    public SchoolData? Data { get; private set; }

    public LoginForm()
    {
        Ui.Prepare(this, "security");
        Text = AppInfo.Name + " — σύνδεση"; Width = 470; Height = 330; StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = true;
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(30, 22, 30, 8) };
        var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 14) };
        header.Controls.Add(new BrandMark { Size = new Size(46, 46), Margin = new Padding(0, 0, 12, 0) });
        header.Controls.Add(new Label { Text = AppInfo.Name, AutoSize = true, Font = Ui.Bold(6), Tag = "heading", Margin = new Padding(0, 8, 0, 0) });
        layout.Controls.Add(header);
        layout.Controls.Add(Ui.Label("Κωδικός"));
        layout.Controls.Add(password);
        layout.Controls.Add(message);
        var forgot = new LinkLabel { Text = "Ξέχασα τον κωδικό", AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
        forgot.LinkClicked += (_, _) => Recover();
        layout.Controls.Add(forgot);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(16, 10, 16, 8) };
        var ok = Ui.Button("Άνοιγμα", (_, _) => TryUnlock(), "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Έξοδος", (_, _) => { DialogResult = DialogResult.Cancel; Close(); }));
        Controls.Add(layout); Controls.Add(buttons); AcceptButton = ok;
        Shown += (_, _) => password.Focus();
    }

    private async void TryUnlock()
    {
        if (password.Text.Length == 0) { password.Focus(); return; }
        Enabled = false; UseWaitCursor = true; message.Text = "Έλεγχος…";
        var text = password.Text;
        try
        {
            var (session, data) = await Task.Run(() => { var s = Vault.Unlock(text); return (s, s.Load()); });
            Session = session; Data = data; DialogResult = DialogResult.OK; Close();
        }
        catch (WrongPasswordException)
        {
            failures++;
            await Task.Delay(Math.Min(10, failures) * 700); // slows down guessing
            message.Text = $"Λάθος κωδικός ({failures}). Προσοχή στα κεφαλαία και στη γλώσσα πληκτρολογίου (Ελληνικά/Αγγλικά).";
            password.SelectAll();
        }
        catch (Exception ex) { AppLog.Error("unlock", ex); message.Text = ""; Ui.Error(this, ex.Message, "Δεν ήταν δυνατό το άνοιγμα"); }
        finally { Enabled = true; UseWaitCursor = false; password.Focus(); }
    }

    private void Recover()
    {
        using var prompt = new RecoveryPromptForm();
        if (prompt.ShowDialog(this) != DialogResult.OK || prompt.Session is null) return;
        using var change = new ChangePasswordForm(prompt.Session, requireCurrent: false);
        if (change.ShowDialog(this) != DialogResult.OK) return;
        var newKey = prompt.Session.NewRecoveryKey();
        using (var show = new RecoveryKeyForm(newKey, firstTime: false)) show.ShowDialog(this);
        Session = prompt.Session; Data = prompt.Session.Load(); DialogResult = DialogResult.OK; Close();
    }
}

internal sealed class RecoveryPromptForm : Form
{
    private readonly TextBox key = new() { Width = 420, CharacterCasing = CharacterCasing.Upper, Font = new Font("Consolas", 12f) };
    public VaultSession? Session { get; private set; }

    public RecoveryPromptForm()
    {
        Ui.Prepare(this, "security");
        Text = "Ανάκτηση με κλειδί"; Width = 520; Height = 260; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(24, 18, 24, 8) };
        layout.Controls.Add(new Label { Text = "Γράψτε το κλειδί ανάκτησης που φυλάξατε κατά την πρώτη ρύθμιση (π.χ. ABCD-EFGH-…). Μετά θα ορίσετε νέο κωδικό.", AutoSize = true, MaximumSize = new Size(460, 0) });
        key.Margin = new Padding(0, 12, 0, 0); layout.Controls.Add(key);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(16, 10, 16, 8) };
        var ok = Ui.Button("Συνέχεια", (_, _) => Check(), "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => Close()));
        Controls.Add(layout); Controls.Add(buttons); AcceptButton = ok;
    }

    private async void Check()
    {
        Enabled = false; UseWaitCursor = true;
        var text = key.Text;
        try { Session = await Task.Run(() => Vault.UnlockWithRecoveryKey(text)); DialogResult = DialogResult.OK; Close(); }
        catch (WrongPasswordException) { await Task.Delay(1500); Ui.Info(this, "Το κλειδί δεν είναι σωστό. Ελέγξτε ότι το γράψατε ολόκληρο.", "Ανάκτηση"); }
        catch (Exception ex) { Ui.Error(this, ex.Message, "Ανάκτηση"); }
        finally { Enabled = true; UseWaitCursor = false; }
    }
}

internal sealed class ChangePasswordForm : Form
{
    private readonly TextBox current = new() { UseSystemPasswordChar = true, Width = 280 };
    private readonly TextBox password = new() { UseSystemPasswordChar = true, Width = 280 };
    private readonly TextBox confirm = new() { UseSystemPasswordChar = true, Width = 280 };

    public ChangePasswordForm(VaultSession session, bool requireCurrent)
    {
        Ui.Prepare(this, "security");
        Text = requireCurrent ? "Αλλαγή κωδικού" : "Νέος κωδικός"; Width = 500; Height = requireCurrent ? 300 : 260; StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(22, 18, 22, 8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        var row = 0;
        if (requireCurrent) { layout.Controls.Add(Ui.Label("Τωρινός κωδικός"), 0, row); layout.Controls.Add(current, 1, row++); }
        layout.Controls.Add(Ui.Label("Νέος κωδικός"), 0, row); layout.Controls.Add(password, 1, row++);
        layout.Controls.Add(Ui.Label("Ξανά ο νέος"), 0, row); layout.Controls.Add(confirm, 1, row++);
        var hint = Ui.Label($"Τουλάχιστον {PasswordRules.MinLength} χαρακτήρες. Ενημερώνονται και τα αντίγραφα ασφαλείας.", "muted");
        layout.Controls.Add(hint, 0, row); layout.SetColumnSpan(hint, 2);
        foreach (Control c in layout.Controls) c.Margin = new Padding(0, 7, 6, 0);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(16, 10, 16, 8) };
        var ok = Ui.Button("Αποθήκευση", (_, _) =>
        {
            if (requireCurrent && !session.VerifyPassword(current.Text)) { Ui.Info(this, "Ο τωρινός κωδικός δεν είναι σωστός.", "Αλλαγή κωδικού"); return; }
            var problem = PasswordRules.Problem(password.Text, confirm.Text);
            if (problem is not null) { Ui.Info(this, problem, "Αλλαγή κωδικού"); return; }
            try { UseWaitCursor = true; session.ChangePassword(password.Text); }
            catch (Exception ex) { UseWaitCursor = false; AppLog.Error("password", ex); Ui.Error(this, "Ο κωδικός δεν άλλαξε.\n\n" + ex.Message, "Αλλαγή κωδικού"); return; }
            UseWaitCursor = false;
            Ui.Info(this, "Ο κωδικός άλλαξε. Ενημερώστε τους συναδέλφους που χρησιμοποιούν την εφαρμογή.", "Αλλαγή κωδικού");
            DialogResult = DialogResult.OK; Close();
        }, "primary");
        buttons.Controls.Add(ok); buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => Close()));
        Controls.Add(layout); Controls.Add(buttons); AcceptButton = ok;
    }
}

/// <summary>Shows the recovery key once, with copy/save/print, and asks the user to confirm it was stored.</summary>
internal sealed class RecoveryKeyForm : Form
{
    private readonly CheckBox stored = new() { Text = "Φύλαξα το κλειδί σε ασφαλές μέρος (π.χ. τυπωμένο στον φάκελο του σχολείου)", AutoSize = true };

    public RecoveryKeyForm(string key, bool firstTime)
    {
        Ui.Prepare(this, "security");
        Text = "Κλειδί ανάκτησης"; Width = 640; Height = 380; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        ControlBox = false;
        var layout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(24, 18, 24, 8) };
        layout.Controls.Add(new Label
        {
            Text = (firstTime ? "Η εφαρμογή είναι έτοιμη. " : "Νέο κλειδί ανάκτησης. Το προηγούμενο δεν ισχύει πια. ") +
                   "Αν ξεχαστεί ο κωδικός, τα δεδομένα ανοίγουν ΜΟΝΟ με αυτό το κλειδί. Χωρίς αυτό χάνονται οριστικά.",
            AutoSize = true, MaximumSize = new Size(580, 0)
        });
        var keyBox = new TextBox { Text = key, ReadOnly = true, Font = new Font("Consolas", 16f, FontStyle.Bold), Width = 580, TextAlign = HorizontalAlignment.Center, Margin = new Padding(0, 16, 0, 12) };
        layout.Controls.Add(keyBox);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        actions.Controls.Add(Ui.Button("Αντιγραφή", (_, _) => { Clipboard.SetText(key); Ui.Info(this, "Αντιγράφηκε. Επικολλήστε το κάπου ασφαλές και μετά καθαρίστε το πρόχειρο.", "Κλειδί"); }));
        actions.Controls.Add(Ui.Button("Αποθήκευση σε αρχείο…", (_, _) => SaveToFile(key)));
        actions.Controls.Add(Ui.Button("Εκτύπωση…", (_, _) => Print(key)));
        layout.Controls.Add(actions);
        stored.Margin = new Padding(0, 14, 0, 0); layout.Controls.Add(stored);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(16, 10, 16, 8) };
        var ok = Ui.Button("Συνέχεια", (_, _) => { DialogResult = DialogResult.OK; Close(); }, "primary"); ok.Enabled = false;
        stored.CheckedChanged += (_, _) => ok.Enabled = stored.Checked;
        buttons.Controls.Add(ok);
        Controls.Add(layout); Controls.Add(buttons);
        FormClosing += (_, e) => { if (!stored.Checked) e.Cancel = true; };
    }

    private void SaveToFile(string key)
    {
        using var dialog = new SaveFileDialog { Title = "Αποθήκευση κλειδιού ανάκτησης", FileName = AppInfo.Name + " - κλειδί ανάκτησης.txt", Filter = "Κείμενο (*.txt)|*.txt" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (Path.GetFullPath(dialog.FileName).StartsWith(Path.GetFullPath(Vault.DataFolder), StringComparison.OrdinalIgnoreCase) &&
            !Ui.Confirm(this, "Μην αποθηκεύετε το κλειδί στον ίδιο φάκελο με τα δεδομένα: όποιος πάρει τον φάκελο θα έχει και το κλειδί. Να αποθηκευτεί παρ' όλα αυτά;", "Κλειδί")) return;
        File.WriteAllText(dialog.FileName, Content(key));
    }

    private void Print(string key)
    {
        using var document = new PrintDocument { DocumentName = "Κλειδί ανάκτησης" };
        void Draw(Graphics g, Rectangle margins)
        {
            using var font = new Font("Segoe UI", 12); using var mono = new Font("Consolas", 20, FontStyle.Bold);
            g.DrawString(Content(key).Replace(key, ""), font, Brushes.Black, new RectangleF(margins.Left, margins.Top, margins.Width, 400));
            g.DrawString(key, mono, Brushes.Black, margins.Left, margins.Top + 220);
        }
        document.PrintPage += (_, e) => Draw(e.Graphics!, e.MarginBounds);
        PrintWindow.Show(this, document, "κλειδί ανάκτησης", "", 1, new Size(827, 1169), _ => { },
            (g, _) => Draw(g, new Rectangle(100, 100, 627, 969)),
            null, null, "Τυπώστε το και φυλάξτε το χαρτί σε ασφαλές μέρος. Αν διαλέξετε «Microsoft Print to PDF», το αρχείο PDF πρέπει να φυλαχτεί εξίσου προσεκτικά.");
    }

    private static string Content(string key) =>
        $"{AppInfo.Title} — κλειδί ανάκτησης\r\nΗμερομηνία: {DateTime.Now:dd/MM/yyyy}\r\n\r\n" +
        "Χρησιμοποιείται μόνο αν ξεχαστεί ο κωδικός της εφαρμογής (Σύνδεση → «Ξέχασα τον κωδικό»).\r\n" +
        "Φυλάξτε το σε ασφαλές μέρος, χωριστά από τον υπολογιστή.\r\n\r\n" + key + "\r\n";
}

/// <summary>Full-screen lock that covers every monitor until the password is typed.</summary>
internal sealed class LockScreen : Form
{
    private readonly TextBox password = new() { UseSystemPasswordChar = true, Width = 300 };
    private readonly Label message = Ui.Label("", "warning");
    private bool allowClose;
    public bool ExitRequested { get; private set; }

    public LockScreen(VaultSession session)
    {
        Ui.Prepare(this, "security");
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = SystemInformation.VirtualScreen;
        TopMost = true; ShowInTaskbar = false; Text = AppInfo.Name + " — κλειδωμένο";
        var card = new TableLayoutPanel { Size = new Size(440, 300), ColumnCount = 1, Padding = new Padding(28), Tag = "surface" };
        card.Controls.Add(new BrandMark { Size = new Size(56, 56), Anchor = AnchorStyles.None });
        card.Controls.Add(new Label { Text = "Η εφαρμογή κλειδώθηκε", AutoSize = true, Font = Ui.Bold(4), Tag = "heading", Anchor = AnchorStyles.None, Margin = new Padding(0, 8, 0, 4) });
        card.Controls.Add(new Label { Text = "Γράψτε τον κωδικό για να συνεχίσετε.", AutoSize = true, Tag = "muted", Anchor = AnchorStyles.None });
        password.Anchor = AnchorStyles.None; password.Margin = new Padding(0, 14, 0, 4); card.Controls.Add(password);
        message.Anchor = AnchorStyles.None; card.Controls.Add(message);
        var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.None, WrapContents = false };
        var unlock = Ui.Button("Ξεκλείδωμα", async (_, _) =>
        {
            Enabled = false; var text = password.Text;
            var ok = await Task.Run(() => session.VerifyPassword(text));
            Enabled = true;
            if (ok) { allowClose = true; DialogResult = DialogResult.OK; Close(); }
            else { await Task.Delay(800); message.Text = "Λάθος κωδικός."; password.SelectAll(); password.Focus(); }
        }, "primary");
        buttons.Controls.Add(unlock);
        buttons.Controls.Add(Ui.Button("Έξοδος από την εφαρμογή", (_, _) => { ExitRequested = true; allowClose = true; DialogResult = DialogResult.Abort; Close(); }));
        card.Controls.Add(buttons);
        Controls.Add(card); AcceptButton = unlock;
        void Center() { var screen = Screen.FromPoint(Cursor.Position).Bounds; card.Location = new Point(screen.Left - Bounds.Left + (screen.Width - card.Width) / 2, screen.Top - Bounds.Top + (screen.Height - card.Height) / 2); }
        Load += (_, _) => Center();
        Shown += (_, _) => { Activate(); password.Focus(); };
        FormClosing += (_, e) => { if (!allowClose) e.Cancel = true; };
    }
}

/// <summary>Detects keyboard/mouse inactivity system-wide.</summary>
internal static class Idle
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct LastInputInfo { public uint Size; public uint Time; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);

    public static TimeSpan Duration
    {
        get
        {
            var info = new LastInputInfo { Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<LastInputInfo>() };
            if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time));
        }
    }
}
