using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Drawing.Text;

namespace KtelStudentCards;

/// <summary>
/// All card drawing goes through <see cref="DrawCardFields"/>, which works in "card units":
/// origin = top-left corner of the card, 1 unit = 1/100 inch. The printer, the print preview
/// and the on-screen designer only differ in the transform they set before calling it, so the
/// text has the same position and the same size relative to the card everywhere.
/// </summary>
internal static class CardPrinting
{
    public const float UnitsPerMm = 100f / 25.4f;
    public const string PdfPrinter = "Microsoft Print to PDF";
    public static float MmToUnits(double mm) => (float)(mm * UnitsPerMm);

    public static readonly StringFormat FieldFormat = new(StringFormat.GenericTypographic)
    {
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces
    };

    /// <summary>Font size in card units (1/100 inch) so it scales with the card on screen and is exact on paper.</summary>
    public static Font CreateFieldFont(CardFieldPlacement field) =>
        new("Arial", (float)(field.FontSizePt * 100.0 / 72.0), field.Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.World);

    /// <summary>Distance from the top of the text box to the baseline, in the font's units.</summary>
    public static float Ascent(Font font) =>
        font.Size * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);

    /// <summary>Ascent in mm for a field (used for margin checks).</summary>
    public static double AscentMm(CardFieldPlacement field) => field.FontSizePt * 25.4 / 72.0 * 0.905;

    /// <summary>
    /// X is where the text starts, Y is the baseline (the line the letters sit on, like the dotted lines of the card).
    /// </summary>
    public static RectangleF FieldLayout(CardPrintProfile profile, CardFieldPlacement field, Font font, bool applyOffsets)
    {
        var x = MmToUnits(field.Xmm + (applyOffsets ? profile.OffsetXmm : 0));
        var y = MmToUnits(field.Ymm + (applyOffsets ? profile.OffsetYmm : 0)) - Ascent(font);
        var width = Math.Max(1f, MmToUnits(profile.WidthMm) - x);
        return new RectangleF(x, y, width, font.Size * 1.6f);
    }

    /// <summary>Draws every field. The caller must have set the transform so that 1 world unit = 1/100 inch on the card.</summary>
    public static void DrawCardFields(Graphics g, CardPrintProfile profile, Func<CardFieldPlacement, string> textFor, bool applyOffsets, Brush brush)
    {
        foreach (var field in profile.Fields)
        {
            var text = textFor(field);
            if (string.IsNullOrWhiteSpace(text)) continue;
            using var font = CreateFieldFont(field);
            g.DrawString(text.Trim(), font, brush, FieldLayout(profile, field, font, applyOffsets), FieldFormat);
        }
    }

    public static string GetValue(string key, SchoolData school, CardPrintProfile profile, Student? student)
    {
        if (key == "school:CarrierName") return profile.CarrierName;
        if (key == "school:SchoolName") return school.SchoolName;
        if (key == "school:Director") return school.Director;
        if (key == "school:YearStart") return YearPart(school.SchoolYear, 0);
        if (key == "school:YearEnd") return YearPart(school.SchoolYear, 1);
        if (student is null) return "";
        return key switch
        {
            "student:FirstName" => student.FirstName,
            "student:LastName" => student.LastName,
            "student:FatherName" => student.FatherName,
            "student:Grade" => student.Grade,
            "student:Section" => student.Section,
            "student:Destination" => student.Destination,
            _ when key.StartsWith("extra:", StringComparison.Ordinal) => student.Extra.GetValueOrDefault(key[6..], ""),
            _ => ""
        };
    }

    public static string FieldLabel(string key)
    {
        if (key.StartsWith("extra:", StringComparison.Ordinal)) return key[6..];
        return key switch
        {
            "school:CarrierName" => "Συγκοινωνιακός φορέας", "school:SchoolName" => "Σχολείο", "school:Director" => "Διευθυντής/ντρια",
            "school:YearStart" => "Έτος (από)", "school:YearEnd" => "Έτος (έως)",
            "student:LastName" => "Επώνυμο", "student:FirstName" => "Όνομα", "student:FatherName" => "Πατρώνυμο",
            "student:Grade" => "Τάξη", "student:Section" => "Τμήμα", "student:Destination" => "Περιγραφή διαδρομής",
            _ => key
        };
    }

    private static string YearPart(string schoolYear, int part)
    {
        var years = schoolYear.Split(['-', '–', '/', ' '], StringSplitOptions.RemoveEmptyEntries);
        if (years.Length <= part) return "";
        var year = years[part];
        return year.Length > 2 ? year[^2..] : year;
    }

    /// <summary>
    /// Opens the preview for the given students. Nothing is printed unless the user presses Print inside the preview.
    /// The printer is chosen first; its own correction (X/Y, rotation, paper tray) is then applied.
    /// Returns the chosen printer, or null if cancelled.
    /// </summary>
    public static string? PrintCards(IWin32Window owner, SchoolData school, CardTemplate template, Func<string, PrinterCalibration> calibrationFor,
        IReadOnlyList<Student> students, string? documentName = null, string? printer = null)
    {
        if (students.Count == 0) { MessageBox.Show(owner, "Δεν υπάρχουν μαθητές για εκτύπωση.", "Εκτύπωση καρτών", MessageBoxButtons.OK, MessageBoxIcon.Information); return null; }
        using var document = NewDocument(school.LastPrinter);
        var current = 0;
        CardPrintProfile profile = CardPrintProfile.Compose(template, new PrinterCalibration(), school.CarrierName);
        document.DocumentName = documentName ?? $"Ερμής - Κάρτες ΚΤΕΛ {school.SchoolYear}";
        document.BeginPrint += (_, _) => current = 0;
        document.PrintPage += (_, e) =>
        {
            var g = e.Graphics;
            if (g is null || current >= students.Count) { e.HasMorePages = false; return; }
            BeginCardPage(g, e.PageSettings, profile, isPreview: false);
            var student = students[current];
            DrawCardFields(g, profile, f => GetValue(f.Key, school, profile, student), applyOffsets: true, Brushes.Black);
            e.HasMorePages = ++current < students.Count;
        };
        void Configure(string printer)
        {
            profile = CardPrintProfile.Compose(template, calibrationFor(printer), school.CarrierName);
            SetCardPage(document, profile);
            SetPaperSource(document, profile.PaperSourceName);
        }
        // The preview shows the selected printer's own correction; it is updated each time a printer is chosen.
        var previewProfile = profile;
        string Describe(string printer)
        {
            previewProfile = CardPrintProfile.Compose(template, calibrationFor(printer), school.CarrierName);
            return DescribeCalibration(calibrationFor(printer));
        }
        string DeviceCheck(string printer) => MarginWarning(new PrinterSettings { PrinterName = printer }.DefaultPageSettings,
            CardPrintProfile.Compose(template, calibrationFor(printer), school.CarrierName));
        var cardSize = new Size((int)Math.Round(profile.WidthMm * 100 / 25.4), (int)Math.Round(profile.HeightMm * 100 / 25.4));
        // The preview uses the same drawing as the printer (without the hard-margin shift), plus the faded card image.
        void Render(Graphics g, int index)
        {
            var p = previewProfile;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            ApplyRotation(g, p);
            DrawTemplate(g, p);
            var student = students[index];
            DrawCardFields(g, p, f => GetValue(f.Key, school, p, student), applyOffsets: true, Brushes.Black);
        }
        // The PDF is the card itself: no printer correction (that belongs to a specific printer), so it can be checked against
        // the scanned card or printed anywhere.
        var pdfProfile = CardPrintProfile.Compose(template, new PrinterCalibration(), school.CarrierName);
        void RenderPdf(Graphics g, int index, bool withCard)
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            if (withCard) DrawTemplate(g, pdfProfile);
            var student = students[index];
            DrawCardFields(g, pdfProfile, f => GetValue(f.Key, school, pdfProfile, student), applyOffsets: false, Brushes.Black);
        }
        Size PageSizeFor(string printer)
        {
            var p = CardPrintProfile.Compose(template, calibrationFor(printer), school.CarrierName);
            return new Size((int)Math.Round(p.PageWidthMm * 100 / 25.4), (int)Math.Round(p.PageHeightMm * 100 / 25.4));
        }
        return PrintWindow.Show(owner, document, students.Count == 1 ? "1 κάρτα" : $"{students.Count} κάρτες", school.LastPrinter, students.Count, cardSize, Configure, Render, Describe, DeviceCheck,
            "Η αχνή εικόνα της κάρτας φαίνεται μόνο εδώ, για έλεγχο. Τυπώνονται μόνο τα στοιχεία, πάνω στην κενή κάρτα. Βάλτε τις κάρτες στον εκτυπωτή όπως στη «Δοκιμαστική κάρτα».", printer, pdfRender: RenderPdf, pageSizeFor: PageSizeFor, pdfName: students.Count == 1 ? document.DocumentName : $"Κάρτες ΚΤΕΛ {school.SchoolYear}");
    }

    /// <summary>Short text with the printer's own correction, shown in the print window.</summary>
    public static string DescribeCalibration(PrinterCalibration c)
    {
        var parts = new List<string>();
        if (c.OffsetXmm != 0 || c.OffsetYmm != 0) parts.Add($"διόρθωση X {c.OffsetXmm:+0.0;-0.0;0} mm, Y {c.OffsetYmm:+0.0;-0.0;0} mm");
        if (c.Rotation != 0) parts.Add(PrinterCalibration.RotationText(c.Rotation));
        if (!string.IsNullOrWhiteSpace(c.PaperSourceName)) parts.Add("θήκη: " + c.PaperSourceName);
        return parts.Count == 0 ? "Χωρίς διόρθωση για αυτόν τον εκτυπωτή." : "Ρυθμίσεις εκτυπωτή: " + string.Join(", ", parts) + ".";
    }

    public static Student SampleStudent(SchoolData school) => school.Students.FirstOrDefault() ?? new Student
    {
        LastName = "ΠΑΠΑΔΟΠΟΥΛΟΣ", FirstName = "ΓΕΩΡΓΙΟΣ", FatherName = "ΙΩΑΝΝΗΣ", Grade = "Α", Destination = "ΔΟΚΙΜΗ",
        Extra = new(StringComparer.OrdinalIgnoreCase) { ["Αριθμός δελτίου"] = "000", ["Αριθμός μητρώου"] = "0000", ["Μονή διαδρομή"] = "ΟΧΙ", ["Διαδρομή με επιστροφή"] = "ΝΑΙ" }
    };

    /// <summary>One card with a sample student, printed on the card itself. Tests the printer feed and the X/Y correction.</summary>
    public static string? PrintTestCard(IWin32Window owner, SchoolData school, CardTemplate template, Func<string, PrinterCalibration> calibrationFor, string? printer = null) =>
        PrintCards(owner, school, template, calibrationFor, [SampleStudent(school)], "Δοκιμαστική κάρτα ΚΤΕΛ", printer);

    /// <summary>A4 page with the card outline, a mm ruler and the fields filled with sample values (no printer X/Y correction).</summary>
    public static string? PrintCalibration(IWin32Window owner, SchoolData school, CardTemplate template, Func<string, PrinterCalibration> calibrationFor, string? printer = null)
    {
        using var document = NewDocument(school.LastPrinter);
        document.DocumentName = "Δοκιμή ευθυγράμμισης κάρτας ΚΤΕΛ";
        var sample = school.Students.FirstOrDefault();
        CardPrintProfile profile = CardPrintProfile.Compose(template, new PrinterCalibration(), school.CarrierName);
        document.PrintPage += (_, e) =>
        {
            var g = e.Graphics; if (g is null) { e.HasMorePages = false; return; }
            g.PageUnit = GraphicsUnit.Display;
            g.TranslateTransform(-e.PageSettings.HardMarginX, -e.PageSettings.HardMarginY);
            DrawPage(g, isPreview: false);
            e.HasMorePages = false;
        };
        void DrawPage(Graphics g, bool isPreview)
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using var headingFont = new Font("Arial", 11, FontStyle.Bold);
            using var noteFont = new Font("Arial", 8.5f);
            using var rulerFont = new Font("Arial", 6f);
            using var outline = new Pen(Color.DimGray, 0.8f) { DashStyle = DashStyle.Dash };
            using var tick = new Pen(Color.Black, 0.5f);
            var cardX = (210d - profile.WidthMm) / 2.0; const double cardY = 45d;
            var x = MmToUnits(cardX); var y = MmToUnits(cardY); var w = MmToUnits(profile.WidthMm); var h = MmToUnits(profile.HeightMm);
            var left = MmToUnits(15);
            g.DrawString($"ΔΟΚΙΜΗ ΕΥΘΥΓΡΑΜΜΙΣΗΣ — {template.Name} (απλό χαρτί A4)", headingFont, Brushes.Black, left, MmToUnits(12));
            g.DrawString("1. Εκτυπώστε τη σελίδα σε απλό χαρτί.   2. Βάλτε μια κενή κάρτα ακριβώς πάνω στο διακεκομμένο πλαίσιο.\n" +
                         "3. Κοιτάξτε κόντρα στο φως: κάθε κείμενο πρέπει να κάθεται πάνω στη γραμμή του.\n" +
                         "4. Αν κάποιο πεδίο είναι μετατοπισμένο, μετρήστε με τον χάρακα πόσα mm και μετακινήστε το στη «Διάταξη κάρτας».\n" +
                         $"Κάρτα {profile.WidthMm:0.#} × {profile.HeightMm:0.#} mm. Η «Διόρθωση X/Y» του εκτυπωτή δεν εφαρμόζεται εδώ· ελέγχεται με τη «Δοκιμαστική κάρτα».",
                noteFont, Brushes.Black, left, MmToUnits(19));
            g.DrawRectangle(outline, x, y, w, h);
            for (var mm = 0; mm <= (int)profile.WidthMm; mm++)
            {
                var len = mm % 10 == 0 ? 4f : mm % 5 == 0 ? 2.5f : 1.5f;
                var tx = x + MmToUnits(mm);
                g.DrawLine(tick, tx, y - MmToUnits(len), tx, y);
                if (mm % 10 == 0 && mm > 0) g.DrawString(mm.ToString(), rulerFont, Brushes.Black, tx - 4, y - MmToUnits(8));
            }
            for (var mm = 0; mm <= (int)profile.HeightMm; mm++)
            {
                var len = mm % 10 == 0 ? 4f : mm % 5 == 0 ? 2.5f : 1.5f;
                var ty = y + MmToUnits(mm);
                g.DrawLine(tick, x - MmToUnits(len), ty, x, ty);
                if (mm % 10 == 0 && mm > 0) g.DrawString(mm.ToString(), rulerFont, Brushes.Black, x - MmToUnits(10), ty - 4);
            }
            var state = g.Save();
            g.TranslateTransform(x, y);
            if (profile.Rotate180) { g.TranslateTransform(w, h); g.RotateTransform(180); }
            if (isPreview) DrawTemplate(g, profile);
            DrawCardFields(g, profile, f =>
            {
                var value = GetValue(f.Key, school, profile, sample);
                return string.IsNullOrWhiteSpace(value) ? FieldLabel(f.Key).ToUpperInvariant() : value;
            }, applyOffsets: false, Brushes.Black);
            g.Restore(state);
        }
        void Configure(string printer)
        {
            profile = CardPrintProfile.Compose(template, calibrationFor(printer), school.CarrierName);
            document.DefaultPageSettings.PaperSize = GetA4(document.PrinterSettings);
            document.DefaultPageSettings.Landscape = false;
            document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        }
        var used = PrintWindow.Show(owner, document, "σελίδα δοκιμής A4", school.LastPrinter, 1, new Size(827, 1169), Configure, (g, _) => DrawPage(g, isPreview: true), null, null,
            "Τυπώστε σε απλό χαρτί A4. Η αχνή εικόνα της κάρτας φαίνεται μόνο εδώ.", printer);
        return used;
    }

    private static void BeginCardPage(Graphics g, PageSettings page, CardPrintProfile profile, bool isPreview)
    {
        g.PageUnit = GraphicsUnit.Display;
        // On a real printer (OriginAtMargins = false) (0,0) is the corner of the printable area,
        // so we move back by the hard margin to reach the corner of the card. The preview already
        // starts at the corner of the page, so the shift must NOT be applied there.
        if (!isPreview) g.TranslateTransform(-page.HardMarginX, -page.HardMarginY);
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        ApplyRotation(g, profile);
    }

    /// <summary>Turns the card on the page. For 90°/270° the page is portrait: page width = card height.</summary>
    private static void ApplyRotation(Graphics g, CardPrintProfile profile)
    {
        switch (profile.Rotation)
        {
            case 90:
                g.TranslateTransform(MmToUnits(profile.HeightMm), 0);
                g.RotateTransform(90);
                break;
            case 180:
                g.TranslateTransform(MmToUnits(profile.WidthMm), MmToUnits(profile.HeightMm));
                g.RotateTransform(180);
                break;
            case 270:
                g.TranslateTransform(0, MmToUnits(profile.WidthMm));
                g.RotateTransform(270);
                break;
        }
    }

    /// <summary>Faded scan of the blank card, so the user can check that every value sits on its line.</summary>
    public static void DrawTemplate(Graphics g, CardPrintProfile profile, float opacity = 0.55f)
    {
        var image = profile.TemplateImage;
        var bounds = new RectangleF(0, 0, MmToUnits(profile.WidthMm), MmToUnits(profile.HeightMm));
        if (image is not null)
        {
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
            var state = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(image, [bounds.Location, new PointF(bounds.Right, bounds.Top), new PointF(bounds.Left, bounds.Bottom)],
                new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel, attributes);
            g.Restore(state);
        }
        using var border = new Pen(Color.FromArgb(150, 72, 99, 116), 0.6f);
        g.DrawRectangle(border, bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    /// <summary>Warns (as text in the print window) when fields fall where the printer cannot print, near the edge.</summary>
    private static string MarginWarning(PageSettings page, CardPrintProfile profile)
    {
        try
        {
            var marginX = page.HardMarginX * 25.4 / 100.0;
            var marginY = page.HardMarginY * 25.4 / 100.0;
            if (profile.Rotation != 0 || (marginX <= 0 && marginY <= 0)) return "";
            var hidden = profile.Fields.Where(f => f.Xmm + profile.OffsetXmm < marginX || f.Ymm - AscentMm(f) + profile.OffsetYmm < marginY)
                .Select(f => FieldLabel(f.Key)).ToList();
            return hidden.Count == 0 ? "" : $"\n⚠ Ο εκτυπωτής δεν τυπώνει πολύ κοντά στην άκρη (~{marginX:0.#} mm αριστερά, {marginY:0.#} mm πάνω): ίσως κοπούν τα {string.Join(", ", hidden)}.";
        }
        catch (InvalidPrinterException) { return ""; }
    }

    private static PrintDocument NewDocument(string preferredPrinter)
    {
        var settings = new PrinterSettings();
        if (!string.IsNullOrWhiteSpace(preferredPrinter) && PrinterSettings.InstalledPrinters.Cast<string>().Contains(preferredPrinter, StringComparer.OrdinalIgnoreCase))
            settings.PrinterName = preferredPrinter;
        var document = new PrintDocument { PrinterSettings = settings, OriginAtMargins = false };
        document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        return document;
    }

    public static void SetPaperSource(PrintDocument document, string paperSourceName)
    {
        if (string.IsNullOrWhiteSpace(paperSourceName)) return;
        try
        {
            var source = document.PrinterSettings.PaperSources.Cast<PaperSource>()
                .FirstOrDefault(p => string.Equals(p.SourceName, paperSourceName, StringComparison.OrdinalIgnoreCase));
            if (source is not null) document.DefaultPageSettings.PaperSource = source;
        }
        catch (InvalidPrinterException) { }
    }

    private static void SetCardPage(PrintDocument document, CardPrintProfile profile)
    {
        var width = Math.Max(1, (int)Math.Round(profile.PageWidthMm * 100 / 25.4));
        var height = Math.Max(1, (int)Math.Round(profile.PageHeightMm * 100 / 25.4));
        document.DefaultPageSettings.PaperSize = new PaperSize($"Κάρτα {profile.PageWidthMm:0.#}×{profile.PageHeightMm:0.#} mm", width, height);
        document.DefaultPageSettings.Landscape = false;
        document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
    }

    private static PaperSize GetA4(PrinterSettings settings) => settings.PaperSizes.Cast<PaperSize>().FirstOrDefault(p => p.Kind == PaperKind.A4)
        ?? new PaperSize("A4", 827, 1169);

}
