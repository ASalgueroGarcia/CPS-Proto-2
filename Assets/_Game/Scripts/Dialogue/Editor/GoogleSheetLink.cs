using System.Text.RegularExpressions;

/// <summary>Turns the link copied from the browser into the link that downloads that tab as CSV.</summary>
public static class GoogleSheetLink
{
    // "/d/e/..." are "Publish to the web" links, which carry a different kind of ID.
    private static readonly Regex SheetId = new Regex(@"^https://docs\.google\.com/spreadsheets/(?:u/\d+/)?d/(?!e/)([\w-]+)");
    private static readonly Regex TabId = new Regex(@"[?#&]gid=(\d+)");

    public static bool TryGetCsvUrl(string link, out string csvUrl)
    {
        csvUrl = null;
        link = link?.Trim() ?? string.Empty;

        Match sheet = SheetId.Match(link);
        if (!sheet.Success) return false;

        csvUrl = $"https://docs.google.com/spreadsheets/d/{sheet.Groups[1].Value}/export?format=csv";

        // Without a gid Google exports the first tab.
        Match tab = TabId.Match(link);
        if (tab.Success) csvUrl += $"&gid={tab.Groups[1].Value}";

        return true;
    }
}
