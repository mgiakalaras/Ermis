using System.Text.Json.Serialization;

namespace KtelStudentCards;

internal sealed class Student
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string FatherName { get; set; } = "";
    public string Grade { get; set; } = "";
    public string Section { get; set; } = "";
    public string Destination { get; set; } = "";
    public Dictionary<string, string> Extra { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The Excel import this student came from (null = added by hand). Used by «re-import with corrections».</summary>
    public Guid? SourceId { get; set; }
}

/// <summary>An Excel file as it was read, kept (encrypted) so it can be imported again with a corrected column matching.</summary>
internal sealed class ImportRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FileName { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Now;
    public string? SchoolYear { get; set; }
    public List<List<string>> Rows { get; set; } = [];
}

/// <summary>Everything stored (encrypted) in the vault.</summary>
internal sealed class SchoolData
{
    public int Version { get; set; } = 2;
    public string SchoolName { get; set; } = "";
    public string Director { get; set; } = "";
    public string CarrierName { get; set; } = "";
    public string SchoolYear { get; set; } = DateTime.Now.Month >= 9
        ? $"{DateTime.Now.Year}-{DateTime.Now.Year + 1}" : $"{DateTime.Now.Year - 1}-{DateTime.Now.Year}";
    public List<string> ExtraFields { get; set; } = [];
    public List<Student> Students { get; set; } = [];

