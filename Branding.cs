using System.Reflection;

namespace KtelStudentCards;

/// <summary>Name, version and contact details shown across the app.</summary>
internal static class AppInfo
{
    public const string Name = "Ερμής";
    public const string EnglishName = "Ermis";
    public const string Tagline = "Μαθητικά Δελτία";
    public const string Title = Name + " — " + Tagline;
    public const string Author = "Μάριος Γιακαλάρας";
    public const string AuthorRole = "Εκπαιδευτικός ΠΕ86 Πληροφορικής";
    public const string School = "Μαυρογένειο ΕΠΑΛ Σάμου";
    public const string Brand = "Nyx Systems";
    public const string Email = "mgiakalaras@hotmail.com";
    public const string GitHub = "https://github.com/mgiakalaras";
    public const string License = "MIT";

    public static string Version => typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0].Replace("-rc", " RC")
        ?? typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "";

    public static string ReadResource(string name)
    {
        try
        {
            using var stream = typeof(AppInfo).Assembly.GetManifestResourceStream(name);
            if (stream is null) return "";
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch { return ""; }
    }
}

/// <summary>The Ερμής logo (winged school bus): app icon, Windows icon and the logo with the name, in a light and a dark version.</summary>
internal static class AppBrand
{
    private static Image? Load(string name)
    {
        try
        {
            using var stream = typeof(AppBrand).Assembly.GetManifestResourceStream(name);
            if (stream is null) return null;
            using var tmp = Image.FromStream(stream);
            return new Bitmap(tmp);
        }
        catch { return null; }
    }

    private static readonly Lazy<Image?> Logo = new(() => Load("app-icon.png"));
    private static readonly Lazy<Image?> WordmarkLight = new(() => Load("wordmark-light.png"));
    private static readonly Lazy<Image?> WordmarkDark = new(() => Load("wordmark-dark.png"));

    /// <summary>The logo with the name. <paramref name="onDark"/> = the version for dark backgrounds.</summary>
    public static Image? Wordmark(bool onDark) => onDark ? WordmarkDark.Value : WordmarkLight.Value;

    public static void Draw(Graphics graphics, Rectangle bounds)
    {
        var side = Math.Min(bounds.Width, bounds.Height);
        if (side <= 0 || Logo.Value is not { } logo) return;
        DrawImage(graphics, logo, new Rectangle(bounds.Left + (bounds.Width - side) / 2, bounds.Top + (bounds.Height - side) / 2, side, side));
    }

    public static void DrawImage(Graphics graphics, Image image, Rectangle target)
    {
        var state = graphics.Save();
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        graphics.DrawImage(image, target);
        graphics.Restore(state);
    }

    public static Icon CreateIcon()
    {
        using var stream = typeof(AppBrand).Assembly.GetManifestResourceStream("app.ico");
        if (stream is not null) return new Icon(stream);
        return SystemIcons.Application;
    }

    public static void SaveIcon(string path)
    {
        using var icon = CreateIcon();
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        icon.Save(file);
    }
}

/// <summary>The app icon (square).</summary>
internal sealed class BrandMark : Control
{
    public BrandMark()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        AccessibleName = "Λογότυπο " + AppInfo.Name; Size = new Size(56, 56); TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        AppBrand.Draw(e.Graphics, ClientRectangle);
    }
}

/// <summary>The logo with the name. Picks the light or dark version from the colour behind it, so it fits every theme.</summary>
internal sealed class Wordmark : Control
{
    public Wordmark()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        AccessibleName = AppInfo.Title; Size = new Size(320, 92); TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var back = Parent?.BackColor ?? Theme.Current.Window;
        var onDark = back.GetBrightness() < 0.5f;
        if (AppBrand.Wordmark(onDark) is not { } image || Width <= 0 || Height <= 0) return;
        var scale = Math.Min(Width / (float)image.Width, Height / (float)image.Height);
        var w = (int)(image.Width * scale); var h = (int)(image.Height * scale);
        AppBrand.DrawImage(e.Graphics, image, new Rectangle(0, (Height - h) / 2, w, h));
    }
}
