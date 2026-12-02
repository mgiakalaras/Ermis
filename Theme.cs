using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace KtelStudentCards;

internal enum ThemeMode { Dark, Light, System, Ocean, Graphite, Olive, Aegean, HighContrast }

internal sealed record Palette(
    bool IsDark, Color Window, Color Surface, Color SurfaceAlt, Color Sidebar, Color SidebarText, Color Input, Color Border,
    Color Text, Color TextMuted, Color Accent, Color AccentHover, Color AccentText, Color Danger, Color DangerText,
    Color GridHeader, Color Selection, Color SelectionText, Color Success, Color Warning, Color Canvas)
{
    public static readonly Palette Dark = new(
        true,
        Window: Color.FromArgb(15, 23, 32), Surface: Color.FromArgb(22, 33, 44), SurfaceAlt: Color.FromArgb(27, 40, 52),
        Sidebar: Color.FromArgb(10, 16, 23), SidebarText: Color.FromArgb(200, 212, 220),
        Input: Color.FromArgb(30, 45, 58), Border: Color.FromArgb(48, 66, 82),
        Text: Color.FromArgb(232, 236, 240), TextMuted: Color.FromArgb(150, 166, 176),
        Accent: Color.FromArgb(31, 166, 160), AccentHover: Color.FromArgb(42, 190, 183), AccentText: Color.White,
        Danger: Color.FromArgb(200, 68, 68), DangerText: Color.White,
        GridHeader: Color.FromArgb(18, 28, 38), Selection: Color.FromArgb(25, 110, 108), SelectionText: Color.White,
        Success: Color.FromArgb(90, 200, 130), Warning: Color.FromArgb(240, 180, 80), Canvas: Color.FromArgb(28, 38, 48));

    public static readonly Palette Light = new(
        false,
        Window: Color.FromArgb(244, 246, 248), Surface: Color.White, SurfaceAlt: Color.FromArgb(246, 248, 250),
        Sidebar: Color.FromArgb(22, 55, 77), SidebarText: Color.FromArgb(225, 236, 242),
        Input: Color.White, Border: Color.FromArgb(196, 204, 212),
        Text: Color.FromArgb(28, 36, 44), TextMuted: Color.FromArgb(100, 112, 122),
        Accent: Color.FromArgb(33, 99, 164), AccentHover: Color.FromArgb(44, 116, 186), AccentText: Color.White,
        Danger: Color.FromArgb(171, 57, 57), DangerText: Color.White,
        GridHeader: Color.FromArgb(232, 237, 242), Selection: Color.FromArgb(33, 99, 164), SelectionText: Color.White,
        Success: Color.FromArgb(40, 120, 70), Warning: Color.FromArgb(171, 90, 20), Canvas: Color.FromArgb(235, 239, 243));

    public static readonly Palette Ocean = new(
        true,
        Window: Color.FromArgb(10, 31, 58),
        Surface: Color.FromArgb(16, 42, 74),
        SurfaceAlt: Color.FromArgb(19, 48, 80),
        Sidebar: Color.FromArgb(7, 24, 48),
        SidebarText: Color.FromArgb(230, 244, 255),
        Input: Color.FromArgb(20, 48, 80),
        Border: Color.FromArgb(42, 74, 106),
        Text: Color.FromArgb(242, 248, 255),
        TextMuted: Color.FromArgb(160, 192, 208),
        Accent: Color.FromArgb(11, 132, 198),
        AccentHover: Color.FromArgb(26, 152, 218),
        AccentText: Color.FromArgb(255, 255, 255),
        Danger: Color.FromArgb(198, 40, 40),
        DangerText: Color.FromArgb(255, 255, 255),
        GridHeader: Color.FromArgb(13, 36, 66),
        Selection: Color.FromArgb(0, 106, 158),
        SelectionText: Color.FromArgb(255, 255, 255),
        Success: Color.FromArgb(93, 211, 158),
        Warning: Color.FromArgb(245, 182, 82),
        Canvas: Color.FromArgb(14, 34, 56));

    public static readonly Palette Graphite = new(
        true,
        Window: Color.FromArgb(26, 26, 26),
        Surface: Color.FromArgb(36, 36, 36),
        SurfaceAlt: Color.FromArgb(42, 42, 42),
        Sidebar: Color.FromArgb(19, 19, 19),
        SidebarText: Color.FromArgb(237, 237, 237),
        Input: Color.FromArgb(44, 44, 44),
        Border: Color.FromArgb(60, 60, 60),
        Text: Color.FromArgb(242, 242, 242),
        TextMuted: Color.FromArgb(170, 170, 170),
        Accent: Color.FromArgb(255, 179, 0),
        AccentHover: Color.FromArgb(255, 194, 51),
        AccentText: Color.FromArgb(0, 0, 0),
        Danger: Color.FromArgb(198, 40, 40),
        DangerText: Color.FromArgb(255, 255, 255),
        GridHeader: Color.FromArgb(32, 32, 32),
        Selection: Color.FromArgb(179, 126, 0),
        SelectionText: Color.FromArgb(255, 255, 255),
        Success: Color.FromArgb(107, 203, 119),
        Warning: Color.FromArgb(255, 179, 0),
        Canvas: Color.FromArgb(32, 32, 32));

    public static readonly Palette Olive = new(
        true,
        Window: Color.FromArgb(35, 43, 22),
        Surface: Color.FromArgb(46, 56, 28),
        SurfaceAlt: Color.FromArgb(52, 63, 32),
        Sidebar: Color.FromArgb(26, 33, 16),
        SidebarText: Color.FromArgb(245, 240, 224),
        Input: Color.FromArgb(54, 66, 31),
        Border: Color.FromArgb(78, 92, 48),
        Text: Color.FromArgb(245, 240, 224),
        TextMuted: Color.FromArgb(200, 185, 148),
        Accent: Color.FromArgb(212, 160, 23),
        AccentHover: Color.FromArgb(226, 178, 50),
        AccentText: Color.FromArgb(0, 0, 0),
        Danger: Color.FromArgb(198, 40, 40),
        DangerText: Color.FromArgb(255, 255, 255),
        GridHeader: Color.FromArgb(40, 49, 23),
        Selection: Color.FromArgb(142, 107, 15),
        SelectionText: Color.FromArgb(255, 255, 255),
        Success: Color.FromArgb(159, 211, 107),
        Warning: Color.FromArgb(232, 184, 74),
        Canvas: Color.FromArgb(38, 46, 24));

    public static readonly Palette Aegean = new(
        false,
        Window: Color.FromArgb(232, 244, 253),
        Surface: Color.FromArgb(255, 255, 255),
        SurfaceAlt: Color.FromArgb(242, 248, 254),
        Sidebar: Color.FromArgb(11, 79, 134),
        SidebarText: Color.FromArgb(242, 248, 255),
        Input: Color.FromArgb(255, 255, 255),
        Border: Color.FromArgb(160, 200, 232),
        Text: Color.FromArgb(21, 37, 54),
        TextMuted: Color.FromArgb(70, 98, 126),
        Accent: Color.FromArgb(0, 105, 168),
        AccentHover: Color.FromArgb(11, 124, 194),
        AccentText: Color.FromArgb(255, 255, 255),
        Danger: Color.FromArgb(198, 40, 40),
        DangerText: Color.FromArgb(255, 255, 255),
        GridHeader: Color.FromArgb(220, 238, 251),
        Selection: Color.FromArgb(0, 105, 168),
        SelectionText: Color.FromArgb(255, 255, 255),
        Success: Color.FromArgb(30, 122, 62),
        Warning: Color.FromArgb(154, 91, 0),
        Canvas: Color.FromArgb(221, 235, 247));

    public static readonly Palette HighContrast = new(
        true,
        Window: Color.FromArgb(0, 0, 0),
        Surface: Color.FromArgb(13, 13, 13),
        SurfaceAlt: Color.FromArgb(28, 28, 28),
        Sidebar: Color.FromArgb(0, 0, 0),
        SidebarText: Color.FromArgb(255, 255, 255),
        Input: Color.FromArgb(0, 0, 0),
        Border: Color.FromArgb(255, 255, 255),
        Text: Color.FromArgb(255, 255, 255),
        TextMuted: Color.FromArgb(217, 217, 217),
        Accent: Color.FromArgb(255, 255, 0),
        AccentHover: Color.FromArgb(255, 255, 102),
        AccentText: Color.FromArgb(0, 0, 0),
        Danger: Color.FromArgb(192, 0, 0),
        DangerText: Color.FromArgb(255, 255, 255),
        GridHeader: Color.FromArgb(26, 26, 26),
        Selection: Color.FromArgb(255, 255, 0),
        SelectionText: Color.FromArgb(0, 0, 0),
        Success: Color.FromArgb(0, 255, 102),
        Warning: Color.FromArgb(255, 176, 0),
        Canvas: Color.FromArgb(0, 0, 0));

}

