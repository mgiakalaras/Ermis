namespace KtelStudentCards;

/// <summary>
/// Helpers for the student fields that can be placed on a card: how many students have a value,
/// renaming and merging of extra fields (so a card field never points at an empty field by mistake).
/// </summary>
internal static class FieldTools
{
    public static readonly (string Key, string Label)[] BuiltIn =
    [
        ("school:CarrierName", "Συγκοινωνιακός φορέας"), ("school:SchoolName", "Σχολείο"), ("school:Director", "Διευθυντής/ντρια"),
        ("school:YearStart", "Έτος (από)"), ("school:YearEnd", "Έτος (έως)"),
        ("student:LastName", "Επώνυμο"), ("student:FirstName", "Όνομα"), ("student:FatherName", "Πατρώνυμο"),
        ("student:Grade", "Τάξη"), ("student:Section", "Τμήμα"), ("student:Destination", "Περιγραφή διαδρομής"),
    ];

    /// <summary>All fields that can go on a card: built-in, the standard KTEL extras and the school's own extras.</summary>
    public static List<(string Key, string Label)> AllChoices(SchoolData school)
    {
        var list = BuiltIn.ToList();
        foreach (var name in new[] { "Αριθμός δελτίου", "Αριθμός μητρώου", "Μονή διαδρομή", "Διαδρομή με επιστροφή" }.Concat(school.ExtraFields))
            if (!list.Any(x => string.Equals(x.Key, "extra:" + name, StringComparison.OrdinalIgnoreCase))) list.Add(("extra:" + name, name));
        return list;
    }

    /// <summary>Number of students that would print something for this field (school fields count for everyone if filled).</summary>
    public static int CountFilled(SchoolData school, string key)
    {
        var profile = new CardPrintProfile { CarrierName = school.CarrierName };
        if (key.StartsWith("school:", StringComparison.Ordinal))
            return string.IsNullOrWhiteSpace(CardPrinting.GetValue(key, school, profile, null)) ? 0 : school.Students.Count;
        return school.Students.Count(s => !string.IsNullOrWhiteSpace(CardPrinting.GetValue(key, school, profile, s)));
    }

    public static string Describe(SchoolData school, string key)
    {
        var total = school.Students.Count;
        if (total == 0) return "";
        var filled = CountFilled(school, key);
        return filled == 0 ? "χωρίς στοιχεία" : filled == total ? $"όλοι ({total})" : $"{filled} από {total}";
    }

    public static int ExtraCount(SchoolData school, string field) =>
        school.Students.Count(s => s.Extra.TryGetValue(field, out var v) && !string.IsNullOrWhiteSpace(v));

    /// <summary>All extra field names that exist in the list or in any student's data.</summary>
    public static List<string> ExtraNames(SchoolData school) =>
        school.ExtraFields.Concat(school.Students.SelectMany(s => s.Extra.Keys)).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.CurrentCulture).ToList();

    public static void Rename(SchoolData school, string from, string to)
    {
        foreach (var s in school.Students)
            if (s.Extra.Remove(from, out var value) && !string.IsNullOrWhiteSpace(value)) s.Extra[to] = value;
        ReplaceInList(school, from, to);
        ReplaceKeys(school, "extra:" + from, "extra:" + to);
    }

    /// <summary>Copies values of <paramref name="from"/> into <paramref name="to"/> where it is empty, then removes <paramref name="from"/>.</summary>
    public static int Merge(SchoolData school, string from, string to)
    {
        var moved = 0;
        foreach (var s in school.Students)
        {
            if (!s.Extra.Remove(from, out var value) || string.IsNullOrWhiteSpace(value)) continue;
            if (!s.Extra.TryGetValue(to, out var existing) || string.IsNullOrWhiteSpace(existing)) { s.Extra[to] = value; moved++; }
        }
        ReplaceInList(school, from, to);
        ReplaceKeys(school, "extra:" + from, "extra:" + to);
        return moved;
    }

    public static void Delete(SchoolData school, string field)
    {
        foreach (var s in school.Students) s.Extra.Remove(field);
        school.ExtraFields.RemoveAll(x => string.Equals(x, field, StringComparison.OrdinalIgnoreCase));
        foreach (var t in school.Templates) t.Fields.RemoveAll(f => string.Equals(f.Key, "extra:" + field, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Which standard KTEL field an Excel header means (e.g. "ΕΙΔΙΚΟ ΜΑΘΗΤΙΚΟ ΔΕΛΤΙΟ Νο" → "Αριθμός δελτίου"), or null.
    /// </summary>
    public static string? StandardFieldFor(string header)
    {
        var n = StudentFields.Normalize(header);
        var compact = new string(n.Where(char.IsLetterOrDigit).ToArray());
        if (compact is "αμμ" or "αμ" || n.Contains("μητρωο")) return "Αριθμός μητρώου";
        if (n.Contains("δελτιο")) return "Αριθμός δελτίου";
        if (n.Contains("διαδρομη") && n.Contains("μονη")) return "Μονή διαδρομή";
        if (n.Contains("διαδρομη") && (n.Contains("επιστρ") || n.Contains("μετ'") || n.Contains("μετ "))) return "Διαδρομή με επιστροφή";
        return null;
    }

    /// <summary>
    /// Data imported by older versions may sit in a field named after the Excel column ("A.M.M.", "Ειδικό μαθητικό δελτίο")
    /// while the card uses the standard field, which stays empty. Moves such values into the empty standard field.
    /// Never overwrites a value. Returns the names of the fields that were merged.
    /// </summary>
    public static List<string> AutoRepair(SchoolData school)
    {
        var merged = new List<string>();
        if (school.Students.Count == 0) return merged;
        foreach (var name in ExtraNames(school))
        {
            var standard = StandardFieldFor(name);
            if (standard is null || string.Equals(standard, name, StringComparison.OrdinalIgnoreCase)) continue;
            if (ExtraCount(school, name) == 0)
            {
                // An empty leftover from an old import (e.g. "A.M.M." after clearing the students): just drop it.
                if (!school.Templates.Any(t => t.Fields.Any(f => string.Equals(f.Key, "extra:" + name, StringComparison.OrdinalIgnoreCase))))
                    school.ExtraFields.RemoveAll(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
                else ReplaceKeys(school, "extra:" + name, "extra:" + standard);
                continue;
            }
            if (ExtraCount(school, standard) > 0) continue;
            Merge(school, name, standard);
            merged.Add($"{name} → {standard}");
        }
        return merged;
    }

    private static void ReplaceInList(SchoolData school, string from, string to)
    {
        var index = school.ExtraFields.FindIndex(x => string.Equals(x, from, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) school.ExtraFields.RemoveAt(index);
        if (!school.ExtraFields.Contains(to, StringComparer.OrdinalIgnoreCase)) school.ExtraFields.Insert(Math.Max(0, Math.Min(index, school.ExtraFields.Count)), to);
    }

    private static void ReplaceKeys(SchoolData school, string fromKey, string toKey)
    {
        foreach (var t in school.Templates)
        {
            var hasTarget = t.Fields.Any(f => string.Equals(f.Key, toKey, StringComparison.OrdinalIgnoreCase));
            foreach (var f in t.Fields.Where(f => string.Equals(f.Key, fromKey, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                if (hasTarget) t.Fields.Remove(f); // the target is already on the card: keep its position
                else { f.Key = toKey; hasTarget = true; }
            }
        }
    }
}
