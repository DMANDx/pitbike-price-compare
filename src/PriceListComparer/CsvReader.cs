using System.Text;

namespace PriceListComparer;

internal static class CsvReader
{
    private const char Delimiter = ';';

    public static IReadOnlyList<CsvRow> Read(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Файл не найден: {Path.GetFullPath(path)}", path);

        var lines = File.ReadAllLines(path, Encoding.UTF8);
        var rows = new List<CsvRow>();

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (i == 0)
                line = line.TrimStart('\uFEFF');

            if (string.IsNullOrWhiteSpace(line))
                continue;

            rows.Add(new CsvRow(i + 1, ParseLine(line)));
        }

        return rows;
    }

    internal static IReadOnlyList<string> ParseLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == Delimiter)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }
}
