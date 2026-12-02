using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KtelStudentCards;

internal sealed class WrongPasswordException() : Exception("Λάθος κωδικός.");

/// <summary>
/// Portable encrypted storage in the "Data" folder next to the program.
///
/// File layout (all integers little-endian):
///   magic "KTELVLT1" | version | iterations | salt[16]
///   password slot:  nonce[12] wrappedKey[32] tag[16]
///   recovery slot:  salt[16] nonce[12] wrappedKey[32] tag[16]
///   payload:        nonce[12] tag[16] length ciphertext
///
/// A random 256-bit data key encrypts the payload (AES-256-GCM, gzip inside).
/// The data key is wrapped twice: with a key derived from the password (PBKDF2-SHA256, 600k)
/// and with a key derived from the recovery key. Changing the password only re-wraps the data key,
/// so backups stay readable.
/// </summary>
internal static class Vault
{
    private static readonly byte[] Magic = "KTELVLT1"u8.ToArray();
    private const int FormatVersion = 1;
    private const int PasswordIterations = 600_000;
    private const int RecoveryIterations = 100_000;
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string DataFolder { get; } = ResolveDataFolder();
    public static string VaultPath => Path.Combine(DataFolder, "school.vault");
    public static string BackupFolder => Path.Combine(DataFolder, "Backups");
    public static bool Exists => File.Exists(VaultPath);
    public static bool IsPortable { get; private set; }

    private static string ResolveDataFolder()
    {
        var portable = Path.Combine(AppContext.BaseDirectory, "Data");
        try
        {
            Directory.CreateDirectory(portable);
            var probe = Path.Combine(portable, ".write-test");
            File.WriteAllText(probe, "ok"); File.Delete(probe);
            IsPortable = true;
            return portable;
        }
        catch
        {
            // Read-only location (e.g. Program Files or a locked USB stick): fall back to the user profile.
            var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KtelStudentCards", "Data");
            Directory.CreateDirectory(local);
            return local;
        }
    }

    public static VaultSession Create(string password, SchoolData data, out string recoveryKey)
    {
        var dataKey = RandomNumberGenerator.GetBytes(32);
        recoveryKey = NewRecoveryKeyText();
        var header = new VaultHeader { Iterations = PasswordIterations, Salt = RandomNumberGenerator.GetBytes(16) };
        header.SetPasswordSlot(password, dataKey);
        header.SetRecoverySlot(recoveryKey, dataKey);
        var session = new VaultSession(header, dataKey, VaultPath);
        session.Save(data);
        return session;
    }

    public static VaultSession Unlock(string password, string? path = null)
    {
        var file = VaultFile.Read(path ?? VaultPath);
        var key = file.Header.UnwrapWithPassword(password) ?? throw new WrongPasswordException();
        return new VaultSession(file.Header, key, path ?? VaultPath);
    }

    public static VaultSession UnlockWithRecoveryKey(string recoveryKey, string? path = null)
    {
        var file = VaultFile.Read(path ?? VaultPath);
        var key = file.Header.UnwrapWithRecovery(recoveryKey) ?? throw new WrongPasswordException();
        return new VaultSession(file.Header, key, path ?? VaultPath);
    }

    /// <summary>Checks that a file is a vault (used before copying a vault from a USB stick).</summary>
    public static bool LooksLikeVault(string path)
    {
        try { using var fs = File.OpenRead(path); var head = new byte[Magic.Length]; return fs.Read(head) == head.Length && head.SequenceEqual(Magic); }
        catch { return false; }
    }