/// <summary>
/// Runtime theming for code-built WinForms. Roles are given with Control.Tag:
/// buttons "primary" / "danger" / "nav"; labels "muted" / "heading"; panels "surface" / "sidebar";
/// "keep" = do not touch this control or its children (e.g. the white card preview).
/// </summary>
internal static class Theme
{
    public static Palette Current { get; private set; } = Palette.Dark;
    public static ThemeMode Mode { get; private set; } = ThemeMode.Dark;
    public static event Action? Changed;

    public static void Set(ThemeMode mode)
    {
        Mode = mode;
        Current = Resolve(mode);
        foreach (Form form in Application.OpenForms.Cast<Form>().ToList()) Apply(form);
        Changed?.Invoke();
    }

    public static Palette Resolve(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => Palette.Light, ThemeMode.Dark => Palette.Dark, ThemeMode.Ocean => Palette.Ocean, ThemeMode.Graphite => Palette.Graphite,
        ThemeMode.Olive => Palette.Olive, ThemeMode.Aegean => Palette.Aegean, ThemeMode.HighContrast => Palette.HighContrast,
        _ => SystemUsesLight() ? Palette.Light : Palette.Dark
    };

    public static readonly (ThemeMode Mode, string Name, string Hint)[] Choices =
    [
        (ThemeMode.Dark, "Νύχτα", "Σκούρο με τιρκουάζ (προεπιλογή)"),
        (ThemeMode.Ocean, "Ωκεανός", "Σκούρο μπλε"),
        (ThemeMode.Graphite, "Γραφίτης", "Ουδέτερο γκρι με κεχριμπαρί"),
        (ThemeMode.Olive, "Ελιά", "Μεσογειακό λαδί με χρυσό"),
        (ThemeMode.Light, "Φωτεινό", "Ανοιχτό, κλασικό"),
        (ThemeMode.Aegean, "Αιγαίο", "Λευκό με γαλάζιο"),
        (ThemeMode.HighContrast, "Υψηλή αντίθεση", "Για δύσκολη ανάγνωση"),
        (ThemeMode.System, "Όπως τα Windows", "Ακολουθεί τη ρύθμιση των Windows"),
    ];

