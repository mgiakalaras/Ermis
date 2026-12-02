using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace KtelStudentCards;

/// <summary>
/// Imports a new blank card from a scan (PNG/JPG/BMP/TIFF or the first page of a PDF):
/// the user marks the card on the scan, gives its real size, and gets a new card template.
/// </summary>
internal sealed class TemplateImportForm : Form
{
    private readonly CropBox crop = new() { Dock = DockStyle.Fill, Tag = "keep" };
    private readonly TextBox nameInput = new() { Width = 260 };
    private readonly NumericUpDown widthInput = new() { Minimum = 50, Maximum = 300, DecimalPlaces = 1, Increment = 0.5m, Value = 152, Width = 90 };
    private readonly NumericUpDown heightInput = new() { Minimum = 30, Maximum = 300, DecimalPlaces = 1, Increment = 0.5m, Value = 95, Width = 90 };
    private readonly CheckBox copyFields = new() { Text = "Αντιγραφή των θέσεων πεδίων από την τωρινή κάρτα", AutoSize = true, Checked = true };
    private readonly Label info = Ui.Label("Πατήστε «Άνοιγμα σάρωσης…» και διαλέξτε την εικόνα ή το PDF της κενής κάρτας.", "muted");
    private readonly CardTemplate? basedOn;
    private Bitmap? scan;
    private double scanDpi;
    public CardTemplate? Result { get; private set; }

