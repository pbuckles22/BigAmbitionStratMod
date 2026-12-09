using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    public sealed class RedoButton
    {
        public RedoButton(string destination, string from, string to, string family, string call)
        {
            Destination = destination ?? "";
            From = from ?? "";
            To = to ?? "";
            Family = family ?? "";
            Call = call ?? "";
        }

        public string Label
        {
            get { return "Redo"; }
        }

        public string Destination { get; }

        public string From { get; }

        public string To { get; }

        public string Family { get; }

        public string Call { get; }
    }

    public static class RedoPress
    {
        public static IReadOnlyList<string> Controls(bool armed)
        {
            if (armed)
            {
                return new[] { "Confirm", "Cancel" };
            }

            return new[] { "Redo" };
        }

        public static IReadOnlyList<RedoButton> Buttons(ApiNote? api, CityBoard? board)
        {
            var buttons = new List<RedoButton>();
            var move = board == null ? null : board.Review.Move;
            if (api == null || api.Delivery.Length == 0 || move == null || move.Destination.Length == 0)
            {
                return buttons;
            }

            buttons.Add(new RedoButton(move.Destination, move.From, move.To, move.Family, api.Delivery));
            return buttons;
        }

        public static StoreDelivery Press(
            string localAppData,
            ApiNote? api,
            CityBoard? board,
            string? destination,
            bool confirmed,
            Action<string, string, string, string, string>? bridge = null)
        {
            var redone = Delivery.Confirm(
                api,
                board == null ? null : board.Review,
                destination,
                confirmed);
            if (!redone.Moved)
            {
                return redone;
            }

            if (bridge != null)
            {
                bridge(redone.Call, redone.Destination, redone.From, redone.To, redone.Family);
                Delivery.Record(localAppData ?? "", redone);
                return redone;
            }

            if (RedoBridge.Live(redone) || !RedoBridge.HasSave())
            {
                Delivery.Record(localAppData ?? "", redone);
                return redone;
            }

            RedoBridge.NoteMiss(localAppData ?? "", redone, "noplan");
            return redone;
        }
    }

    public sealed class DeskStop
    {
        public DeskStop(string street, int number)
        {
            Street = street ?? "";
            Number = number;
        }

        public string Street { get; }

        public int Number { get; }
    }

    public static class RedoDesk
    {
        public static int Warehouse(IReadOnlyList<string>? warehouses, string? name)
        {
            if (warehouses == null || string.IsNullOrEmpty(name))
            {
                return -1;
            }

            var found = -1;
            for (var plan = 0; plan < warehouses.Count; plan++)
            {
                if (warehouses[plan] == name)
                {
                    found = plan;
                }
            }

            return found;
        }

        public static string Attach(bool warehouseFound, int planIndex)
        {
            if (planIndex >= 0)
            {
                return "add";
            }

            if (warehouseFound)
            {
                return "create";
            }

            return "miss";
        }

        public static bool Pick(
            IReadOnlyList<string>? warehouses,
            IReadOnlyList<IReadOnlyList<DeskStop>>? stops,
            string? from,
            string? to,
            string? street,
            int number,
            out int source,
            out int target,
            out int stop)
        {
            source = -1;
            target = -1;
            stop = -1;
            if (warehouses == null || stops == null || number <= 0 || string.IsNullOrEmpty(street) || string.IsNullOrEmpty(to))
            {
                return false;
            }

            var count = warehouses.Count < stops.Count ? warehouses.Count : stops.Count;
            for (var plan = 0; plan < count; plan++)
            {
                if (warehouses[plan] == to)
                {
                    target = plan;
                }

                var rows = stops[plan];
                if (rows == null)
                {
                    continue;
                }

                for (var index = 0; index < rows.Count; index++)
                {
                    var row = rows[index];
                    if (row == null || row.Street != street || row.Number != number)
                    {
                        continue;
                    }

                    if (warehouses[plan] == from || source < 0)
                    {
                        source = plan;
                        stop = index;
                    }
                }
            }

            if (source < 0 || target < 0 || stop < 0)
            {
                source = -1;
                target = -1;
                stop = -1;
                return false;
            }

            return true;
        }
    }
}
