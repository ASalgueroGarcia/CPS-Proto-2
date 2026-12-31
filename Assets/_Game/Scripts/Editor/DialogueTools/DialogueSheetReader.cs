using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Reads the dialogue sheet and checks it. Entries are only safe to save when there are no errors.</summary>
public static class DialogueSheetReader
{
    public class Result
    {
        public readonly List<DialogueEntry> Entries = new List<DialogueEntry>();
        public readonly List<string> Errors = new List<string>();
    }

    public class Changes
    {
        public List<string> Added;
        public List<string> Changed;
        public List<string> Removed;
    }

    private static readonly string[] Header = { "ID", "Type", "Speaker", "Next_ID", "EN", "ES" };

    public static Result Read(string csv)
    {
        var result = new Result();
        List<List<string>> rows;

        try
        {
            rows = DialogueCsv.Parse(csv);
        }
        catch (FormatException e)
        {
            result.Errors.Add(e.Message);
            return result;
        }

        if (rows.Count == 0 || !HasExpectedHeader(rows[0]))
        {
            result.Errors.Add($"Row 1: the first columns must be {string.Join(", ", Header)}, in that order.");
            return result;
        }

        // Every ID in the sheet, so a link to a row with another mistake is not reported as broken too.
        var allIds = new HashSet<string>(rows.Skip(1).Select(row => Cell(row, 0).Trim()));
        var usedIds = new HashSet<string>();

        for (int i = 1; i < rows.Count; i++)
        {
            List<string> row = rows[i];
            if (row.All(string.IsNullOrWhiteSpace)) continue;

            int errorsBefore = result.Errors.Count;
            void Error(string message) => result.Errors.Add($"Row {i + 1}: {message}");

            var entry = new DialogueEntry
            {
                id = Cell(row, 0).Trim(),
                textEN = Cell(row, 4),
                textES = Cell(row, 5),
                nextId = Cell(row, 3).Trim()
            };

            if (entry.id.Length == 0)
                Error("the ID is empty.");
            else if (!usedIds.Add(entry.id))
                Error($"the ID '{entry.id}' is repeated.");

            if (!TryParseName(Cell(row, 1), out entry.type))
                Error($"unknown Type '{Cell(row, 1)}'. Use {Names<DialogueLineType>()}.");

            if (!TryParseName(Cell(row, 2), out entry.speaker))
                Error($"unknown Speaker '{Cell(row, 2)}'. Use {Names<Speaker>()}.");

            if (string.IsNullOrWhiteSpace(entry.textEN))
                Error("the EN text is empty.");

            if (entry.nextId.Length > 0)
            {
                foreach (string target in entry.nextId.Split('|').Select(id => id.Trim()))
                {
                    if (target.Length == 0)
                        Error("Next_ID has an empty option next to a '|'.");
                    else if (!allIds.Contains(target))
                        Error($"Next_ID points to '{target}', which does not exist.");
                }
            }

            if (result.Errors.Count == errorsBefore)
                result.Entries.Add(entry);
        }

        if (result.Entries.Count == 0 && result.Errors.Count == 0)
            result.Errors.Add("The sheet has no dialogue lines.");

        return result;
    }

    public static Changes Compare(IEnumerable<DialogueEntry> before, IReadOnlyCollection<DialogueEntry> after)
    {
        var old = new Dictionary<string, DialogueEntry>();
        foreach (DialogueEntry entry in before)
            old.TryAdd(entry.id ?? string.Empty, entry);

        var newIds = new HashSet<string>(after.Select(e => e.id));

        return new Changes
        {
            Added = after.Where(e => !old.ContainsKey(e.id)).Select(e => e.id).ToList(),
            Changed = after.Where(e => old.TryGetValue(e.id, out DialogueEntry o) && !SameContent(o, e)).Select(e => e.id).ToList(),
            Removed = old.Keys.Where(id => !newIds.Contains(id)).ToList()
        };
    }

    private static bool SameContent(DialogueEntry a, DialogueEntry b) =>
        a.type == b.type && a.speaker == b.speaker &&
        (a.textEN ?? "") == (b.textEN ?? "") &&
        (a.textES ?? "") == (b.textES ?? "") &&
        (a.nextId ?? "") == (b.nextId ?? "");

    private static bool HasExpectedHeader(List<string> row)
    {
        for (int i = 0; i < Header.Length; i++)
            if (!string.Equals(Cell(row, i).Trim(), Header[i], StringComparison.OrdinalIgnoreCase))
                return false;

        return true;
    }

    private static string Cell(List<string> row, int column) => column < row.Count ? row[column] : string.Empty;

    // Enum.TryParse alone would also accept numbers.
    private static bool TryParseName<T>(string text, out T value) where T : struct, Enum
    {
        value = default;
        text = text.Trim();
        return Enum.GetNames(typeof(T)).Contains(text) && Enum.TryParse(text, out value);
    }

    private static string Names<T>() => string.Join(", ", Enum.GetNames(typeof(T)));
}
