using System.Security.Cryptography;
using System.Text;

namespace KtelStudentCards;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--generate-icon") { AppBrand.SaveIcon(args[1]); return; }

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); // Windows-1253 CSV files from Greek Excel
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            AppLog.Error("ui", e.Exception);
            MessageBox.Show("Παρουσιάστηκε απρόσμενο σφάλμα. Τα δεδομένα που είχαν ήδη αποθηκευτεί είναι ασφαλή.\n\nΛεπτομέρειες: " + e.Exception.Message,
                AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
        };

        // One running copy per data folder: two copies writing the same file could lose changes.
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Vault.DataFolder.ToLowerInvariant())))[..16];
        using var mutex = new Mutex(true, $"Local\\KtelStudentCards-{id}", out var first);
        if (!first)
        {
            MessageBox.Show("Η εφαρμογή " + AppInfo.Name + " είναι ήδη ανοιχτή (δείτε τη γραμμή εργασιών).", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Theme.Set(AppSettings.Current.Theme);
        try
        {
            VaultSession? session; SchoolData? data;
            if (!Vault.Exists)
            {
                using var setup = new FirstRunForm();
                if (setup.ShowDialog() != DialogResult.OK) return;
                session = setup.Session; data = setup.Data;
            }
            else
            {
                using var login = new LoginForm();
                if (login.ShowDialog() != DialogResult.OK) return;
                session = login.Session; data = login.Data;
            }
            if (session is null || data is null) return;
            Application.Run(new MainForm(session, data));
        }
        catch (Exception ex)
        {
            AppLog.Error("startup", ex);
            MessageBox.Show(ex.Message, "Δεν ήταν δυνατό το άνοιγμα της εφαρμογής", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        GC.KeepAlive(mutex);
    }
}
