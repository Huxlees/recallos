using System.Text;

namespace RecallOS.Api.Features;

public static class CsvData
{
    public static byte[] Bytes(IEnumerable<string[]> rows) => Encoding.UTF8.GetBytes(
        string.Join("\r\n", rows.Select(row => string.Join(',', row.Select(Encode)))) + "\r\n");

    public static List<string[]> Parse(string input)
    {
        var records = new List<string[]>();
        var columns = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        var quoteClosed = false;
        for (var index = 0; index < input.Length; index++)
        {
            var current = input[index];
            if (quoted)
            {
                if (current == '"' && index + 1 < input.Length && input[index + 1] == '"')
                {
                    cell.Append('"');
                    index++;
                }
                else if (current == '"')
                {
                    quoted = false;
                    quoteClosed = true;
                }
                else
                    cell.Append(current);
            }
            else if (current is ',' or '\n' or '\r')
            {
                EndCell();
                if (current != ',')
                {
                    EndRow();
                    if (current == '\r' && index + 1 < input.Length && input[index + 1] == '\n')
                        index++;
                }
            }
            else if (current == '"' && cell.Length == 0 && !quoteClosed)
                quoted = true;
            else if (current == '"' || quoteClosed)
                throw new FormatException("A quoted CSV value is malformed.");
            else
                cell.Append(current);
        }
        if (quoted)
            throw new FormatException("A quoted CSV value was not closed.");
        if (cell.Length > 0 || columns.Count > 0 || quoteClosed)
        {
            EndCell();
            EndRow();
        }
        return records;

        void EndCell()
        {
            columns.Add(cell.ToString());
            cell.Clear();
            quoteClosed = false;
        }

        void EndRow()
        {
            if (columns.Any(column => !string.IsNullOrWhiteSpace(column)))
                records.Add(columns.ToArray());
            columns.Clear();
        }
    }

    private static string Encode(string value)
    {
        if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' ||
            value.FirstOrDefault() is '\t' or '\r' or '\n')
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