    internal static string NewRecoveryKeyText()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in bytes)
        {
            buffer = (buffer << 8) | b; bits += 8;
            while (bits >= 5) { sb.Append(Base32Alphabet[(buffer >> (bits - 5)) & 31]); bits -= 5; }
        }
        var text = sb.ToString(); // 32 characters
        return string.Join("-", Enumerable.Range(0, text.Length / 4).Select(i => text.Substring(i * 4, 4)));
    }

    internal static string NormalizeRecoveryKey(string text) =>
        new(text.ToUpperInvariant().Where(char.IsLetterOrDigit).Select(c => c switch { '0' => 'O', '1' => 'I', '8' => 'B', _ => c }).ToArray());

    internal static byte[] Derive(string secret, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(secret), salt, iterations, HashAlgorithmName.SHA256, 32);

    internal static (byte[] Nonce, byte[] Cipher, byte[] Tag) Seal(byte[] key, byte[] plain, byte[]? aad = null)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipher = new byte[plain.Length]; var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plain, cipher, tag, aad);
        return (nonce, cipher, tag);
    }

    internal static byte[]? Open(byte[] key, byte[] nonce, byte[] cipher, byte[] tag, byte[]? aad = null)
    {
        var plain = new byte[cipher.Length];
        try { using var aes = new AesGcm(key, 16); aes.Decrypt(nonce, cipher, tag, plain, aad); return plain; }
        catch (CryptographicException) { return null; }
    }

    internal static byte[] MagicBytes => Magic;
    internal static int Version => FormatVersion;
    internal static int RecoveryIterationCount => RecoveryIterations;
}

internal sealed class VaultHeader
{
    public int Iterations { get; set; }
    public byte[] Salt { get; set; } = [];
    public byte[] PwNonce { get; set; } = [];
    public byte[] PwKey { get; set; } = [];
    public byte[] PwTag { get; set; } = [];
    public byte[] RecSalt { get; set; } = [];
    public byte[] RecNonce { get; set; } = [];
    public byte[] RecKey { get; set; } = [];
    public byte[] RecTag { get; set; } = [];

    public void SetPasswordSlot(string password, byte[] dataKey)
    {
        Salt = RandomNumberGenerator.GetBytes(16);
        var kek = Vault.Derive(password, Salt, Iterations);
        (PwNonce, PwKey, PwTag) = Vault.Seal(kek, dataKey);
    }

    public void SetRecoverySlot(string recoveryKey, byte[] dataKey)
    {
        RecSalt = RandomNumberGenerator.GetBytes(16);
        var kek = Vault.Derive(Vault.NormalizeRecoveryKey(recoveryKey), RecSalt, Vault.RecoveryIterationCount);
        (RecNonce, RecKey, RecTag) = Vault.Seal(kek, dataKey);
    }

    public byte[]? UnwrapWithPassword(string password) => Vault.Open(Vault.Derive(password, Salt, Iterations), PwNonce, PwKey, PwTag);

    public byte[]? UnwrapWithRecovery(string recoveryKey) =>
        Vault.Open(Vault.Derive(Vault.NormalizeRecoveryKey(recoveryKey), RecSalt, Vault.RecoveryIterationCount), RecNonce, RecKey, RecTag);

    public VaultHeader Copy() => new()
    {
        Iterations = Iterations, Salt = Salt, PwNonce = PwNonce, PwKey = PwKey, PwTag = PwTag,
        RecSalt = RecSalt, RecNonce = RecNonce, RecKey = RecKey, RecTag = RecTag
    };
}

internal sealed class VaultFile
{
    public VaultHeader Header { get; init; } = new();
    public byte[] Nonce { get; init; } = [];
    public byte[] Tag { get; init; } = [];
    public byte[] Cipher { get; init; } = [];

