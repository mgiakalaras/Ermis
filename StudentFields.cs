namespace KtelStudentCards;

/// <summary>
/// The fixed list of student fields that the card uses, and how Excel columns are matched to them.
/// The import never creates fields by itself: every column goes to one of these fields or is skipped.
/// The school can still add its own fields from Settings → Fields.
/// </summary>
internal static class StudentFields
{
    public const string LastName = "Επώνυμο";
    public const string FirstName = "Όνομα";
    public const string FatherName = "Πατρώνυμο";
    public const string Grade = "Τάξη";
    public const string Section = "Τμήμα";
    public const string Destination = "Περιγραφή διαδρομής";
    public const string Skip = "— Παράλειψη —";
    public const string SchoolTarget = "Σχολείο (για όλες τις κάρτες)";
    public const string CarrierTarget = "Συγκοινωνιακός φορέας (για όλες τις κάρτες)";

    /// <summary>Card fields kept in <see cref="Student.Extra"/>. They always exist and cannot be deleted.</summary>
    public static readonly string[] Standard = ["Αριθμός δελτίου", "Αριθμός μητρώου", "Μονή διαδρομή", "Διαδρομή με επιστροφή"];

    /// <summary>The KTEL list columns, in the order of the downloadable template.</summary>
    public static readonly (string Header, string Target)[] KtelColumns =
    [
        ("ΣΥΓΚΟΙΝΩΝΙΑΚΟΣ ΦΟΡΕΑΣ", CarrierTarget), ("ΕΙΔΙΚΟ ΜΑΘΗΤΙΚΟ ΔΕΛΤΙΟ Νο", "Αριθμός δελτίου"), ("ΕΠΩΝΥΜΟ", LastName),
        ("ΟΝΟΜΑ", FirstName), ("ΠΑΤΡΩΝΥΜΟ", FatherName), ("ΣΧΟΛΕΙΟ", SchoolTarget), ("ΤΑΞΗ", Grade), ("Α.Μ.Μ.", "Αριθμός μητρώου"),
        ("ΠΕΡΙΓΡΑΦΗ ΔΙΑΔΡΟΜΗΣ", Destination), ("ΔΙΑΔΡΟΜΗ ΜΟΝΗ", "Μονή διαδρομή"), ("ΔΙΑΔΡΟΜΗ ΜΕΤ' ΕΠΙΣΤΡΟΦΗΣ", "Διαδρομή με επιστροφή"),
    ];

    public static bool IsStandard(string field) => Standard.Contains(field, StringComparer.OrdinalIgnoreCase);

    /// <summary>The school's own fields (added from Settings), without the standard ones.</summary>
    public static IEnumerable<string> Custom(SchoolData data) => data.ExtraFields.Where(f => !IsStandard(f));

    /// <summary>Every field an Excel column can go to.</summary>
    public static List<string> ImportTargets(SchoolData data) =>
        [LastName, FirstName, FatherName, Grade, Destination, .. Standard, .. Custom(data), Section, SchoolTarget, CarrierTarget];

