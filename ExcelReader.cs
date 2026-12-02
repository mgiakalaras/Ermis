using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace KtelStudentCards;

internal static class ExcelReader
{
    internal sealed record ImportData(List<List<string>> Rows, string? SchoolYear);

    public static ImportData Read(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".csv") return new ImportData(ReadCsv(path), null);
        if (ext != ".xlsx") throw new InvalidDataException("Υποστηρίζονται αρχεία Excel .xlsx και αρχεία .csv. Αποθηκεύστε παλαιότερα .xls ως .xlsx.");
        FileStream file;
        try { file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        catch (IOException ex) { throw new InvalidDataException("Το αρχείο δεν μπορεί να ανοίξει. Αν είναι ανοιχτό στο Excel, κλείστε το και δοκιμάστε ξανά.", ex); }
        using var stream = file;
        ZipArchive zip;
        try { zip = new ZipArchive(stream, ZipArchiveMode.Read); }
        catch (InvalidDataException ex) { throw new InvalidDataException("Το αρχείο δεν είναι έγκυρο Excel .xlsx.", ex); }
        using var _ = zip;
        XDocument? sharedDoc = ReadXml(zip, "xl/sharedStrings.xml");
        var shared = sharedDoc?.Root?.Elements().Where(e => e.Name.LocalName == "si")
            .Select(si => string.Concat(si.Descendants().Where(t => t.Name.LocalName == "t").Select(t => t.Value))).ToList() ?? [];
        var workbook = ReadXml(zip, "xl/workbook.xml") ?? throw new InvalidDataException("Δεν βρέθηκε το βιβλίο Excel.");
        var rels = ReadXml(zip, "xl/_rels/workbook.xml.rels");
        var targets = rels?.Root?.Elements().Where(x => x.Name.LocalName == "Relationship")
            .ToDictionary(x => (string)x.Attribute("Id")!, x => (string)x.Attribute("Target")!) ?? [];
        var sheets = workbook.Descendants().Where(x => x.Name.LocalName == "sheet").ToList();
        if (sheets.Count == 0) throw new InvalidDataException("Το αρχείο Excel δεν περιέχει φύλλο εργασίας.");
        var allRows = new List<List<List<string>>>();
        foreach (var sheet in sheets)
        {
            var rid = sheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
            if (rid is null || !targets.TryGetValue(rid, out var target)) continue;
            var sheetUri = target.StartsWith('/') ? new Uri("http://x" + target) : new Uri("http://x/xl/" + target);
            var entryPath = Uri.UnescapeDataString(sheetUri.AbsolutePath.TrimStart('/'));
            var doc = ReadXml(zip, entryPath);
            if (doc is not null) allRows.Add(ReadRows(doc, shared));
        }
        if (allRows.Count == 0) throw new InvalidDataException("Δεν βρέθηκαν δεδομένα στα φύλλα Excel.");

        var reportSheet = allRows.FirstOrDefault(rows => FindMySchoolHeader(rows) >= 0);
        if (reportSheet is null) return new ImportData(allRows[0], FindSchoolYear(allRows[0]));
        var reportHeaderIndex = FindMySchoolHeader(reportSheet);
        var originalHeaders = reportSheet[reportHeaderIndex];
        var columnIndices = Enumerable.Range(0, originalHeaders.Count).Where(i => !string.IsNullOrWhiteSpace(originalHeaders[i])).ToList();
        var headers = columnIndices.Select(i => originalHeaders[i].Trim()).ToList();
        var surnameColumn = FindColumn(originalHeaders, "επωνυμο");
        var firstNameColumn = FindStudentNameColumn(originalHeaders);
        if (surnameColumn < 0 || firstNameColumn < 0) throw new InvalidDataException("Δεν εντοπίστηκαν οι στήλες ονόματος στη λίστα MySchool.");

        var merged = new List<List<string>> { headers };
        foreach (var sheetRows in allRows)
        {
            var headerIndex = FindMySchoolHeader(sheetRows);
            if (headerIndex < 0) continue;
            var sheetHeader = sheetRows[headerIndex];
            var sheetSurname = FindColumn(sheetHeader, "επωνυμο");
            var sheetFirstName = FindStudentNameColumn(sheetHeader);
            if (sheetSurname < 0 || sheetFirstName < 0) continue;
            var sheetColumns = Enumerable.Range(0, sheetHeader.Count).Where(i => !string.IsNullOrWhiteSpace(sheetHeader[i])).ToList();
            foreach (var row in sheetRows.Skip(headerIndex + 1))
            {
                if (Get(row, sheetSurname).Length == 0 || Get(row, sheetFirstName).Length == 0) continue;
                merged.Add(sheetColumns.Select(i => Get(row, i)).ToList());
            }
        }
        if (merged.Count == 1) throw new InvalidDataException("Το αρχείο δεν έχει μαθητές κάτω από τους τίτλους των στηλών (η 1η γραμμή είναι οι τίτλοι, οι μαθητές από τη 2η και κάτω).");
        return new ImportData(merged, FindSchoolYear(allRows[0]));
    }

