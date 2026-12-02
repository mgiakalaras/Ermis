using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text;

namespace KtelStudentCards;

/// <summary>
/// Writes a PDF with one page per card, at the exact size of the card (e.g. 152 × 95 mm).
/// Each page is drawn with the same code as the printer, at 300 dpi, so it looks exactly like the print.
/// No printer driver is involved (Microsoft Print to PDF only knows standard paper sizes such as A4).
/// </summary>
internal static class PdfCardWriter
{
    // 300 dpi keeps the text sharp; the version with the scanned card (for checking on screen) uses 200 dpi to stay small.
    private const int TextDpi = 300, PhotoDpi = 200;

    /// <param name="pageSize">Page size in 1/100 inch.</param>
    /// <param name="render">Draws page <c>i</c>; 1 world unit = 1/100 inch.</param>
    /// <param name="withPhoto">True when the page has the scanned card behind (saved as JPEG; otherwise lossless).</param>
    /// <param name="progress">Called after each page with the number of pages done.</param>
    public static void Write(string path, Size pageSize, int pageCount, Action<Graphics, int> render, bool withPhoto, Action<int>? progress = null)
    {
        var Dpi = withPhoto ? PhotoDpi : TextDpi;
        var widthPx = (int)Math.Round(pageSize.Width / 100.0 * Dpi);
        var heightPx = (int)Math.Round(pageSize.Height / 100.0 * Dpi);
        var widthPt = pageSize.Width * 72.0 / 100.0;
        var heightPt = pageSize.Height * 72.0 / 100.0;
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        var offsets = new List<long>();
        void Raw(string text) { var b = Encoding.ASCII.GetBytes(text); file.Write(b, 0, b.Length); }
        void BeginObject(int number) { while (offsets.Count < number) offsets.Add(0); offsets[number - 1] = file.Position; Raw($"{number} 0 obj\n"); }

        Raw("%PDF-1.4\n");
        // Objects: 1 catalog, 2 pages, then 3 per page (page, content, image).
        var pageObjects = Enumerable.Range(0, pageCount).Select(i => 3 + i * 3).ToList();

        BeginObject(1); Raw("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        BeginObject(2); Raw($"<< /Type /Pages /Count {pageCount} /Kids [{string.Join(" ", pageObjects.Select(n => $"{n} 0 R"))}] >>\nendobj\n");

        var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var jpegParams = new EncoderParameters(1);
        jpegParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);

        for (var i = 0; i < pageCount; i++)
        {
            byte[] data; string filter;
            using (var bitmap = new Bitmap(widthPx, heightPx, PixelFormat.Format24bppRgb))
            {
                bitmap.SetResolution(100, 100); // point-size fonts measure in 1/100-inch units, like on paper
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.White);
                    g.PageUnit = GraphicsUnit.Pixel;
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.ScaleTransform(Dpi / 100f, Dpi / 100f);
                    render(g, i);
                }
                if (withPhoto)
                {
                    using var ms = new MemoryStream();
                    bitmap.Save(ms, jpeg, jpegParams);
                    data = ms.ToArray(); filter = "/DCTDecode";
                }
                else { data = Deflate(RawRgb(bitmap)); filter = "/FlateDecode"; }
            }
            var page = pageObjects[i];
            BeginObject(page);
            Raw(string.Format(inv, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {0:0.###} {1:0.###}] /Resources << /XObject << /Im0 {2} 0 R >> >> /Contents {3} 0 R >>\nendobj\n",
                widthPt, heightPt, page + 2, page + 1));
            var content = string.Format(inv, "q {0:0.###} 0 0 {1:0.###} 0 0 cm /Im0 Do Q", widthPt, heightPt);
            BeginObject(page + 1); Raw($"<< /Length {content.Length} >>\nstream\n{content}\nendstream\nendobj\n");
            BeginObject(page + 2);
            Raw($"<< /Type /XObject /Subtype /Image /Width {widthPx} /Height {heightPx} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter {filter} /Length {data.Length} >>\nstream\n");
            file.Write(data, 0, data.Length);
            Raw("\nendstream\nendobj\n");
            progress?.Invoke(i + 1);
        }

        var xref = file.Position;
        var sb = new StringBuilder();
        sb.Append($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) sb.Append($"{o:D10} 00000 n \n");
        sb.Append($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        Raw(sb.ToString());
    }

    /// <summary>Pixels as R,G,B bytes, top row first (the order PDF expects).</summary>
    private static byte[] RawRgb(Bitmap bitmap)
    {
        var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var bits = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            var stride = Math.Abs(bits.Stride);
            var row = new byte[stride];
            var result = new byte[bitmap.Width * bitmap.Height * 3];
            for (var y = 0; y < bitmap.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(bits.Scan0 + y * bits.Stride, row, 0, stride);
                var o = y * bitmap.Width * 3;
                for (var x = 0; x < bitmap.Width; x++)
                {
                    result[o + x * 3] = row[x * 3 + 2];     // R (GDI+ stores B,G,R)
                    result[o + x * 3 + 1] = row[x * 3 + 1]; // G
                    result[o + x * 3 + 2] = row[x * 3];     // B
                }
            }
            return result;
        }
        finally { bitmap.UnlockBits(bits); }
    }

    private static byte[] Deflate(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data, 0, data.Length);
        return ms.ToArray();
    }
}