    public static string Normalize(string header)
    {
        var text = header.Trim().ToLowerInvariant()
            .Replace("ά", "α").Replace("έ", "ε").Replace("ή", "η").Replace("ί", "ι").Replace("ϊ", "ι").Replace("ΐ", "ι")
            .Replace("ό", "ο").Replace("ύ", "υ").Replace("ϋ", "υ").Replace("ΰ", "υ").Replace("ώ", "ω").Replace("’", "'").Replace("΄", "'").Replace("`", "'");
        // Latin letters that look Greek in headers typed on the wrong keyboard (e.g. "A.M.M.", "No").
        const string latin = "abehikmnoptxyz"; const string greek = "αβεηικμνορτχυζ";
        text = new string(text.Select(c => latin.IndexOf(c) is var i and >= 0 ? greek[i] : c).ToArray());
        return string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Built-in recognition of the usual KTEL / MySchool column titles. Null when unknown.</summary>
    public static string? Guess(string header)
    {
        var n = Normalize(header);
        var compact = new string(n.Where(char.IsLetterOrDigit).ToArray());
        if (compact is "αμμ" or "αμ" || n.Contains("μητρωο")) return "Αριθμός μητρώου";
        if (n.Contains("δελτιο")) return "Αριθμός δελτίου";
        if (n.Contains("διαδρομη") && n.Contains("μονη")) return "Μονή διαδρομή";
        if (n.Contains("διαδρομη") && (n.Contains("επιστρ") || n.Contains("μετ'") || n.Contains("μετ "))) return "Διαδρομή με επιστροφή";
        if (n.Contains("συγκοινωνιακ") || n.Contains("φορεας")) return CarrierTarget;
        if (n.Contains("περιγραφη διαδρομης") || n.Contains("προορισ")) return Destination;
        if (n.Contains("επων")) return LastName;
        if (n.Contains("πατρ") || n.Contains("πατερ")) return FatherName;
        if (n.Contains("ονομ")) return FirstName;
        if (n.Contains("ταξ")) return Grade;
        if (n.Contains("τμημ")) return Section;
        if (compact == "σχολειο" || n.StartsWith("σχολικη μοναδα")) return SchoolTarget;
        if (n.Contains("διαδρομ")) return Destination;
        return null;
    }

    /// <summary>Old names of targets (before 2.2) mapped to the current ones.</summary>
    private static string Upgrade(string target) => target switch
    {
        "Προορισμός" => Destination,
        "Σχολείο (στοιχεία σχολείου)" => SchoolTarget,
        _ => target
    };

    /// <summary>Saved choice for this column title (Settings → Excel), else the built-in guess, else a field with the same name, else skip.</summary>
    public static string Suggest(SchoolData data, string header)
    {
        var targets = ImportTargets(data);
        var key = Normalize(header);
        foreach (var (saved, target) in data.ColumnMap)
        {
            if (Normalize(saved) != key) continue;
            var t = Upgrade(target);
            if (t == Skip) return Skip;
            var match = targets.FirstOrDefault(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }
        var guess = Guess(header);
        if (guess is not null) return guess;
        return targets.FirstOrDefault(x => Normalize(x) == key) ?? Skip;
    }

    /// <summary>Remembers the choice for this column title, so the next import (and colleagues' files) are matched the same way.</summary>
    public static void Remember(SchoolData data, string header, string target)
    {
        var key = Normalize(header);
        if (key.Length == 0) return;
        foreach (var existing in data.ColumnMap.Keys.Where(k => Normalize(k) == key).ToList()) data.ColumnMap.Remove(existing);
        data.ColumnMap[header.Trim()] = target;
    }

    /// <summary>Puts the KTEL column titles in the column map if they are missing (so Settings → Excel is never empty).</summary>
    public static void SeedColumnMap(SchoolData data)
    {
        foreach (var (header, target) in KtelColumns)
            if (!data.ColumnMap.Keys.Any(k => Normalize(k) == Normalize(header))) data.ColumnMap[header] = target;
    }

    public static void Set(Student student, string target, string value)
    {
        switch (target)
        {
            case LastName: student.LastName = value; break;
            case FirstName: student.FirstName = value; break;
            case FatherName: student.FatherName = value; break;
            case Grade: student.Grade = value; break;
            case Section: student.Section = value; break;
            case Destination: student.Destination = value; break;
            case SchoolTarget or CarrierTarget or Skip: break;
            default: student.Extra[target] = value; break;
        }
    }

    /// <summary>Headers of the downloadable template: the KTEL columns plus the school's own fields.</summary>
    public static List<string> TemplateHeaders(SchoolData data) => [.. KtelColumns.Select(c => c.Header), .. Custom(data).Select(f => f.ToUpper())];

    public static List<string> TemplateInstructions(SchoolData data)
    {
        var lines = new List<string>
        {
            $"Πρότυπο λίστας μαθητών για τον «{AppInfo.Name}» — {AppInfo.Tagline}",
            "",
            "Πώς συμπληρώνεται:",
            "1. Στο φύλλο «Μαθητές» γράψτε έναν μαθητή σε κάθε γραμμή, ξεκινώντας από τη γραμμή 2.",
            "2. Μην αλλάζετε, μη σβήνετε και μη μετακινείτε τους τίτλους της πρώτης γραμμής.",
            "3. Υποχρεωτικές στήλες: το επίθετο και το μικρό όνομα του μαθητή. Οι υπόλοιπες συμπληρώνονται όσο γίνεται.",
            "4. Τα κελιά είναι μορφής «κείμενο», ώστε οι αριθμοί (π.χ. 0123) να κρατούν τα μηδενικά μπροστά.",
            "5. Μη βάζετε κενές γραμμές ανάμεσα, ούτε συγχωνευμένα κελιά.",
            "",
            "Τι μπαίνει σε κάθε στήλη:",
        };
        lines.AddRange(KtelColumns.Select(c => $"• {c.Header}  →  {Describe(c.Target)}"));
        lines.AddRange(Custom(data).Select(f => $"• {f.ToUpper()}  →  πεδίο του σχολείου «{f}»"));
        lines.Add("");
        lines.Add("Αν η λίστα σας έχει άλλους τίτλους στηλών, η εφαρμογή ρωτά στην εισαγωγή πού πάει κάθε στήλη και το θυμάται (Ρυθμίσεις → Excel).");
        return lines;
    }

    private static string Describe(string target) => target switch
    {
        CarrierTarget => "ο φορέας, π.χ. ΚΤΕΛ ΣΑΜΟΥ (ίδιος για όλους)",
        SchoolTarget => "το σχολείο (ίδιο για όλους)",
        Destination => "η περιοχή/στάση του μαθητή",
        "Μονή διαδρομή" or "Διαδρομή με επιστροφή" => target.ToLower() + ": ΝΑΙ ή ΟΧΙ",
        _ => target.ToLower()
    };
}