    public static VaultFile Read(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        var magic = reader.ReadBytes(Vault.MagicBytes.Length);
        if (!magic.SequenceEqual(Vault.MagicBytes)) throw new InvalidDataException("Το αρχείο δεν είναι αρχείο δεδομένων της εφαρμογής Ερμής.");
        var version = reader.ReadInt32();
        if (version > Vault.Version) throw new InvalidDataException("Το αρχείο δημιουργήθηκε από νεότερη έκδοση της εφαρμογής. Αναβαθμίστε την εφαρμογή.");
        var header = new VaultHeader
        {
            Iterations = reader.ReadInt32(), Salt = reader.ReadBytes(16),
            PwNonce = reader.ReadBytes(12), PwKey = reader.ReadBytes(32), PwTag = reader.ReadBytes(16),
            RecSalt = reader.ReadBytes(16), RecNonce = reader.ReadBytes(12), RecKey = reader.ReadBytes(32), RecTag = reader.ReadBytes(16)
        };
        var nonce = reader.ReadBytes(12); var tag = reader.ReadBytes(16);
        var length = reader.ReadInt32();
        if (length < 0 || length > 512 * 1024 * 1024) throw new InvalidDataException("Το αρχείο δεδομένων είναι κατεστραμμένο.");
        var cipher = reader.ReadBytes(length);
        if (cipher.Length != length) throw new InvalidDataException("Το αρχείο δεδομένων είναι κατεστραμμένο (ελλιπές).");
        return new VaultFile { Header = header, Nonce = nonce, Tag = tag, Cipher = cipher };
    }

    public void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        using (var writer = new BinaryWriter(File.Create(temp)))
        {
            writer.Write(Vault.MagicBytes); writer.Write(Vault.Version);
            writer.Write(Header.Iterations); writer.Write(Header.Salt);
            writer.Write(Header.PwNonce); writer.Write(Header.PwKey); writer.Write(Header.PwTag);
            writer.Write(Header.RecSalt); writer.Write(Header.RecNonce); writer.Write(Header.RecKey); writer.Write(Header.RecTag);
            writer.Write(Nonce); writer.Write(Tag); writer.Write(Cipher.Length); writer.Write(Cipher);
        }
        File.Move(temp, path, true);
    }
}

