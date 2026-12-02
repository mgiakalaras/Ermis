namespace KtelStudentCards;

/// <summary>Small helpers so every window looks and behaves the same.</summary>
internal static class Ui
{
    public static readonly ToolTip Tips = new() { AutoPopDelay = 15000, InitialDelay = 400 };

    public static float BaseSize => AppSettings.Current.LargeText ? 11.5f : 10f;
    public static Font BaseFont => new("Segoe UI", BaseSize);
    public static Font Bold(float delta = 0) => new("Segoe UI", BaseSize + delta, FontStyle.Bold);

    public static Button Button(string text, EventHandler? click, string? role = null, string? tip = null, int height = 36)
    {
        var b = new Button { Text = text, AutoSize = true, Height = height, MinimumSize = new Size(0, height), Padding = new Padding(10, 2, 10, 2), Margin = new Padding(0, 3, 8, 3), Tag = role, Cursor = Cursors.Hand, UseMnemonic = false };
        if (click is not null) b.Click += click;
        if (tip is not null) Tips.SetToolTip(b, tip);
        return b;
    }

    public static Label Label(string text, string? role = null, bool autoSize = true) => new() { Text = text, AutoSize = autoSize, Tag = role };

    /// <summary>Common setup for dialogs: font, icon, theme, F1 help.</summary>
    public static void Prepare(Form form, string? helpTopic = null)
    {
        form.Font = BaseFont;
        try { form.Icon = AppBrand.CreateIcon(); } catch { }
        form.KeyPreview = true;
        if (helpTopic is not null)
            form.KeyDown += (_, e) => { if (e.KeyCode == Keys.F1) { HelpForm.ShowTopic(form, helpTopic); e.Handled = true; } };
        form.Load += (_, _) => Theme.Apply(form);
    }

    public static bool Confirm(IWin32Window owner, string text, string title, bool warning = true) =>
        MessageBox.Show(owner, text, title, MessageBoxButtons.YesNo, warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    public static void Info(IWin32Window owner, string text, string title) => MessageBox.Show(owner, text, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    public static void Error(IWin32Window owner, string text, string title) => MessageBox.Show(owner, text, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
}

/// <summary>Sidebar button with a Windows icon-font glyph (Segoe Fluent Icons / Segoe MDL2 Assets).</summary>
internal sealed class NavButton : Button
{
    private static readonly Lazy<string> IconFamily = new(() =>
    {
        try
        {
            var names = FontFamily.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : names.Contains("Segoe MDL2 Assets") ? "Segoe MDL2 Assets" : "";
        }
        catch { return ""; }
    });

    public string Glyph { get; }

    public NavButton(string text, string glyph, bool active = false)
    {
        Glyph = glyph; Text = text; Tag = active ? "nav-active" : "nav"; UseMnemonic = false; Cursor = Cursors.Hand;
        AutoSize = false; Height = 42; Dock = DockStyle.Top; Margin = new Padding(0, 1, 0, 1);
        Padding = new Padding(IconFamily.Value.Length > 0 ? 42 : 12, 0, 0, 0); TextAlign = ContentAlignment.MiddleLeft;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (IconFamily.Value.Length == 0) return;
        if (Tag as string == "nav-active")
            using (var bar = new SolidBrush(Theme.Current.Accent)) e.Graphics.FillRectangle(bar, 0, 8, 4, Height - 16);
        using var font = new Font(IconFamily.Value, 13f, GraphicsUnit.Point);
        TextRenderer.DrawText(e.Graphics, Glyph, font, new Rectangle(12, 0, 26, Height), ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}
