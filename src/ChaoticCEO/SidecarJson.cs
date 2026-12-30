using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ChaoticCEO
{
    // Doctrine 07 retention defaults.
    public static class TraceRetention
    {
        public const int KeepDays = 7;
        public const int MaxPinned = 10;
        public const int OnsetPins = 3;

        // At day.rolled `today`, the seven completed days before it stay.
        public static List<int> Expired(IEnumerable<int> days, int today)
        {
            var gone = new List<int>();
            foreach (var day in days)
            {
                if (day < today - KeepDays)
                {
                    gone.Add(day);
                }
            }

            gone.Sort();
            return gone;
        }

        public static List<int> KeepPins(IEnumerable<int> days)
        {
            var all = new List<int>(new HashSet<int>(days));
            all.Sort();
            if (all.Count > MaxPinned)
            {
                all.RemoveRange(OnsetPins, all.Count - MaxPinned);
            }

            return all;
        }
    }

    public sealed class MoneyEval
    {
        public MoneyEval(decimal cash, decimal dailyCost, decimal pending, IReadOnlyList<LoanBalance>? loans)
        {
            Cash = cash;
            DailyCost = dailyCost;
            Pending = pending;
            Reserve = Money.Reserve(dailyCost, pending);
            Available = Money.Available(cash, dailyCost, pending);
            SpendRoom = Money.SpendRoom(cash, dailyCost, false, pending);
            LoanPayDay = ChaoticCEO.DailyCost.FromLoans(loans);
            foreach (var loan in loans ?? Array.Empty<LoanBalance>())
            {
                if (loan == null || loan.Remaining <= 0m)
                {
                    continue;
                }

                Debt += loan.Remaining;
                // Loan.dailyInterest is a fixed daily dollar charge (Helpers.LoanHelper.RunDaily).
                DailyInterest += loan.DailyInterest > 0 ? loan.DailyInterest : 0;
            }
        }

        public decimal Cash { get; }
        public decimal DailyCost { get; }
        public decimal Pending { get; }
        public decimal Reserve { get; }
        public decimal Available { get; }
        public decimal SpendRoom { get; }
        public decimal Debt { get; }
        public decimal DailyInterest { get; }
        public decimal LoanPayDay { get; }
    }

    // One flat JSON object. The mod ships without a JSON library.
    internal sealed class SidecarJson
    {
        private static readonly Regex Number = new Regex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?$", RegexOptions.CultureInvariant);
        private readonly StringBuilder _text;
        private bool _any;

        public SidecarJson(StringBuilder text)
        {
            _text = text;
            _text.Append('{');
        }

        public SidecarJson Text(string key, string? value)
        {
            Key(key);
            Quote(_text, value ?? "");
            return this;
        }

        public SidecarJson Int(string key, int value)
        {
            Key(key);
            _text.Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public SidecarJson Num(string key, decimal value)
        {
            Key(key);
            _text.Append(Format(value));
            return this;
        }

        // A logged value keeps its type when it is a plain number.
        public SidecarJson Auto(string key, string value)
        {
            if (!Number.IsMatch(value))
            {
                return Text(key, value);
            }

            Key(key);
            _text.Append(value);
            return this;
        }

        public SidecarJson Child(string key)
        {
            Key(key);
            return new SidecarJson(_text);
        }

        public void End()
        {
            _text.Append('}');
        }

        public void EndLine()
        {
            _text.Append("}\n");
        }

        public static string Format(decimal value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void Key(string key)
        {
            if (_any)
            {
                _text.Append(',');
            }

            _any = true;
            Quote(_text, key);
            _text.Append(':');
        }

        private static void Quote(StringBuilder text, string value)
        {
            text.Append('"');
            foreach (var c in value)
            {
                if (c == '"' || c == '\\')
                {
                    text.Append('\\').Append(c);
                }
                else if (c < ' ')
                {
                    text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    text.Append(c);
                }
            }

            text.Append('"');
        }
    }

    // key=value pairs whose values may hold spaces, in line order.
    internal sealed class LogFields
    {
        private static readonly Regex Mark = new Regex(@"(?:^| )([A-Za-z_]\w*)=", RegexOptions.CultureInvariant);
        private readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.Ordinal);

        public LogFields(string line)
        {
            var marks = Mark.Matches(line);
            for (var i = 0; i < marks.Count; i++)
            {
                var start = marks[i].Index + marks[i].Length;
                var end = i + 1 < marks.Count ? marks[i + 1].Index : line.Length;
                var key = marks[i].Groups[1].Value;
                var value = line.Substring(start, end - start).Trim();
                if (!_map.ContainsKey(key))
                {
                    Pairs.Add(new KeyValuePair<string, string>(key, value));
                }

                _map[key] = value;
            }
        }

        public List<KeyValuePair<string, string>> Pairs { get; } = new List<KeyValuePair<string, string>>();

        public string this[string key] => _map.TryGetValue(key, out var value) ? value : "";

        public string Or(string key, string fallback) => _map.TryGetValue(key, out var value) && value.Length > 0 ? value : fallback;

        public int Int(string key) => int.TryParse(this[key], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;

        public string Node => this["street"].Length > 0 ? this["street"] + " " + this["number"] : "";
    }
}