    public TemplateImportForm(CardTemplate? basedOn)
    {
        this.basedOn = basedOn;
        Ui.Prepare(this, "newcard");
        Text = "Νέα κάρτα από σάρωση"; Width = 1120; Height = 800; MinimumSize = new Size(900, 640); StartPosition = FormStartPosition.CenterParent;
        nameInput.Text = $"Κάρτα ΚΤΕΛ {DateTime.Now:yyyy}";

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 4), WrapContents = true };
        top.Controls.Add(Ui.Button("Άνοιγμα σάρωσης…", async (_, _) => await OpenScan(), "primary"));
        top.Controls.Add(Ui.Button("↻ 90°", (_, _) => RotateScan(RotateFlipType.Rotate90FlipNone), null, "Περιστροφή δεξιόστροφα"));
        top.Controls.Add(Ui.Button("↺ 90°", (_, _) => RotateScan(RotateFlipType.Rotate270FlipNone), null, "Περιστροφή αριστερόστροφα"));
        top.Controls.Add(Ui.Button("180°", (_, _) => RotateScan(RotateFlipType.Rotate180FlipNone)));
        top.Controls.Add(Ui.Button("Αυτόματος εντοπισμός", (_, _) => AutoDetect(), null, "Βρίσκει μόνο του την περιοχή της κάρτας μέσα στη σάρωση"));
        top.Controls.Add(Ui.Button("Όλη η εικόνα", (_, _) => { if (scan is not null) crop.Selection = new Rectangle(Point.Empty, scan.Size); }));
        var help = new Label { Dock = DockStyle.Top, Height = 46, Padding = new Padding(14, 4, 14, 0), Tag = "muted",
            Text = "Η επιλογή (πλαίσιο) πρέπει να πέφτει ακριβώς στις άκρες της κάρτας. Σύρετε το πλαίσιο για να το μετακινήσετε (ή βελάκια, Shift = πιο γρήγορα), ή σύρετε έξω από αυτό για νέο. Η εικόνα δεν τυπώνεται ποτέ." };

        var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 110, ColumnCount = 6, Padding = new Padding(12, 6, 12, 6) };
        bottom.Controls.Add(Ui.Label("Όνομα"), 0, 0); bottom.Controls.Add(nameInput, 1, 0);
        bottom.Controls.Add(Ui.Label("Πλάτος (mm)"), 2, 0); bottom.Controls.Add(widthInput, 3, 0);
        bottom.Controls.Add(Ui.Label("Ύψος (mm)"), 4, 0); bottom.Controls.Add(heightInput, 5, 0);
        bottom.Controls.Add(copyFields, 0, 1); bottom.SetColumnSpan(copyFields, 4);
        bottom.Controls.Add(info, 0, 2); bottom.SetColumnSpan(info, 6);
        foreach (Control c in bottom.Controls) c.Margin = new Padding(0, 6, 10, 0);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 54, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 8, 12, 8) };
        buttons.Controls.Add(Ui.Button("Δημιουργία κάρτας →", (_, _) => Create(), "primary"));
        buttons.Controls.Add(Ui.Button("Ακύρωση", (_, _) => Close()));
        Controls.Add(crop); Controls.Add(help); Controls.Add(top); Controls.Add(bottom); Controls.Add(buttons);
        crop.SelectionChanged += UpdateInfo;
        if (basedOn is not null) { widthInput.Value = (decimal)basedOn.WidthMm; heightInput.Value = (decimal)basedOn.HeightMm; }
        else copyFields.Checked = false;
        FormClosed += (_, _) => scan?.Dispose();
    }

    private async Task OpenScan()
    {
        using var picker = new OpenFileDialog
        {
            Title = "Σάρωση κενής κάρτας", Filter = "Εικόνα ή PDF (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.pdf)|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.pdf"
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        UseWaitCursor = true; info.Text = "Φόρτωση…";
        try
        {
            Bitmap loaded;
            if (Path.GetExtension(picker.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase)) { loaded = await PdfPageRenderer.RenderFirstPageAsync(picker.FileName, 300); scanDpi = 300; }
            else
            {
                using var tmp = Image.FromFile(picker.FileName);
                scanDpi = tmp.HorizontalResolution is > 99 and < 1300 ? tmp.HorizontalResolution : 0;
                loaded = new Bitmap(tmp);
            }
            scan?.Dispose(); scan = loaded;
            crop.Image = scan;
            AutoDetect();
        }
        catch (Exception ex) { AppLog.Error("scan", ex); Ui.Error(this, "Δεν ήταν δυνατό το άνοιγμα της σάρωσης.\n\n" + ex.Message, "Σάρωση"); info.Text = ""; }
        finally { UseWaitCursor = false; }
    }

    private void RotateScan(RotateFlipType rotation)
    {
        if (scan is null) return;
        var rotated = PdfPageRenderer.Rotate(scan, rotation);
        scan.Dispose(); scan = rotated; crop.Image = scan; AutoDetect();
    }

    /// <summary>Finds the area that contains printed content (ignores scanner speckles).</summary>
    private void AutoDetect()
    {
        if (scan is null) return;
        var step = Math.Max(1, Math.Max(scan.Width, scan.Height) / 900);
        var w = scan.Width / step; var h = scan.Height / step;
        var cols = new int[w]; var rows = new int[h];
        var data = scan.LockBits(new Rectangle(Point.Empty, scan.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var stride = data.Stride; var bytes = new byte[stride * scan.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var i = y * step * stride + x * step * 4;
                    var lum = (bytes[i] * 11 + bytes[i + 1] * 59 + bytes[i + 2] * 30) / 100;
                    if (lum < 150) { cols[x]++; rows[y]++; }
                }
        }
        finally { scan.UnlockBits(data); }
        int First(int[] a, int min) { for (var i = 0; i < a.Length; i++) if (a[i] >= min) return i; return 0; }
        int Last(int[] a, int min) { for (var i = a.Length - 1; i >= 0; i--) if (a[i] >= min) return i; return a.Length - 1; }
        int colMin = Math.Max(2, h / 150), rowMin = Math.Max(2, w / 150);
        var left = First(cols, colMin) * step; var right = (Last(cols, colMin) + 1) * step;
        var top = First(rows, rowMin) * step; var bottom = (Last(rows, rowMin) + 1) * step;
        var pad = Math.Max(4, scan.Width / 200);
        var rect = Rectangle.FromLTRB(Math.Max(0, left - pad), Math.Max(0, top - pad), Math.Min(scan.Width, right + pad), Math.Min(scan.Height, bottom + pad));
        if (rect.Width <= 20 || rect.Height <= 20) rect = new Rectangle(Point.Empty, scan.Size);
        if (scanDpi > 0)
        {
            // The white card rarely shows its edges on a scan, but the scan resolution is known:
            // make the selection exactly the card's real size, centred on the printed content.
            var cardW = (int)Math.Round((double)widthInput.Value / 25.4 * scanDpi);
            var cardH = (int)Math.Round((double)heightInput.Value / 25.4 * scanDpi);
            // A scan that is already the card (e.g. a PDF cropped to the card) may be a few pixels smaller: take it whole.
            if (cardW > scan.Width && cardW <= scan.Width * 1.05) cardW = scan.Width;
            if (cardH > scan.Height && cardH <= scan.Height * 1.05) cardH = scan.Height;
            if (cardW <= scan.Width && cardH <= scan.Height)
            {
                var cx = rect.Left + rect.Width / 2; var cy = rect.Top + rect.Height / 2;
                rect = new Rectangle(Math.Clamp(cx - cardW / 2, 0, scan.Width - cardW), Math.Clamp(cy - cardH / 2, 0, scan.Height - cardH), cardW, cardH);
            }
        }
        crop.Selection = rect;
    }

    private void UpdateInfo()
    {
        if (scan is null || crop.Selection.Width <= 0) return;
        var ratio = crop.Selection.Width / (double)crop.Selection.Height;
        var wanted = (double)widthInput.Value / (double)heightInput.Value;
        var dpi = crop.Selection.Width / ((double)widthInput.Value / 25.4);
        var off = Math.Abs(ratio - wanted) / wanted;
        info.Text = $"Επιλογή {crop.Selection.Width} × {crop.Selection.Height} px (≈{dpi:0} dpi). " +
                    (off > 0.04 ? $"Προσοχή: η αναλογία ({ratio:0.00}) διαφέρει από την κάρτα ({wanted:0.00}). Διορθώστε την επιλογή ή τις διαστάσεις." : "Η αναλογία ταιριάζει με τις διαστάσεις της κάρτας.");
        info.Tag = off > 0.04 ? "warning" : "success"; Theme.Apply(info);
    }

    private void Create()
    {
        if (scan is null) { Ui.Info(this, "Ανοίξτε πρώτα τη σάρωση της κενής κάρτας.", "Νέα κάρτα"); return; }
        var rect = Rectangle.Intersect(crop.Selection, new Rectangle(Point.Empty, scan.Size));
        if (rect.Width < 50 || rect.Height < 30) { Ui.Info(this, "Σύρετε ένα ορθογώνιο γύρω από την κάρτα.", "Νέα κάρτα"); return; }
        var widthMm = (double)widthInput.Value; var heightMm = (double)heightInput.Value;
        // Store at ~150 dpi: sharp enough on screen, small inside the encrypted file.
        var targetW = (int)Math.Round(widthMm / 25.4 * 150); var targetH = (int)Math.Round(heightMm / 25.4 * 150);
        using var output = new Bitmap(targetW, targetH, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(output))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.Clear(Color.White);
            g.DrawImage(scan, new Rectangle(0, 0, targetW, targetH), rect, GraphicsUnit.Pixel);
        }
        var template = new CardTemplate
        {
            Name = nameInput.Text.Trim().Length > 0 ? nameInput.Text.Trim() : "Νέα κάρτα",
            WidthMm = widthMm, HeightMm = heightMm,
            Fields = copyFields.Checked && basedOn is not null ? basedOn.Fields.Select(f => f.Clone()).ToList() : CardTemplate.DefaultFields()
        };
        template.SetImage(output);
        Result = template; DialogResult = DialogResult.OK; Close();
    }
}