    /// <summary>Excel column title → field it goes to (Settings → Excel). Remembered after every import.</summary>
    public Dictionary<string, string> ColumnMap { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The Excel files imported this school year.</summary>
    public List<ImportRecord> Imports { get; set; } = [];

    /// <summary>Card designs (e.g. when KTEL changes the card). One is active.</summary>
    public List<CardTemplate> Templates { get; set; } = [];
    public Guid ActiveTemplateId { get; set; }

    /// <summary>Per-printer correction. The card layout itself is shared by all printers.</summary>
    public List<PrinterCalibration> Printers { get; set; } = [];
    public string LastPrinter { get; set; } = "";

    /// <summary>Version 1 stored a single profile. Read only for migration; never written again.</summary>
    [JsonPropertyName("CardProfile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LegacyCardProfile? LegacyProfile { get; set; }

    /// <summary>Fields merged by <see cref="FieldTools.AutoRepair"/> on load (not saved).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public List<string> RepairedFields { get; set; } = [];

    [JsonIgnore]
    public CardTemplate ActiveTemplate
    {
        get
        {
            if (Templates.Count == 0) Templates.Add(CardTemplate.CreateDefault());
            return Templates.FirstOrDefault(t => t.Id == ActiveTemplateId) ?? Templates[0];
        }
    }

    public PrinterCalibration CalibrationFor(string printerName) =>
        Printers.FirstOrDefault(p => string.Equals(p.PrinterName, printerName, StringComparison.OrdinalIgnoreCase))
        ?? new PrinterCalibration { PrinterName = printerName };

    public void SetCalibration(PrinterCalibration calibration)
    {
        Printers.RemoveAll(p => string.Equals(p.PrinterName, calibration.PrinterName, StringComparison.OrdinalIgnoreCase));
        Printers.Add(calibration.Clone());
    }

    /// <summary>Fixes nulls and upgrades version 1 data. Safe to call more than once.</summary>
    public SchoolData Normalize()
    {
        Students ??= [];
        ExtraFields ??= [];
        Templates ??= [];
        Printers ??= [];
        Imports ??= [];
        ColumnMap = new Dictionary<string, string>(ColumnMap ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        foreach (var s in Students) s.Extra = new Dictionary<string, string>(s.Extra ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        if (LegacyProfile is { } legacy)
        {
            if (Templates.Count == 0)
            {
                var template = CardTemplate.CreateDefault();
                template.WidthMm = legacy.WidthMm; template.HeightMm = legacy.HeightMm;
                if (legacy.Fields is { Count: > 0 }) template.Fields = legacy.Fields.Select(f => f.Clone()).ToList();
                Templates.Add(template);
            }
            if (CarrierName.Length == 0) CarrierName = legacy.CarrierName ?? "";
            var printer = legacy.PrinterName ?? "";
            if (Printers.Count == 0 && (legacy.OffsetXmm != 0 || legacy.OffsetYmm != 0 || legacy.Rotate180 || !string.IsNullOrEmpty(legacy.PaperSourceName)))
                Printers.Add(new PrinterCalibration { PrinterName = printer, OffsetXmm = legacy.OffsetXmm, OffsetYmm = legacy.OffsetYmm, Rotate180 = legacy.Rotate180, PaperSourceName = legacy.PaperSourceName ?? "" });
            if (LastPrinter.Length == 0) LastPrinter = printer;
            LegacyProfile = null;
        }
        if (Templates.Count == 0) Templates.Add(CardTemplate.CreateDefault());
        foreach (var t in Templates) { t.Fields ??= []; if (t.Name.Length == 0) t.Name = "Κάρτα"; }
        if (Templates.All(t => t.Id != ActiveTemplateId)) ActiveTemplateId = Templates[0].Id;
        RepairedFields = FieldTools.AutoRepair(this);
        // The card's standard fields always exist (first, in a fixed order); the school's own fields follow.
        ExtraFields = [.. StudentFields.Standard, .. ExtraFields.Where(f => !StudentFields.IsStandard(f)).Distinct(StringComparer.OrdinalIgnoreCase)];
        StudentFields.SeedColumnMap(this);
        Version = 2;
        return this;
    }
}

/// <summary>A card design: scanned image, real size and where each value goes.</summary>
internal sealed class CardTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Κάρτα ΚΤΕΛ";
    public double WidthMm { get; set; } = 152;
    public double HeightMm { get; set; } = 95;
    /// <summary>PNG of the blank card. Null = the built-in KTEL card shipped with the app.</summary>
    public string? ImagePng { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    public List<CardFieldPlacement> Fields { get; set; } = DefaultFields();

    [JsonIgnore] private Image? image;
    [JsonIgnore] private string? imageSource;

    /// <summary>Decoded image (cached). Only for the screen, never printed.</summary>
    [JsonIgnore]
    public Image? Image
    {
        get
        {
            var key = ImagePng ?? "<builtin>";
            if (image is not null && imageSource == key) return image;
            image?.Dispose(); image = null; imageSource = key;
            try
            {
                if (ImagePng is null) image = BuiltInImage();
                else { using var ms = new MemoryStream(Convert.FromBase64String(ImagePng)); using var tmp = System.Drawing.Image.FromStream(ms); image = new Bitmap(tmp); }
            }
            catch { image = null; }
            return image;
        }
    }

    public void SetImage(Bitmap bitmap)
    {
        using var ms = new MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        ImagePng = Convert.ToBase64String(ms.ToArray());
    }

    public static Image? BuiltInImage()
    {
        try
        {
            using var stream = typeof(CardTemplate).Assembly.GetManifestResourceStream("card-template.png");
            if (stream is null) return null;
            using var tmp = System.Drawing.Image.FromStream(stream);
            return new Bitmap(tmp);
        }
        catch { return null; }
    }

    public CardTemplate Clone(string? newName = null) => new()
    {
        Id = newName is null ? Id : Guid.NewGuid(), Name = newName ?? Name, WidthMm = WidthMm, HeightMm = HeightMm, ImagePng = ImagePng,
        Created = newName is null ? Created : DateTime.Now, Fields = Fields.Select(f => f.Clone()).ToList()
    };

    public static CardTemplate CreateDefault() => new() { Name = "Κάρτα ΚΤΕΛ (αρχική)" };

    // Measured on the scanned blank KTEL card: X = start of the dotted line, Y = the dotted line (text baseline).
    public static List<CardFieldPlacement> DefaultFields() =>
    [
        new("school:CarrierName", 107, 10.8, 10),
        new("extra:Αριθμός δελτίου", 113, 17.1, 10),
        new("school:YearStart", 30.8, 21.8, 10),
        new("school:YearEnd", 44.3, 21.8, 10),
        new("student:LastName", 91, 23.5, 10),
        new("student:FirstName", 83, 29.9, 10),
        new("student:FatherName", 97, 36.3, 10),
        new("school:SchoolName", 83, 42.9, 10),
        new("student:Grade", 83, 49.3, 10),
        new("extra:Αριθμός μητρώου", 119, 49.3, 10),
        new("student:Destination", 109, 55.7, 10),
        new("extra:Μονή διαδρομή", 99, 62.1, 10),
        new("extra:Διαδρομή με επιστροφή", 122, 68.5, 10),
    ];
}

internal sealed class PrinterCalibration
{
    public string PrinterName { get; set; } = "";
    public double OffsetXmm { get; set; }
    public double OffsetYmm { get; set; }
    /// <summary>Rotation of everything printed, in degrees clockwise: 0, 90, 180 or 270 (for printers that take the card the other way).</summary>
    public int Rotation { get; set; }
    /// <summary>Older versions stored only «upside down». Kept so their files still load.</summary>
    public bool Rotate180 { get => Rotation == 180; set { if (value && Rotation == 0) Rotation = 180; } }
    public string PaperSourceName { get; set; } = "";
    public bool IsDefault => OffsetXmm == 0 && OffsetYmm == 0 && Rotation == 0 && PaperSourceName.Length == 0;
    public PrinterCalibration Clone() => new() { PrinterName = PrinterName, OffsetXmm = OffsetXmm, OffsetYmm = OffsetYmm, Rotation = Rotation, PaperSourceName = PaperSourceName };

    public static string RotationText(int degrees) => degrees switch
    {
        90 => "στροφή 90° δεξιά", 180 => "ανάποδα (180°)", 270 => "στροφή 90° αριστερά", _ => "χωρίς περιστροφή"
    };
}

internal sealed class CardFieldPlacement(string key, double xMm, double yMm, double fontSizePt)
{
    public string Key { get; set; } = key;
    public double Xmm { get; set; } = xMm;
    public double Ymm { get; set; } = yMm;
    public double FontSizePt { get; set; } = fontSizePt;
    public bool Bold { get; set; }
    public CardFieldPlacement Clone() => new(Key, Xmm, Ymm, FontSizePt) { Bold = Bold };
}

/// <summary>Version 1 single profile (read only, for migration).</summary>
internal sealed class LegacyCardProfile
{
    public double WidthMm { get; set; } = 152;
    public double HeightMm { get; set; } = 95;
    public double OffsetXmm { get; set; }
    public double OffsetYmm { get; set; }
    public bool Rotate180 { get; set; }
    public string? PrinterName { get; set; }
    public string? PaperSourceName { get; set; }
    public string? CarrierName { get; set; }
    public List<CardFieldPlacement>? Fields { get; set; }
}

/// <summary>
/// What the drawing code needs for one print job: template + the chosen printer's correction.
/// Built on the fly; not stored.
/// </summary>
internal sealed class CardPrintProfile
{
    public double WidthMm { get; init; } = 152;
    public double HeightMm { get; init; } = 95;
    public double OffsetXmm { get; init; }
    public double OffsetYmm { get; init; }
    public int Rotation { get; init; }
    public bool Rotate180 => Rotation == 180;
    /// <summary>The card goes into the printer turned by 90°: the page is portrait (height × width).</summary>
    public bool Sideways => Rotation is 90 or 270;
    public double PageWidthMm => Sideways ? HeightMm : WidthMm;
    public double PageHeightMm => Sideways ? WidthMm : HeightMm;
    public string PaperSourceName { get; init; } = "";
    public string CarrierName { get; init; } = "";
    public List<CardFieldPlacement> Fields { get; init; } = [];
    public Image? TemplateImage { get; init; }

    public static CardPrintProfile Compose(CardTemplate template, PrinterCalibration calibration, string carrierName) => new()
    {
        WidthMm = template.WidthMm, HeightMm = template.HeightMm, Fields = template.Fields, TemplateImage = template.Image,
        OffsetXmm = calibration.OffsetXmm, OffsetYmm = calibration.OffsetYmm, Rotation = calibration.Rotation is 90 or 180 or 270 ? calibration.Rotation : 0,
        PaperSourceName = calibration.PaperSourceName, CarrierName = carrierName
    };
}

internal sealed record BackupInfo(string Path, DateTime Created, string Reason, long Bytes)
{
    public override string ToString() => $"{Created:dd/MM/yyyy HH:mm:ss}  ·  {Reason}";
}
