using System;
using System.Collections.Generic;
using System.Text;

/// <summary>Splits CSV text into rows of cells. Quoted cells may contain commas, quotes and line breaks.</summary>
public static class DialogueCsv
{
    public static List<List<string>> Parse(string csv)
    {
        csv = csv.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');

        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csv.Length; i++)
        {
            char c = csv[i];

            if (inQuotes)
            {
                if (c != '"')
                    cell.Append(c);
                else if (i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else
                    inQuotes = false;
            }
            else if (c == '"' && cell.Length == 0)
                inQuotes = true;
            else if (c == ',')
                EndCell();
            else if (c == '\n')
                EndRow();
            else
                cell.Append(c);
        }

        if (inQuotes)
            throw new FormatException($"Row {rows.Count + 1}: a quoted cell is never closed.");

        if (cell.Length > 0 || row.Count > 0)
            EndRow();

        return rows;

        void EndCell()
        {
            row.Add(cell.ToString());
            cell.Clear();
        }

        void EndRow()
        {
            EndCell();
            rows.Add(row);
            row = new List<string>();
        }
    }
}
