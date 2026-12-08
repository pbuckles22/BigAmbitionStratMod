using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class WalkCheck
    {
        public WalkCheck(bool ready, bool passed, int despawn, bool walkable, string? reason, string? line)
        {
            Ready = ready;
            Passed = passed;
            Despawn = despawn < 0 ? 0 : despawn;
            Walkable = walkable;
            Reason = reason ?? "";
            Line = line ?? "";
        }

        public bool Ready { get; }

        public bool Passed { get; }

        public int Despawn { get; }

        public bool Walkable { get; }

        public string Reason { get; }

        public string Line { get; }

        public static WalkCheck Hold(string reason)
        {
            return new WalkCheck(false, false, 0, false, reason, "");
        }
    }

    /// <summary>
    /// One morning of the one open store, then one frame-1 walk-in.
    /// A 20-day apartment stay is not this check.
    /// </summary>
    public static class StoreWalk
    {
        public static WalkCheck Morning(string? shelfLine, int openStores, int mornings)
        {
            if (mornings != 1)
            {
                return WalkCheck.Hold("not-one-morning");
            }

            if (openStores != 1)
            {
                return WalkCheck.Hold("not-one-store");
            }

            var shelf = shelfLine ?? "";
            if (!Stocked(shelf))
            {
                return WalkCheck.Hold("noshelf");
            }

            var line = "store.ready version=" + LoadLog.Version
                + " day=" + IntField(shelf, "day").ToString(CultureInfo.InvariantCulture)
                + " street=" + Field(shelf, "street")
                + " number=" + IntField(shelf, "number").ToString(CultureInfo.InvariantCulture)
                + " stores=1 mornings=1"
                + " item=" + Field(shelf, "item");
            return new WalkCheck(true, false, 0, false, "ready", line);
        }

        public static bool ShelvesWalkable(ShelfFloor? floor, IReadOnlyList<ShelfSpot>? seats)
        {
            if (floor == null || seats == null || seats.Count == 0)
            {
                return false;
            }

            for (var i = 0; i < seats.Count; i++)
            {
                var seat = seats[i];
                if (seat == null || !StorageShelf.Accessible(floor, seat, Others(seats, i)))
                {
                    return false;
                }
            }

            return true;
        }

        public static WalkCheck Spot(WalkCheck? morning, int frame, int staffBefore, int staffAfter, bool walkable)
        {
            if (morning == null || !morning.Ready)
            {
                return WalkCheck.Hold("not-ready");
            }

            if (frame != 1)
            {
                return WalkCheck.Hold("not-frame1");
            }

            var before = staffBefore < 0 ? 0 : staffBefore;
            var after = staffAfter < 0 ? 0 : staffAfter;
            if (before <= 0 && after <= 0)
            {
                return Miss(morning, 0, walkable, after, "unstaffed");
            }

            if (before <= 0)
            {
                before = after;
            }

            var despawn = before > after ? before - after : 0;
            if (despawn > 0)
            {
                return Miss(morning, despawn, walkable, after, "frame1-despawn");
            }

            if (!walkable)
            {
                return Miss(morning, 0, false, after, "blocked");
            }

            return new WalkCheck(true, true, 0, true, "checked", WalkLine(morning, "walkin.checked ", 0, true, after, ""));
        }

        public static string Open(
            string? localAppData,
            string? shelfLine,
            int openStores,
            int mornings,
            int frame,
            int staffBefore,
            int staffAfter,
            ShelfFloor? floor,
            IReadOnlyList<ShelfSpot>? seats)
        {
            var morning = Morning(shelfLine, openStores, mornings);
            var spot = Spot(morning, frame, staffBefore, staffAfter, ShelvesWalkable(floor, seats));
            var written = "";
            if (morning.Line.Length > 0)
            {
                written = Append(localAppData, morning.Line);
            }

            if (spot.Line.Length > 0)
            {
                var next = Append(localAppData, spot.Line);
                written = written.Length == 0 ? next : written + Environment.NewLine + next;
            }

            return written;
        }

        public static string Append(string? localAppData, string line)
        {
            if (line.Length == 0)
            {
                return "";
            }

            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }

        private static WalkCheck Miss(WalkCheck morning, int despawn, bool walkable, int staff, string reason)
        {
            return new WalkCheck(true, false, despawn, walkable, reason, WalkLine(morning, "walkin.missed ", despawn, walkable, staff, reason));
        }

        private static string WalkLine(WalkCheck morning, string name, int despawn, bool walkable, int staff, string reason)
        {
            var reasonField = reason.Length == 0 ? "" : " reason=" + reason;
            return name + "version=" + LoadLog.Version
                + " day=" + IntField(morning.Line, "day").ToString(CultureInfo.InvariantCulture)
                + " street=" + Field(morning.Line, "street")
                + " number=" + IntField(morning.Line, "number").ToString(CultureInfo.InvariantCulture)
                + " frame=1"
                + reasonField
                + " despawn=" + despawn.ToString(CultureInfo.InvariantCulture)
                + " walkable=" + (walkable ? "true" : "false")
                + " staff=" + staff.ToString(CultureInfo.InvariantCulture);
        }

        public static bool Notes(string? line)
        {
            return Stocked(line ?? "");
        }

        private static bool Stocked(string shelf)
        {
            var named = shelf.IndexOf("shelf.remote ", StringComparison.Ordinal) >= 0
                || shelf.IndexOf("shelf.box ", StringComparison.Ordinal) >= 0;
            return named && IntField(shelf, "displayCap") > 0;
        }

        private static List<ShelfSpot> Others(IReadOnlyList<ShelfSpot> seats, int skip)
        {
            var others = new List<ShelfSpot>(seats.Count);
            for (var i = 0; i < seats.Count; i++)
            {
                if (i != skip && seats[i] != null)
                {
                    others.Add(seats[i]);
                }
            }

            return others;
        }

        private static string Field(string line, string key)
        {
            var token = key + "=";
            var at = 0;
            while (at < line.Length)
            {
                var found = line.IndexOf(token, at, StringComparison.Ordinal);
                if (found < 0)
                {
                    return "";
                }

                if (found == 0 || line[found - 1] == ' ')
                {
                    var start = found + token.Length;
                    var end = line.IndexOf(' ', start);
                    return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
                }

                at = found + token.Length;
            }

            return "";
        }

        private static int IntField(string line, string key)
        {
            return int.TryParse(Field(line, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : 0;
        }
    }
}