    private static List<List<string>> ReadRows(XDocument doc, List<string> shared)
    {
        var rows = new List<List<string>>();
        foreach (var row in doc.Descendants().Where(x => x.Name.LocalName == "row"))
        {
            var cells = new List<string>();
            foreach (var cell in row.Elements().Where(x => x.Name.LocalName == "c"))
            {
                var refText = (string?)cell.Attribute("r") ?? "A1";
                var col = ColumnIndex(refText);
                while (cells.Count <= col) cells.Add("");
                var value = cell.Elements().FirstOrDefault(x => x.Name.LocalName == "v")?.Value ??
                            string.Concat(cell.Descendants().Where(x => x.Name.LocalName == "t").Select(x => x.Value));
                if ((string?)cell.Attribute("t") == "s" && int.TryParse(value, out var index) && index >= 0 && index < shared.Count) value = shared[index];
                cells[col] = value;
            }
            rows.Add(cells);
        }
        return rows;
    }

    private static int FindMySchoolHeader(List<List<string>> rows) => rows.FindIndex(row => FindColumn(row, "επωνυμο") >= 0 && FindStudentNameColumn(row) >= 0);

    private static int FindColumn(List<string> row, string fragment) => row.FindIndex(value => Normalize(value).Contains(fragment, StringComparison.Ordinal));

    private static int FindStudentNameColumn(List<string> row) => row.FindIndex(value =>
    {
        var normalized = Normalize(value);
        return normalized.Contains("ονομα") && (normalized.Contains("μαθητ") || normalized == "ονομα");
    });

    private static string Normalize(string value) => value.Trim().ToLowerInvariant()
        .Replace("ά", "α").Replace("έ", "ε").Replace("ή", "η").Replace("ί", "ι")
        .Replace("ό", "ο").Replace("ύ", "υ").Replace("ώ", "ω");

    private static string Get(List<string> row, int index) => index >= 0 && index < row.Count ? row[index].Trim() : "";

    private static string? FindSchoolYear(List<List<string>> rows)
    {
        foreach (var row in rows)
            for (var i = 0; i < row.Count; i++)
                if (Normalize(row[i]).Contains("σχολικο ετος"))
                    for (var next = i + 1; next < row.Count; next++)
                        if (!string.IsNullOrWhiteSpace(row[next])) return row[next].Trim();
        return null;
    }

    private static XDocument? ReadXml(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path);
        if (entry is null) return null;
        using var stream = entry.Open();
        return XDocument.Load(stream);
    }

    private static int ColumnIndex(string cellRef)
    {
        var letters = Regex.Match(cellRef, "^[A-Za-z]+").Value;
        var result = 0;
        foreach (var c in letters) result = result * 26 + char.ToUpperInvariant(c) - 'A' + 1;
        return Math.Max(0, result - 1);
    }

    private static List<List<string>> ReadCsv(string path)
    {
        byte[] bytes;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var memory = new MemoryStream(); file.CopyTo(memory); bytes = memory.ToArray();
        }
        catch (IOException ex) { throw new InvalidDataException("Το αρχείο δεν μπορεί να ανοίξει. Αν είναι ανοιχτό στο Excel, κλείστε το και δοκιμάστε ξανά.", ex); }
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException)
        {
            // Greek Excel saves "CSV" in Windows-1253, not UTF-8.
            text = Encoding.GetEncoding(1253).GetString(bytes);
        }
        if (text.Length > 0 && text[0] == '\uFEFF') text = text[1..];
        var firstLine = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        var delimiter = firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';'
            : firstLine.Count(c => c == '\t') > firstLine.Count(c => c == ',') ? '\t' : ',';
        var result = new List<List<string>>();
        var values = new List<string>(); var current = new StringBuilder(); var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { current.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else current.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == delimiter) { values.Add(current.ToString()); current.Clear(); }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                values.Add(current.ToString()); current.Clear(); result.Add(values); values = [];
            }
            else current.Append(c);
        }
        if (current.Length > 0 || values.Count > 0) { values.Add(current.ToString()); result.Add(values); }
        return result;
    }
}