/// <summary>Shows an image scaled to fit and lets the user drag a selection rectangle (in image pixels).</summary>
internal sealed class CropBox : Control
{
    private Image? image;
    private Rectangle selection;
    private Point? dragStart;
    private Point moveOrigin;
    private Rectangle moveStartSelection;
    private bool moving;
    public event Action? SelectionChanged;

    public CropBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true; Cursor = Cursors.Cross;
    }

    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Image? Image { get => image; set { image = value; selection = value is null ? Rectangle.Empty : new Rectangle(Point.Empty, value.Size); Invalidate(); SelectionChanged?.Invoke(); } }
    [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Rectangle Selection { get => selection; set { selection = value; Invalidate(); SelectionChanged?.Invoke(); } }

    private RectangleF ImageBounds()
    {
        if (image is null) return RectangleF.Empty;
        var scale = Math.Min((Width - 20f) / image.Width, (Height - 20f) / image.Height);
        var w = image.Width * scale; var h = image.Height * scale;
        return new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);
    }

    private Point ToImage(Point p)
    {
        var b = ImageBounds(); if (image is null || b.Width <= 0) return Point.Empty;
        var x = (int)Math.Round((p.X - b.X) / b.Width * image.Width); var y = (int)Math.Round((p.Y - b.Y) / b.Height * image.Height);
        return new Point(Math.Clamp(x, 0, image.Width), Math.Clamp(y, 0, image.Height));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Theme.Current.Canvas);
        if (image is null)
        {
            TextRenderer.DrawText(g, "Δεν έχει ανοιχτεί σάρωση.", Font, ClientRectangle, Theme.Current.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        var b = ImageBounds();
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.DrawImage(image, b);
        if (selection.Width <= 0 || selection.Height <= 0) return;
        var sx = b.Width / image.Width; var sy = b.Height / image.Height;
        var r = new RectangleF(b.X + selection.X * sx, b.Y + selection.Y * sy, selection.Width * sx, selection.Height * sy);
        using var shade = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
        using var region = new Region(b); region.Exclude(r); g.FillRegion(shade, region);
        using var pen = new Pen(Color.FromArgb(31, 166, 160), 2f);
        g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        if (image is null || e.Button != MouseButtons.Left) return;
        var p = ToImage(e.Location);
        if (selection.Contains(p)) { moving = true; moveOrigin = p; moveStartSelection = selection; Cursor = Cursors.SizeAll; }
        else dragStart = p;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (image is null) return;
        var now = ToImage(e.Location);
        if (moving)
        {
            var r = moveStartSelection; r.Offset(now.X - moveOrigin.X, now.Y - moveOrigin.Y);
            r.X = Math.Clamp(r.X, 0, Math.Max(0, image.Width - r.Width)); r.Y = Math.Clamp(r.Y, 0, Math.Max(0, image.Height - r.Height));
            selection = r; Invalidate(); return;
        }
        if (dragStart is not { } start) { Cursor = selection.Contains(now) ? Cursors.SizeAll : Cursors.Cross; return; }
        selection = Rectangle.FromLTRB(Math.Min(start.X, now.X), Math.Min(start.Y, now.Y), Math.Max(start.X, now.X), Math.Max(start.Y, now.Y));
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (dragStart is null && !moving) return;
        dragStart = null; moving = false; SelectionChanged?.Invoke();
    }

    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (image is null) return;
        var step = e.Shift ? 20 : 2;
        var r = selection;
        switch (e.KeyCode)
        {
            case Keys.Left: r.X -= step; break;
            case Keys.Right: r.X += step; break;
            case Keys.Up: r.Y -= step; break;
            case Keys.Down: r.Y += step; break;
            default: return;
        }
        r.X = Math.Clamp(r.X, 0, Math.Max(0, image.Width - r.Width)); r.Y = Math.Clamp(r.Y, 0, Math.Max(0, image.Height - r.Height));
        e.Handled = true; Selection = r;
    }
}