    private static bool SystemUsesLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
        }
        catch { return true; }
    }

    private static readonly HashSet<Control> Hooked = [];

    /// <summary>Styles the control and all children, now and when children are added later.</summary>
    public static void Apply(Control root)
    {
        if (IsKeep(root)) return;
        Style(root);
        if (Hooked.Add(root))
        {
            root.ControlAdded += (_, e) => { if (e.Control is not null) Apply(e.Control); };
            root.Disposed += (_, _) => Hooked.Remove(root);
        }
        foreach (Control child in root.Controls) Apply(child);
        if (root is Form form) ApplyTitleBar(form);
        if (root.ContextMenuStrip is { } menu) StyleStrip(menu);
    }

    private static bool IsKeep(Control c) => c.Tag as string == "keep";

    private static Color ContainerBack(Control c)
    {
        var tag = c.Tag as string;
        if (tag == "sidebar") return Current.Sidebar;
        if (tag == "surface") return Current.Surface;
        // Transparent-like: take the parent's colour so nested layout panels blend in.
        for (var p = c.Parent; p is not null; p = p.Parent)
        {
            if (p is TabPage) return Current.Surface;
            var pt = p.Tag as string;
            if (pt == "sidebar") return Current.Sidebar;
            if (pt == "surface") return Current.Surface;
            if (p is Form) break;
        }
        return Current.Window;
    }

    private static void Style(Control c)
    {
        var p = Current;
        switch (c)
        {
            case Form f:
                f.BackColor = p.Window; f.ForeColor = p.Text;
                break;
            case Button b:
                StyleButton(b);
                if (Hooked.Add(b)) { b.EnabledChanged += (_, _) => StyleButton(b); b.Disposed += (_, _) => Hooked.Remove(b); }
                break;
            case LinkLabel link:
                link.BackColor = ContainerBack(link); link.LinkColor = p.Accent; link.ActiveLinkColor = p.AccentHover; link.VisitedLinkColor = p.Accent;
                break;
            case Label label:
                label.UseMnemonic = false;
                label.BackColor = ContainerBack(label);
                var tag = label.Tag as string;
                label.ForeColor = InSidebar(label) ? p.SidebarText : tag == "muted" ? p.TextMuted : tag == "accent" ? p.Accent : tag == "warning" ? p.Warning : tag == "success" ? p.Success : p.Text;
                break;
            case TextBoxBase box:
                box.BackColor = box.ReadOnly && box is TextBox ? p.SurfaceAlt : p.Input; box.ForeColor = p.Text; box.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ComboBox combo:
                combo.FlatStyle = FlatStyle.Flat; combo.BackColor = p.Input; combo.ForeColor = p.Text;
                break;
            case NumericUpDown number:
                number.BackColor = p.Input; number.ForeColor = p.Text; number.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListBox list:
                list.BackColor = p.Input; list.ForeColor = p.Text; list.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListView view:
                view.BackColor = p.Input; view.ForeColor = p.Text;
                break;
            case CheckBox or RadioButton:
                c.BackColor = ContainerBack(c); c.ForeColor = InSidebar(c) ? p.SidebarText : p.Text;
                break;
            case TabControl tabs:
                tabs.BackColor = p.Window; tabs.ForeColor = p.Text;
                break;
            case TabPage page:
                page.BackColor = p.Surface; page.ForeColor = p.Text; page.UseVisualStyleBackColor = false;
                break;
            case DataGridView grid:
                StyleGrid(grid);
                break;
            case ToolStrip strip:
                StyleStrip(strip);
                break;
            case SplitContainer split:
                split.BackColor = p.Border; split.Panel1.BackColor = ContainerBack(split); split.Panel2.BackColor = ContainerBack(split);
                break;
            case Panel or TableLayoutPanel or FlowLayoutPanel or GroupBox or UserControl:
                c.BackColor = ContainerBack(c); c.ForeColor = p.Text;
                break;
        }
    }

    private static bool InSidebar(Control c)
    {
        for (var p = c; p is not null; p = p.Parent) if (p.Tag as string == "sidebar") return true;
        return false;
    }

    private static void StyleButton(Button b)
    {
        var p = Current;
        var role = b.Tag as string;
        b.FlatStyle = FlatStyle.Flat; b.UseVisualStyleBackColor = false; b.FlatAppearance.BorderSize = 1;
        (Color back, Color fore, Color border, Color hover) = role switch
        {
            "primary" => (p.Accent, p.AccentText, p.Accent, p.AccentHover),
            "danger" => (p.Danger, p.DangerText, p.Danger, ControlPaint.Light(p.Danger, 0.15f)),
            "nav" => (p.Sidebar, p.SidebarText, p.Sidebar, ControlPaint.Light(p.Sidebar, p.IsDark ? 0.35f : 0.15f)),
            "nav-active" => (ControlPaint.Light(p.Sidebar, p.IsDark ? 0.5f : 0.25f), Color.White, p.Accent, ControlPaint.Light(p.Sidebar, p.IsDark ? 0.55f : 0.3f)),
            _ => (p.Surface, p.Text, p.Border, p.SurfaceAlt == p.Surface ? p.Window : p.SurfaceAlt)
        };
        if (!b.Enabled)
        {
            back = p.IsDark ? Color.FromArgb(40, 52, 62) : Color.FromArgb(225, 229, 233);
            fore = p.TextMuted; border = back; hover = back;
        }
        b.BackColor = back; b.ForeColor = fore; b.FlatAppearance.BorderColor = border;
        b.FlatAppearance.MouseOverBackColor = hover; b.FlatAppearance.MouseDownBackColor = hover;
        if (role is "nav" or "nav-active") { b.FlatAppearance.BorderSize = role == "nav-active" ? 0 : 0; b.TextAlign = ContentAlignment.MiddleLeft; }
    }

    private static void StyleGrid(DataGridView g)
    {
        var p = Current;
        g.BackgroundColor = p.Surface; g.GridColor = p.Border; g.BorderStyle = BorderStyle.FixedSingle; g.EnableHeadersVisualStyles = false;
        g.DefaultCellStyle.BackColor = p.Surface; g.DefaultCellStyle.ForeColor = p.Text;
        g.DefaultCellStyle.SelectionBackColor = p.Selection; g.DefaultCellStyle.SelectionForeColor = p.SelectionText;
        g.AlternatingRowsDefaultCellStyle.BackColor = p.SurfaceAlt; g.AlternatingRowsDefaultCellStyle.ForeColor = p.Text;
        g.AlternatingRowsDefaultCellStyle.SelectionBackColor = p.Selection; g.AlternatingRowsDefaultCellStyle.SelectionForeColor = p.SelectionText;
        g.ColumnHeadersDefaultCellStyle.BackColor = p.GridHeader; g.ColumnHeadersDefaultCellStyle.ForeColor = p.Text;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.GridHeader; g.ColumnHeadersDefaultCellStyle.SelectionForeColor = p.Text;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single; g.RowHeadersDefaultCellStyle.BackColor = p.GridHeader;
    }

    public static void StyleStrip(ToolStrip strip)
    {
        strip.Renderer = new ToolStripProfessionalRenderer(new Colors(Current)) { RoundedEdges = false };
        strip.BackColor = Current.Surface; strip.ForeColor = Current.Text;
        foreach (ToolStripItem item in strip.Items) item.ForeColor = Current.Text;
    }

    public static void ApplyTitleBar(Form form)
    {
        void Set()
        {
            try
            {
                var value = Current.IsDark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, 20, ref value, sizeof(int)) != 0) DwmSetWindowAttribute(form.Handle, 19, ref value, sizeof(int));
            }
            catch { /* older Windows: keep the default title bar */ }
        }
        if (form.IsHandleCreated) Set(); else form.HandleCreated += (_, _) => Set();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private sealed class Colors(Palette p) : ProfessionalColorTable
    {
        private Color Hover => p.IsDark ? Color.FromArgb(40, 70, 80) : Color.FromArgb(218, 232, 246);
        public override Color ToolStripDropDownBackground => p.Surface;
        public override Color ImageMarginGradientBegin => p.Surface;
        public override Color ImageMarginGradientMiddle => p.Surface;
        public override Color ImageMarginGradientEnd => p.Surface;
        public override Color MenuBorder => p.Border;
        public override Color MenuItemBorder => p.Accent;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Hover;
        public override Color MenuItemPressedGradientEnd => Hover;
        public override Color MenuStripGradientBegin => p.Surface;
        public override Color MenuStripGradientEnd => p.Surface;
        public override Color SeparatorDark => p.Border;
        public override Color SeparatorLight => p.Border;
        public override Color StatusStripGradientBegin => p.Surface;
        public override Color StatusStripGradientEnd => p.Surface;
        public override Color ToolStripBorder => p.Border;
        public override Color ToolStripGradientBegin => p.Surface;
        public override Color ToolStripGradientMiddle => p.Surface;
        public override Color ToolStripGradientEnd => p.Surface;
    }
}
