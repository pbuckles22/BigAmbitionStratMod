using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class DeskPick
    {
        public DeskPick(
            bool place,
            string demand,
            string employeeId,
            string deskId,
            string item,
            string street,
            int number,
            int price,
            string call,
            string reason)
        {
            Place = place;
            Demand = demand ?? "";
            EmployeeId = employeeId ?? "";
            DeskId = deskId ?? "";
            Item = item ?? "";
            Street = street ?? "";
            Number = number;
            Price = price;
            Call = call ?? "";
            Reason = reason ?? "";
        }

        public bool Place { get; }

        public string Demand { get; }

        public string EmployeeId { get; }

        public string DeskId { get; }

        public string Item { get; }

        public string Street { get; }

        public int Number { get; }

        public int Price { get; }

        public string Call { get; }

        public string Reason { get; }

        public static DeskPick None(string reason)
        {
            return new DeskPick(false, "", "", "", "", "", 0, 0, "", reason);
        }
    }

    public static class DeskDemand
    {
        public const string MonitorDemand = "ba:jobdemand_hascomputermonitor";

        public const string MousePadDemand = "ba:jobdemand_hasmousepad";

        public const string MonitorItem = "ba:itemname_computermonitor";

        public const string MousePadItem = "ba:itemname_mousepad";

        public const string PlaceCall =
            "ItemHelper.InitializeNewInstance+BuildingRegistration.AddItemInstanceToBuilding+GameManager.ChangeMoneySafe+ItemInstance.parentId+ItemInstance.stackedItems+BuildingRegistration.UpdateEmployeesAssignedWorkStationItems";

        public static string ItemFor(string? demand)
        {
            switch (demand)
            {
                case MonitorDemand:
                    return MonitorItem;
                case MousePadDemand:
                    return MousePadItem;
                case "ba:jobdemand_hasgraphictablet":
                    return "ba:itemname_graphictablet";
                case "ba:jobdemand_hasgraphictabletwithscreen":
                    return "ba:itemname_graphictabletwithscreen";
                case "ba:jobdemand_hasofficephone":
                    return "ba:itemname_officephone";
                case "ba:jobdemand_hasphone":
                    return "ba:itemname_classicphone";
                case "ba:jobdemand_hasprinter":
                    return "ba:itemname_printer";
                case "ba:jobdemand_hascalculator":
                    return "ba:itemname_calculator";
                case "ba:jobdemand_hasdeskglobe":
                    return "ba:itemname_deskglobe";
                case "ba:jobdemand_hasdeskcalendar":
                    return "ba:itemname_deskcalendar";
                default:
                    return "";
            }
        }

        public static bool IsDesk(string? demand)
        {
            return ItemFor(demand).Length > 0;
        }

        public static string WorkDesk(string? stationId, string? parentId)
        {
            var station = stationId ?? "";
            if (station.Length == 0)
            {
                return "";
            }

            var parent = parentId ?? "";
            return parent.Length == 0 ? station : parent;
        }

        public static bool Met(string? demand, IReadOnlyList<string>? onDesk)
        {
            var wanted = ItemFor(demand);
            if (wanted.Length == 0 || onDesk == null)
            {
                return false;
            }

            foreach (var item in onDesk)
            {
                if (item == wanted)
                {
                    return true;
                }
            }

            return false;
        }

        public static DeskPick Decide(
            string? demand,
            string? employeeId,
            string? deskId,
            IReadOnlyList<string>? onDesk,
            decimal cash,
            decimal price,
            string? street,
            int number,
            ApiNote? api)
        {
            var call = api == null ? "" : api.Call("desk place");
            var name = demand ?? "";
            var employee = employeeId ?? "";
            var desk = deskId ?? "";
            var wanted = ItemFor(name);
            if (wanted.Length == 0 || name.Length == 0 || employee.Length == 0 || call.Length == 0)
            {
                return DeskPick.None("blank");
            }

            if (desk.Length == 0)
            {
                return DeskPick.None("noseat");
            }

            if (Met(name, onDesk))
            {
                return DeskPick.None("placed");
            }

            if (string.IsNullOrEmpty(street) || number <= 0)
            {
                return DeskPick.None("address");
            }

            var cost = (int)decimal.Round(price, 0, System.MidpointRounding.AwayFromZero);
            if (cost <= 0)
            {
                return DeskPick.None("price");
            }

            if (cash < cost)
            {
                return DeskPick.None("cash");
            }

            return new DeskPick(true, name, employee, desk, wanted, street, number, cost, call, "place");
        }

        public static string Record(string localAppData, DeskPick? pick, int day)
        {
            if (pick == null || !pick.Place)
            {
                return "";
            }

            var line = "desk.placed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " employee=" + pick.EmployeeId
                + " demand=" + pick.Demand
                + " item=" + pick.Item
                + " desk=" + pick.DeskId
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " price=" + pick.Price.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordMet(string localAppData, DeskPick? pick, int day)
        {
            if (pick == null || pick.EmployeeId.Length == 0 || pick.Demand.Length == 0 || pick.DeskId.Length == 0)
            {
                return "";
            }

            var line = "desk.met version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " employee=" + pick.EmployeeId
                + " demand=" + pick.Demand
                + " item=" + pick.Item
                + " desk=" + pick.DeskId;
            return AppendOnce(localAppData, line);
        }

        public static string RecordDemand(string localAppData, int day, string? employeeId, string? demand, string? deskId)
        {
            var employee = employeeId ?? "";
            var name = demand ?? "";
            var desk = deskId ?? "";
            if (employee.Length == 0 || name.Length == 0)
            {
                return "";
            }

            var line = "desk.demand version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " employee=" + employee
                + " demand=" + name
                + " desk=" + desk;
            return AppendOnce(localAppData, line);
        }

        public static string RecordMiss(string localAppData, int day, string? employeeId, string? demand, string? reason)
        {
            var employee = employeeId ?? "";
            var name = demand ?? "";
            var why = reason ?? "";
            if (employee.Length == 0 || name.Length == 0 || why.Length == 0)
            {
                return "";
            }

            var line = "desk.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " employee=" + employee
                + " demand=" + name
                + " reason=" + why;
            return AppendOnce(localAppData, line);
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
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

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            return line;
        }
    }

    public sealed class DeskWatch
    {
        private int _day;

        public bool Due(int day)
        {
            return day > 0 && _day != day;
        }

        public void Mark(int day)
        {
            _day = day;
        }
    }
}
