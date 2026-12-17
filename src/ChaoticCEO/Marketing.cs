using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class MarketingStartPick
    {
        public MarketingStartPick(
            bool started,
            string street,
            int number,
            string type,
            decimal dailyCost,
            string call,
            string reason)
        {
            Started = started;
            Street = street ?? "";
            Number = number;
            Type = type ?? "";
            DailyCost = dailyCost;
            Call = call ?? "";
            Reason = reason ?? "";
        }

        public bool Started { get; }

        public string Street { get; }

        public int Number { get; }

        public string Type { get; }

        public decimal DailyCost { get; }

        public string Call { get; }

        public string Reason { get; }
    }

    public sealed class MarketingQuote
    {
        public MarketingQuote(string reason, decimal cost, decimal gain)
        {
            Reason = reason ?? "";
            Cost = cost;
            Gain = gain;
        }

        public string Reason { get; }

        public decimal Cost { get; }

        public decimal Gain { get; }
    }

    public sealed class MarketingStopPick
    {
        public MarketingStopPick(bool stopped, string street, int number, string call)
        {
            Stopped = stopped;
            Street = street ?? "";
            Number = number;
            Call = call ?? "";
        }

        public bool Stopped { get; }

        public string Street { get; }

        public int Number { get; }

        public string Call { get; }
    }

    public static class Marketing
    {
        public const decimal MarketingCover = 0.5m;

        public const string StarterType = "SmallInternet";

        public const decimal StarterCost = 100m;

        public const decimal StarterGain = 250m;

        public const string Allowed = "allowed";

        public static string Gate(bool open, bool staffed)
        {
            // 10.5-cash.6. Doctrine 01: G1 then G3. A closed door wins over an empty shift.
            if (!open)
            {
                return "g1";
            }

            if (!staffed)
            {
                return "g3";
            }

            return Allowed;
        }

        public static MarketingQuote Quote(bool open, bool staffed, bool alreadyActive)
        {
            var gate = Gate(open, staffed);
            if (gate != Allowed || alreadyActive)
            {
                return new MarketingQuote(alreadyActive && gate == Allowed ? "" : gate, 0m, 0m);
            }

            return new MarketingQuote(Allowed, StarterCost, StarterGain);
        }

        public static MarketingStartPick Consider(
            bool hasLoan,
            decimal dailyCost,
            decimal gain,
            bool alreadyActive,
            string? street,
            int number,
            string? type,
            ApiNote? api,
            bool open,
            bool staffed)
        {
            // A missing loan does not skip the gate. G1 then G3 still decide.
            _ = hasLoan;
            return Start(dailyCost, gain, alreadyActive, street, number, type, api, open, staffed);
        }

        public static MarketingStartPick Start(
            decimal dailyCost,
            decimal gain,
            bool alreadyActive,
            string? street,
            int number,
            string? type,
            ApiNote? api,
            bool open,
            bool staffed)
        {
            var call = api == null ? "" : api.Call("marketing start");
            var place = street ?? "";
            var kind = type ?? "";
            var gate = Gate(open, staffed);
            if (gate != Allowed)
            {
                return new MarketingStartPick(false, place, number, kind, 0m, "", gate);
            }

            if (alreadyActive
                || place.Length == 0
                || number <= 0
                || kind.Length == 0
                || dailyCost <= 0m
                || gain <= 0m
                || call.Length == 0
                || dailyCost >= gain * MarketingCover)
            {
                return NoneStart();
            }

            return new MarketingStartPick(true, place, number, kind, dailyCost, call, Allowed);
        }

        public static MarketingStopPick Stop(
            bool alreadyActive,
            string? street,
            int number,
            ApiNote? api)
        {
            var call = api == null ? "" : api.Call("marketing stop");
            var place = street ?? "";
            if (!alreadyActive || place.Length == 0 || number <= 0 || call.Length == 0)
            {
                return NoneStop();
            }

            return new MarketingStopPick(true, place, number, call);
        }

        public static string RecordStart(string localAppData, MarketingStartPick? pick, int day)
        {
            if (pick == null || !pick.Started)
            {
                return "";
            }

            var line = "marketing.started version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " type=" + pick.Type
                + " dailyCost=" + pick.DailyCost.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordStop(string localAppData, MarketingStopPick? pick, int day)
        {
            if (pick == null || !pick.Stopped)
            {
                return "";
            }

            var line = "marketing.stopped version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordHeld(string localAppData, MarketingStartPick? pick, int day)
        {
            if (pick == null || pick.Started || (pick.Reason != "g1" && pick.Reason != "g3"))
            {
                return "";
            }

            var line = "marketing.held version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " reason=" + pick.Reason;
            return AppendOnce(localAppData, line);
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in File.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + System.Environment.NewLine);
            return line;
        }

        private static MarketingStartPick NoneStart()
        {
            return new MarketingStartPick(false, "", 0, "", 0m, "", "");
        }

        private static MarketingStopPick NoneStop()
        {
            return new MarketingStopPick(false, "", 0, "");
        }
    }

    public sealed class MarketingWatch
    {
        private readonly HashSet<string> _heldKeys = new HashSet<string>();
        private object? _started;
        private object? _stopped;
        private object? _heldSave;

        public bool StartDue(object? save)
        {
            return save != null && !ReferenceEquals(_started, save);
        }

        public bool StopDue(object? save, bool ready)
        {
            return ready
                && save != null
                && ReferenceEquals(_started, save)
                && !ReferenceEquals(_stopped, save);
        }

        public void MarkStarted(object? save)
        {
            _started = save;
        }

        public void MarkStopped(object? save)
        {
            _stopped = save;
        }

        public bool HoldDue(object? save, string place, string reason)
        {
            if (save == null)
            {
                return false;
            }

            if (!ReferenceEquals(_heldSave, save))
            {
                return true;
            }

            return !_heldKeys.Contains(HoldKey(place, reason));
        }

        public void MarkHeld(object? save, string place, string reason)
        {
            if (!ReferenceEquals(_heldSave, save))
            {
                _heldKeys.Clear();
                _heldSave = save;
            }

            _heldKeys.Add(HoldKey(place, reason));
        }

        private static string HoldKey(string place, string reason)
        {
            return (place ?? "") + "|" + (reason ?? "");
        }

        public bool Active(object? save)
        {
            return save != null
                && ReferenceEquals(_started, save)
                && !ReferenceEquals(_stopped, save);
        }
    }
}
