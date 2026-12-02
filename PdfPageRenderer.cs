using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace KtelStudentCards;

/// <summary>Renders the first page of a scanned PDF (e.g. a scanner's output) with the Windows built-in PDF engine.</summary>
internal static class PdfPageRenderer
{
    public static async Task<Bitmap> RenderFirstPageAsync(string pdfPath, double dpi = 300)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdfPath));
        var document = await PdfDocument.LoadFromFileAsync(file);
        if (document.PageCount == 0) throw new InvalidDataException("Το PDF δεν έχει σελίδες.");
        using var page = document.GetPage(0);
        var scale = dpi / 96.0; // page.Size is in DIPs (1/96 inch)
        double width = page.Size.Width * scale, height = page.Size.Height * scale;
        var longest = Math.Max(width, height);
        if (longest > 6000) { width *= 6000 / longest; height *= 6000 / longest; }
        var options = new PdfPageRenderOptions { DestinationWidth = (uint)Math.Max(1, width), DestinationHeight = (uint)Math.Max(1, height) };
        using var stream = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(stream, options);
        stream.Seek(0);
        using var managed = new MemoryStream();
        using (var source = stream.AsStreamForRead()) await source.CopyToAsync(managed);
        managed.Position = 0;
        using var decoded = new Bitmap(managed);
        return new Bitmap(decoded);
    }

    public static Bitmap Rotate(Bitmap source, RotateFlipType rotation)
    {
        var copy = new Bitmap(source);
        copy.RotateFlip(rotation);
        return copy;
    }
}
