using System;
using System.Collections.Generic;
using System.Text;

namespace ChaoticCEO
{
    // 10.6a.4f. Hub names contain commas. Quote them on write, and repair a
    // live unquoted row by taking the warehouse as the text before ,ba:street_.
    public static class Csv
    {
        public static string Field(string? value)
        {
            var text = value ?? "";
            if (text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
            {
                return text;
            }

            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        public static string[] Split(string? line)
        {
            var cells = new List<string>();
            if (string.IsNullOrEmpty(line))
            {
                return cells.ToArray();
            }

            var current = new StringBuilder();
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                var ch = line[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            current.Append('"');
                            i++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else
                    {
                        current.Append(ch);
                    }

                    continue;
                }

                if (ch == '"')
                {
                    quoted = true;
                    continue;
                }

                if (ch == ',')
                {
                    cells.Add(current.ToString());
                    current.Clear();
                    continue;
                }

                current.Append(ch);
            }

            cells.Add(current.ToString());
            return cells.ToArray();
        }

        public static string[] Holds(string? line)
        {
            var cells = Split(line);
            if (cells.Length == 5)
            {
                return cells;
            }

            return Repair(line, 5);
        }

        public static string[] Stops(string? line)
        {
            var cells = Split(line);
            if (cells.Length == 5)
            {
                return cells;
            }

            return Repair(line, 5);
        }

        private static string[] Repair(string? line, int width)
        {
            if (string.IsNullOrEmpty(line))
            {
                return Array.Empty<string>();
            }

            var mark = line.IndexOf(",ba:street_", StringComparison.Ordinal);
            if (mark <= 0)
            {
                return Split(line);
            }

            var warehouse = line.Substring(0, mark);
            var rest = Split(line.Substring(mark + 1));
            var cells = new string[width];
            cells[0] = warehouse;
            for (var i = 0; i < rest.Length && i + 1 < width; i++)
            {
                cells[i + 1] = rest[i];
            }

            for (var i = 0; i < width; i++)
            {
                cells[i] ??= "";
            }

            return cells;
        }
    }
}