/// <summary>An unlocked vault. Holds the data key in memory while the program is unlocked.</summary>
internal sealed class VaultSession
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
    private VaultHeader header;
    private readonly byte[] dataKey;
    private readonly string path;

    public VaultSession(VaultHeader header, byte[] dataKey, string path) { this.header = header; this.dataKey = dataKey; this.path = path; }

    public int BackupsToKeep { get; set; } = 30;

    public SchoolData Load() => Decrypt(VaultFile.Read(path));

    private SchoolData Decrypt(VaultFile file)
    {
        var compressed = Vault.Open(dataKey, file.Nonce, file.Cipher, file.Tag, Vault.MagicBytes)
            ?? throw new InvalidDataException("Το αρχείο δεδομένων είναι κατεστραμμένο ή ανήκει σε άλλη εγκατάσταση.");
        using var input = new GZipStream(new MemoryStream(compressed), CompressionMode.Decompress);
        return (JsonSerializer.Deserialize<SchoolData>(input) ?? new SchoolData()).Normalize();
    }

    public void Save(SchoolData data) => Encrypt(data).Write(path);

    private VaultFile Encrypt(SchoolData data)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, leaveOpen: true)) JsonSerializer.Serialize(gzip, data, Json);
        var (nonce, cipher, tag) = Vault.Seal(dataKey, buffer.ToArray(), Vault.MagicBytes);
        return new VaultFile { Header = header.Copy(), Nonce = nonce, Cipher = cipher, Tag = tag };
    }

    public bool VerifyPassword(string password) => header.UnwrapWithPassword(password) is { } key && key.SequenceEqual(dataKey);

    /// <summary>New password: re-wraps the data key in the vault and in every backup.</summary>
    public void ChangePassword(string newPassword)
    {
        var updated = header.Copy();
        updated.SetPasswordSlot(newPassword, dataKey);
        RewriteHeaders(updated);
    }

    /// <summary>Creates a new recovery key; the old one stops working.</summary>
    public string NewRecoveryKey()
    {
        var text = Vault.NewRecoveryKeyText();
        var updated = header.Copy();
        updated.SetRecoverySlot(text, dataKey);
        RewriteHeaders(updated);
        return text;
    }

    private void RewriteHeaders(VaultHeader updated)
    {
        foreach (var file in new[] { path }.Concat(ListBackups().Select(b => b.Path)))
        {
            try
            {
                var existing = VaultFile.Read(file);
                if (Vault.Open(dataKey, existing.Nonce, existing.Cipher, existing.Tag, Vault.MagicBytes) is null) continue; // not ours
                new VaultFile { Header = updated, Nonce = existing.Nonce, Tag = existing.Tag, Cipher = existing.Cipher }.Write(file);
            }
            catch when (file != path) { /* a damaged backup must not stop the change */ }
        }
        header = updated;
    }

    public bool Backup(string reason)
    {
        try
        {
            if (!File.Exists(path)) return false;
            Directory.CreateDirectory(Vault.BackupFolder);
            var safe = string.Concat(reason.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
            if (safe.Length > 80) safe = safe[..80];
            File.Copy(path, Path.Combine(Vault.BackupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}__{safe}.vault"), false);
            foreach (var old in ListBackups().Skip(Math.Max(5, BackupsToKeep))) { try { File.Delete(old.Path); } catch { } }
            return true;
        }
        catch { return false; }
    }

    public static List<BackupInfo> ListBackups()
    {
        if (!Directory.Exists(Vault.BackupFolder)) return [];
        return Directory.GetFiles(Vault.BackupFolder, "*.vault").Select(file =>
        {
            var info = new FileInfo(file);
            var parts = Path.GetFileNameWithoutExtension(file).Split("__", 2);
            var created = DateTime.TryParseExact(parts[0], "yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var stamp) ? stamp : info.CreationTime;
            return new BackupInfo(file, created, parts.Length == 2 ? parts[1] : "Αντίγραφο", info.Length);
        }).OrderByDescending(b => b.Created).ToList();
    }

    public SchoolData ReadBackup(BackupInfo backup) => Decrypt(VaultFile.Read(backup.Path));

    /// <summary>Copies the encrypted file somewhere else (USB stick, another PC). It opens with the same password.</summary>
    public void ExportCopy(string destination) => File.Copy(path, destination, true);
}

/// <summary>Reads data of version 1 (Windows DPAPI, %LOCALAPPDATA%) so it can be moved into the vault once.</summary>
internal static class LegacyStore
{
    public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KtelStudentCards", "school.data");
    public static bool Exists => File.Exists(FilePath);

    public static SchoolData Load()
    {
        var clear = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser);
        return (JsonSerializer.Deserialize<SchoolData>(clear) ?? new SchoolData()).Normalize();
    }
}

/// <summary>Non-sensitive preferences (readable before unlocking, e.g. for the theme of the login screen).</summary>
internal sealed class AppSettings
{
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;
    public bool LargeText { get; set; }
    public int AutoLockMinutes { get; set; } = 10;
    public int BackupsToKeep { get; set; } = 30;
    public bool ConfirmBeforeExit { get; set; } = true;
    /// <summary>Columns hidden in the students table (Τμήμα is not on the KTEL card, so it starts hidden).</summary>
    public List<string> HiddenColumns { get; set; } = ["Section"];
    /// <summary>Printer selected when the print window opens. Empty = the last one used.</summary>
    public string DefaultPrinter { get; set; } = CardPrinting.PdfPrinter;

    private static string FilePath => Path.Combine(Vault.DataFolder, "settings.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    public static AppSettings Current { get; private set; } = Load();

    private static AppSettings Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new() : new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options)); } catch { }
    }
}

internal static class AppLog
{
    public static void Error(string where, Exception ex)
    {
        try
        {
            var folder = Path.Combine(Vault.DataFolder, "Logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, $"errors-{DateTime.Now:yyyy-MM}.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{where}] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }
    }
}
