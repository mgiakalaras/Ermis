using System.Drawing.Printing;

namespace KtelStudentCards;

/// <summary>
/// Our own print window: preview, printer choice and «Print» in one place.
/// It replaces the Windows print dialog, which on Windows 11 says «This app doesn't support print preview»
/// and can hang on «Connecting» while it looks for network printers.
/// Nothing is printed until the user presses «Εκτύπωση».
/// </summary>
internal sealed class PrintWindow : Form
{
    private readonly PrintDocument document;
    private readonly Action<string> configure;
    private readonly Action<Graphics, int> render;
    private readonly Func<string, string>? describe;
    private readonly Func<string, string>? deviceCheck;
    private readonly Action<Graphics, int, bool>? pdfRender;
    private readonly string pdfName;
    private Func<string, Size>? pageSizeFor;
    private readonly Size pageSize;
    private readonly CheckBox pdfPhoto = new() { Text = "με την εικόνα της κάρτας (για έλεγχο)", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 4) };
    private int selectionVersion;
    private readonly int pageCount;
    private readonly ComboBox printerPicker = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly Label printerNote = new() { AutoSize = true, MaximumSize = new Size(300, 0), Tag = "muted", Margin = new Padding(0, 4, 0, 10) };
    private readonly Label pageLabel = new() { AutoSize = true, Margin = new Padding(8, 9, 8, 0) };
    private readonly Label problem = new() { AutoSize = true, MaximumSize = new Size(300, 0), Tag = "warning", Margin = new Padding(0, 6, 0, 6), Visible = false };
    private readonly PagePreview preview = new() { Dock = DockStyle.Fill };
    private readonly Button printButton;
    private int page;

    public string? ChosenPrinter { get; private set; }

    private PrintWindow(PrintDocument document, string what, string initialPrinter, int pageCount, Size pageSize, Action<string> configure, Action<Graphics, int> render,
        Func<string, string>? describe, Func<string, string>? deviceCheck, string note, Action<Graphics, int, bool>? pdfRender, string pdfName)
    {
        this.pdfRender = pdfRender; this.pdfName = pdfName; this.pageSize = pageSize;
        this.document = document; this.configure = configure; this.render = render; this.describe = describe; this.deviceCheck = deviceCheck; this.pageCount = Math.Max(1, pageCount);
        preview.PageSize = pageSize;
        Ui.Prepare(this, "print");
        Text = $"Εκτύπωση — {what}";
        Width = 1180; Height = 780; MinimumSize = new Size(900, 600); StartPosition = FormStartPosition.CenterParent; WindowState = FormWindowState.Maximized;

        var side = new TableLayoutPanel { Dock = DockStyle.Right, Width = 340, ColumnCount = 1, Padding = new Padding(18, 16, 18, 16), Tag = "surface" };
        void Add(Control c, SizeType type = SizeType.AutoSize, float h = 0) { side.RowStyles.Add(new RowStyle(type, h)); side.Controls.Add(c, 0, side.RowStyles.Count - 1); }
        Add(new Label { Text = "Εκτύπωση", AutoSize = true, Font = Ui.Bold(5), Tag = "heading", Margin = new Padding(0, 0, 0, 2) });
        Add(new Label { Text = what, AutoSize = true, Tag = "muted", Margin = new Padding(0, 0, 0, 14) });
        Add(new Label { Text = "Εκτυπωτής", AutoSize = true, Font = Ui.Bold(), Margin = new Padding(0, 0, 0, 4) });
        Add(printerPicker, SizeType.Absolute, 34);
        Add(printerNote);
        Add(problem);
        var nav = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 6) };
        nav.Controls.Add(Ui.Button("◀", (_, _) => GoTo(page - 1), null, "Προηγούμενη", 34));
        nav.Controls.Add(pageLabel);
        nav.Controls.Add(Ui.Button("▶", (_, _) => GoTo(page + 1), null, "Επόμενη", 34));
        Add(nav);
        var zoom = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
        zoom.Controls.Add(Ui.Button("−", (_, _) => Zoom(0.8), null, "Σμίκρυνση", 34));
        zoom.Controls.Add(Ui.Button("Προσαρμογή", (_, _) => preview.Fit(), null, "Ολόκληρη η σελίδα στο παράθυρο", 34));
        zoom.Controls.Add(Ui.Button("+", (_, _) => Zoom(1.25), null, "Μεγέθυνση", 34));
        Add(zoom);
        Add(new Label { Text = note, AutoSize = true, MaximumSize = new Size(300, 0), Tag = "muted", Margin = new Padding(0, 0, 0, 10) });
        Add(new Panel(), SizeType.Percent, 100);
        if (pdfRender is not null)
        {
            Add(new Label { Text = "PDF στο μέγεθος της κάρτας", AutoSize = true, Font = Ui.Bold(), Margin = new Padding(0, 0, 0, 2) });
            Add(pdfPhoto);
            var pdf = Ui.Button("📄  Αποθήκευση PDF…", (_, _) => SavePdf(), null, "Φτιάχνει PDF με μία κάρτα ανά σελίδα, στις πραγματικές διαστάσεις της κάρτας (χωρίς εκτυπωτή)", 38);
            pdf.Dock = DockStyle.Fill; pdf.AutoSize = false; pdf.Margin = new Padding(0, 0, 0, 14);
            Add(pdf, SizeType.Absolute, 52);
        }
        printButton = Ui.Button("🖨  Εκτύπωση", (_, _) => DoPrint(), "primary", "Στέλνει τις σελίδες στον εκτυπωτή", 44);
        printButton.Dock = DockStyle.Fill; printButton.AutoSize = false; printButton.Margin = new Padding(0, 0, 0, 8);
        Add(printButton, SizeType.Absolute, 52);
        var cancel = Ui.Button("Άκυρο", (_, _) => Close(), null, null, 38);
        cancel.Dock = DockStyle.Fill; cancel.AutoSize = false; cancel.Margin = new Padding(0);
        Add(cancel, SizeType.Absolute, 42);
        CancelButton = cancel;

        var previewHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0), Tag = "keep", BackColor = Color.FromArgb(96, 104, 112) };
        preview.Tag = "keep"; preview.BackColor = Color.FromArgb(96, 104, 112);
        preview.Render = (g, i) => this.render(g, i);
        preview.Failed += ex => ShowProblem("Δεν φτιάχτηκε η προεπισκόπηση: " + ex.Message);
        previewHost.Controls.Add(preview);
        Controls.Add(previewHost); Controls.Add(side);

        foreach (var name in InstalledPrinters()) printerPicker.Items.Add(name);
        if (printerPicker.Items.Count == 0) { ShowProblem("Δεν βρέθηκε εγκατεστημένος εκτυπωτής στα Windows."); printButton.Enabled = false; }
        else
        {
            var index = printerPicker.Items.IndexOf(initialPrinter);
            printerPicker.SelectedIndex = index >= 0 ? index : 0;
        }
        printerPicker.SelectedIndexChanged += (_, _) => SelectPrinter();
        Shown += (_, _) => SelectPrinter();
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.PageDown or Keys.Right && !printerPicker.Focused) { GoTo(page + 1); e.Handled = true; }
            else if (e.KeyCode is Keys.PageUp or Keys.Left && !printerPicker.Focused) { GoTo(page - 1); e.Handled = true; }
        };
        UpdatePageLabel();
    }

    /// <summary>Shows the print window. <paramref name="configure"/> prepares the document for the chosen printer (page size, correction, tray).
    /// Returns the printer used, or null if nothing was printed.</summary>
    /// <param name="pageSize">Page size in 1/100 inch (the preview does not ask the printer).</param>
    /// <param name="deviceCheck">Optional check that talks to the printer (margins etc.). It runs in the background with a time limit,
    /// so a network printer that is off or out of reach never freezes the window.</param>
    public static string? Show(IWin32Window owner, PrintDocument document, string what, string lastPrinter, int pageCount, Size pageSize,
        Action<string> configure, Action<Graphics, int> render, Func<string, string>? describe = null, Func<string, string>? deviceCheck = null,
        string? note = null, string? preferredPrinter = null, Action<Graphics, int, bool>? pdfRender = null, string? pdfName = null, Func<string, Size>? pageSizeFor = null)
    {
        using var window = new PrintWindow(document, what, ResolveInitialPrinter(lastPrinter, preferredPrinter), pageCount, pageSize, configure, render, describe, deviceCheck,
            note ?? "Η προεπισκόπηση δείχνει ακριβώς ό,τι θα τυπωθεί.", pdfRender, pdfName ?? document.DocumentName);
        window.pageSizeFor = pageSizeFor;
        window.ShowDialog(owner);
        return window.ChosenPrinter;
    }

    public static List<string> InstalledPrinters()
    {
        try { return PrinterSettings.InstalledPrinters.Cast<string>().OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase).ToList(); }
        catch { return []; }
    }

    /// <summary>The printer chosen in Settings (Microsoft Print to PDF by default), else the last one used, else the Windows default.</summary>
    public static string ResolveInitialPrinter(string lastPrinter, string? preferredPrinter = null)
    {
        var installed = InstalledPrinters();
        bool Has(string? name) => !string.IsNullOrWhiteSpace(name) && installed.Contains(name, StringComparer.OrdinalIgnoreCase);
        if (Has(preferredPrinter)) return installed.First(p => string.Equals(p, preferredPrinter, StringComparison.OrdinalIgnoreCase));
        var preferred = AppSettings.Current.DefaultPrinter;
        if (Has(preferred)) return installed.First(p => string.Equals(p, preferred, StringComparison.OrdinalIgnoreCase));
        if (Has(lastPrinter)) return installed.First(p => string.Equals(p, lastPrinter, StringComparison.OrdinalIgnoreCase));
        if (Has(CardPrinting.PdfPrinter)) return CardPrinting.PdfPrinter;
        try { return new PrinterSettings().PrinterName; } catch { return installed.FirstOrDefault() ?? ""; }
    }

    /// <summary>Choosing a printer only updates the texts. Nothing here talks to the printer on the window's thread.</summary>
    private async void SelectPrinter()
    {
        if (printerPicker.SelectedItem is not string name) return;
        var version = ++selectionVersion;
        problem.Visible = false; printButton.Enabled = true;
        var isPdf = string.Equals(name, CardPrinting.PdfPrinter, StringComparison.OrdinalIgnoreCase);
        var baseNote = (isPdf ? (pdfRender is not null
                ? "⚠ Το «Microsoft Print to PDF» βγάζει πάντα σελίδες A4: η κάρτα θα βρίσκεται στην πάνω αριστερή γωνία της σελίδας. Για PDF στο μέγεθος της κάρτας, πατήστε «Αποθήκευση PDF» παρακάτω.\n"
                : "Αποθηκεύει αρχείο PDF αντί για εκτύπωση — καλό για δοκιμή.\n") : "")
            + (describe?.Invoke(name) ?? "");
        printerNote.Text = baseNote + "\nΈλεγχος εκτυπωτή…";
        if (pageSizeFor is not null) preview.PageSize = pageSizeFor(name);
        GoTo(page);
        var check = Task.Run(() =>
        {
            var settings = new PrinterSettings { PrinterName = name };
            if (!settings.IsValid) return "!Ο εκτυπωτής δεν βρέθηκε στα Windows.";
            return deviceCheck?.Invoke(name) ?? "";
        });
        var finished = await Task.WhenAny(check, Task.Delay(6000));
        if (IsDisposed || version != selectionVersion) return;
        if (finished != check)
        {
            printerNote.Text = baseNote;
            problem.Text = "⚠ Ο εκτυπωτής δεν απαντά. Αν είναι εκτυπωτής δικτύου, ίσως είναι κλειστός ή δεν είστε στο δίκτυο του σχολείου. Μπορείτε να διαλέξετε άλλον (π.χ. Microsoft Print to PDF).";
            problem.Visible = true;
            return;
        }
        string result;
        try { result = await check; }
        catch (Exception ex) { result = "!Ο εκτυπωτής δεν απαντά σωστά (" + ex.Message + ")."; }
        if (result.StartsWith('!')) { printerNote.Text = baseNote; ShowProblem(result[1..]); return; }
        printerNote.Text = baseNote + result;
    }

    private void ShowProblem(string text) { problem.Text = "⚠ " + text; problem.Visible = true; printButton.Enabled = false; }

    private void GoTo(int target)
    {
        page = Math.Clamp(target, 0, pageCount - 1);
        preview.Page = page;
        UpdatePageLabel();
    }

    private void UpdatePageLabel() => pageLabel.Text = $"Σελίδα {page + 1} από {pageCount}";

    private void Zoom(double factor) => preview.ZoomBy((float)factor);

    private void SavePdf()
    {
        if (pdfRender is null) return;
        var name = string.Concat((pdfName.Length > 0 ? pdfName : AppInfo.Name).Split(Path.GetInvalidFileNameChars()));
        using var dialog = new SaveFileDialog { Title = "Αποθήκευση PDF στο μέγεθος της κάρτας", FileName = name + ".pdf", Filter = "PDF (*.pdf)|*.pdf" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var withPhoto = pdfPhoto.Checked;
        var old = printerNote.Text;
        Cursor = Cursors.WaitCursor; Enabled = false;
        try
        {
            PdfCardWriter.Write(dialog.FileName, pageSize, pageCount, (g, i) => pdfRender(g, i, withPhoto), withPhoto, done =>
            {
                printerNote.Text = $"Δημιουργία PDF: {done} από {pageCount}…";
                printerNote.Refresh();
            });
            printerNote.Text = old;
            Enabled = true; Cursor = Cursors.Default;
            if (Ui.Confirm(this, $"Το PDF αποθηκεύτηκε ({pageCount} {(pageCount == 1 ? "σελίδα" : "σελίδες")}, {pageSize.Width * 0.254:0} × {pageSize.Height * 0.254:0} mm).\n\nΝα ανοίξει τώρα;", "Αποθήκευση PDF", warning: false))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = dialog.FileName, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Error("pdf", ex);
            printerNote.Text = old;
            Ui.Error(this, "Δεν αποθηκεύτηκε το PDF: " + ex.Message, "Αποθήκευση PDF");
        }
        finally { Enabled = true; Cursor = Cursors.Default; }
    }

    private void DoPrint()
    {
        if (printerPicker.SelectedItem is not string name) return;
        Cursor = Cursors.WaitCursor;
        try
        {
            document.PrinterSettings.PrinterName = name;
            configure(name);
            document.PrintController = new StandardPrintController();
            document.Print();
            ChosenPrinter = name;
            Close();
        }
        catch (Exception ex)
        {
            AppLog.Error("print", ex);
            Ui.Error(this, "Η εκτύπωση δεν ολοκληρώθηκε. Ελέγξτε ότι ο εκτυπωτής είναι ανοιχτός και συνδεδεμένος.\n\nΛεπτομέρειες: " + ex.Message, "Εκτύπωση");
        }
        finally { document.PrintController = null!; Cursor = Cursors.Default; }
    }

    /// <summary>
    /// Draws one page at a time with the same drawing code as the printer (1 unit = 1/100 inch).
    /// It never asks the printer anything, so it is instant and cannot hang on a slow or offline printer.
    /// </summary>
    private sealed class PagePreview : Panel
    {
        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public Action<Graphics, int>? Render { get; set; }
        public event Action<Exception>? Failed;
        private Size pageSize = new(600, 375);
        private int pageIndex;
        private float zoom; // 0 = fit to window
        private Bitmap? cache;

        public PagePreview() { DoubleBuffered = true; AutoScroll = true; ResizeRedraw = true; }

        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public Size PageSize { get => pageSize; set { pageSize = value; Rebuild(true); } }
        [System.ComponentModel.Browsable(false), System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public int Page { get => pageIndex; set { pageIndex = value; Rebuild(true); } }
        public void Fit() { zoom = 0; Rebuild(true); }
        public void ZoomBy(float factor) { zoom = Math.Clamp((zoom == 0 ? FitScale() : zoom) * factor, 0.2f, 8f); Rebuild(true); }

        private float FitScale()
        {
            var w = Math.Max(50, ClientSize.Width - 48); var h = Math.Max(50, ClientSize.Height - 48);
            return Math.Max(0.05f, Math.Min(w / (float)pageSize.Width, h / (float)pageSize.Height));
        }

        private void Rebuild(bool redraw)
        {
            if (redraw) { cache?.Dispose(); cache = null; }
            var scale = zoom == 0 ? FitScale() : zoom;
            AutoScrollMinSize = zoom == 0 ? Size.Empty : new Size((int)(pageSize.Width * scale) + 48, (int)(pageSize.Height * scale) + 48);
            Invalidate();
        }

        protected override void OnResize(EventArgs eventargs) { base.OnResize(eventargs); if (zoom == 0) Rebuild(true); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var scale = zoom == 0 ? FitScale() : zoom;
            var w = Math.Max(1, (int)(pageSize.Width * scale)); var h = Math.Max(1, (int)(pageSize.Height * scale));
            if (cache is null || cache.Width != w || cache.Height != h)
            {
                cache?.Dispose();
                cache = new Bitmap(w, h);
                cache.SetResolution(100, 100); // so point-size fonts measure in the same 1/100-inch units as the page
                using var g = Graphics.FromImage(cache);
                g.Clear(Color.White);
                g.PageUnit = GraphicsUnit.Pixel;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                try { Render?.Invoke(g, pageIndex); }
                catch (Exception ex) { var handler = Failed; BeginInvoke(() => handler?.Invoke(ex)); }
            }
            var x = Math.Max(24, (ClientSize.Width - w) / 2) + AutoScrollPosition.X;
            var y = Math.Max(24, (ClientSize.Height - h) / 2) + AutoScrollPosition.Y;
            using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) e.Graphics.FillRectangle(shadow, x + 5, y + 5, w, h);
            e.Graphics.DrawImageUnscaled(cache, x, y);
        }

        protected override void Dispose(bool disposing) { if (disposing) cache?.Dispose(); base.Dispose(disposing); }
    }
}
