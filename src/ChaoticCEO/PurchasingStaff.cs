using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    public enum PurchasingStep
    {
        None = 0,
        Order = 1,
        Hire = 2,
        Bind = 3,
    }

    public sealed class PurchasingPerson
    {
        public PurchasingPerson(string id, float skill, bool candidate, bool seated)
        {
            Id = id ?? "";
            Skill = skill;
            Candidate = candidate;
            Seated = seated;
        }

        public string Id { get; }

        public float Skill { get; }

        public bool Candidate { get; }

        public bool Seated { get; }
    }

    public sealed class PurchasingImporter
    {
        public PurchasingImporter(string street, int number, bool raw, IReadOnlyList<string>? families)
        {
            Street = street ?? "";
            Number = number;
            Raw = raw;
            Families = families ?? Array.Empty<string>();
        }

        public string Street { get; }

        public int Number { get; }

        public bool Raw { get; }

        public IReadOnlyList<string> Families { get; }
    }

    public sealed class PurchasingBind
    {
        public PurchasingBind(string street, int number, string employeeId)
        {
            Street = street ?? "";
            Number = number;
            EmployeeId = employeeId ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public string EmployeeId { get; }
    }

    public sealed class PurchasingPick
    {
        public PurchasingPick(
            PurchasingStep step,
            string employeeId,
            string importStreet,
            int importNumber,
            string family,
            string hiredLine,
            string boundLine,
            bool writesOrder)
        {
            Step = step;
            EmployeeId = employeeId ?? "";
            ImportStreet = importStreet ?? "";
            ImportNumber = importNumber;
            Family = family ?? "";
            HiredLine = hiredLine ?? "";
            BoundLine = boundLine ?? "";
            WritesOrder = writesOrder;
        }

        public PurchasingStep Step { get; }

        public string EmployeeId { get; }

        public string ImportStreet { get; }

        public int ImportNumber { get; }

        public string Family { get; }

        public string HiredLine { get; }

        public string BoundLine { get; }

        public bool WritesOrder { get; }

        public static PurchasingPick None()
        {
            return new PurchasingPick(PurchasingStep.None, "", "", 0, "", "", "", false);
        }
    }

    /// <summary>
    /// Story 10.5f.1. One Purchasing Agent per importer.
    /// Bind mirrors ImportManagerDialog.OnImportPartnershipSettingsSet
    /// (.decompiled/.../ImportManagerDialog.cs:100-108): new ImportPartnership
    /// with importAddress, employeeInstanceId, headquartersAddress, nextDeliveryDay.
    /// One PA binds one importer (PurchasingAgentsPlanList.cs:111).
    /// StartOrder stays 10.5f.3 for retail. Raw-material Pier 7 binds on 10.6a.3
    /// after the Jewelry factory is fitted.
    /// </summary>
    public static class PurchasingStaff
    {
        public const string Skill = "ba:skill_purchasingagent";

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string BindCall = "Entities.ImportPartnership";

        public const string ListCall = "Helpers.BuildingHelper.GetImportExportBuildingRegistrations";

        public const string PierStreet = "ba:street_pier";

        public const bool WritesOrder = false;

        public static string Family(IReadOnlyList<string>? businessTypes)
        {
            if (businessTypes == null)
            {
                return "";
            }

            foreach (var type in businessTypes)
            {
                var family = StoreFamily.For(type);
                if (family == "food" || family == "durables" || family == "specialty")
                {
                    return family;
                }
            }

            return "";
        }

        public static bool RetailReady(
            IReadOnlyList<PurchasingImporter>? importers,
            IReadOnlyList<PurchasingBind>? binds)
        {
            return NextImporter("", importers, binds, factoryFitted: false) == null;
        }

        public static bool HoldSteady(bool retailReady, bool unseated, bool factoryRawDue = false)
        {
            return retailReady && !unseated && !factoryRawDue;
        }

        public static bool FactoryRawReady(IReadOnlyList<PurchasingBind>? binds)
        {
            if (binds == null)
            {
                return false;
            }

            foreach (var bind in binds)
            {
                if (bind != null
                    && bind.Street == PierStreet
                    && bind.Number == FactoryFit.RawPier
                    && bind.EmployeeId.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool CatalogDue(int day, int cachedDay)
        {
            return day != cachedDay;
        }

        public static string Ready(int day, string street, int number, int bound)
        {
            return "pa.ready version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " bound=" + bound.ToString(CultureInfo.InvariantCulture);
        }

        public static bool ImporterBound(IReadOnlyList<PurchasingBind>? binds)
        {
            if (binds == null)
            {
                return false;
            }

            foreach (var bind in binds)
            {
                if (bind != null
                    && bind.Street.Length > 0
                    && bind.Number > 0
                    && bind.EmployeeId.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static PurchasingPick Decide(
            bool warehouseOwned,
            bool hqFitted,
            bool hrReady,
            string? hqAddress,
            string? family,
            IReadOnlyList<PurchasingImporter>? importers,
            IReadOnlyList<PurchasingBind>? binds,
            PurchasingPerson? person,
            int day,
            string? street,
            int number,
            bool factoryFitted = false)
        {
            if (!warehouseOwned || !hqFitted || !hrReady || string.IsNullOrWhiteSpace(hqAddress))
            {
                return PurchasingPick.None();
            }

            var next = NextImporter(family ?? "", importers, binds, factoryFitted);
            if (next == null)
            {
                return PurchasingPick.None();
            }

            var taken = Taken(binds);
            var usable = person != null
                && person.Id.Length > 0
                && !taken.Contains(person.Id);

            if (usable && person!.Seated && !person.Candidate)
            {
                return Finish(
                    PurchasingStep.Bind,
                    person.Id,
                    person.Skill,
                    next,
                    family ?? "",
                    day,
                    street ?? "",
                    number,
                    hqAddress ?? "");
            }

            if (usable)
            {
                return Finish(
                    PurchasingStep.Hire,
                    person!.Id,
                    person.Skill,
                    next,
                    family ?? "",
                    day,
                    street ?? "",
                    number,
                    hqAddress ?? "");
            }

            return new PurchasingPick(
                PurchasingStep.Order,
                "",
                next.Street,
                next.Number,
                family ?? "",
                "",
                "",
                false);
        }

        public static string Hired(
            int day,
            string street,
            int number,
            string employee,
            float skill,
            string importStreet,
            int importNumber)
        {
            return "pa.hired version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " importer=" + (importStreet ?? "") + " " + importNumber.ToString(CultureInfo.InvariantCulture)
                + " call=" + HireCall;
        }

        public static string Seated(
            int day,
            string street,
            int number,
            string employee,
            bool shift,
            string item = "")
        {
            var line = "pa.seated version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " shift=" + (shift ? "1" : "0");
            if (!string.IsNullOrEmpty(item))
            {
                line += " item=" + item;
            }

            return line;
        }

        public static string Bound(
            int day,
            string street,
            int number,
            string employee,
            string importStreet,
            int importNumber,
            string hqAddress)
        {
            return "importer.bound version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (importStreet ?? "")
                + " number=" + importNumber.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " hq=" + (hqAddress ?? "")
                + " call=" + BindCall;
        }

        public static string SeatMiss(int day, string street, int number, string employee, string reason)
        {
            return "pa.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " reason=" + (reason ?? "");
        }

        public static string Record(string? localAppData, string? line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return line ?? "";
            }

            if (string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            LoadLog.NoteOnce(LoadLog.CeoLogPath(localAppData), line);
            return line;
        }

        private static PurchasingPick Finish(
            PurchasingStep step,
            string employeeId,
            float skill,
            PurchasingImporter importer,
            string family,
            int day,
            string street,
            int number,
            string hqAddress)
        {
            var hired = step == PurchasingStep.Hire
                ? Hired(day, street, number, employeeId, skill, importer.Street, importer.Number)
                : "";
            var bound = step == PurchasingStep.Bind
                ? Bound(day, street, number, employeeId, importer.Street, importer.Number, hqAddress)
                : "";
            return new PurchasingPick(
                step,
                employeeId,
                importer.Street,
                importer.Number,
                family,
                hired,
                bound,
                false);
        }

        private static PurchasingImporter? NextImporter(
            string family,
            IReadOnlyList<PurchasingImporter>? importers,
            IReadOnlyList<PurchasingBind>? binds,
            bool factoryFitted)
        {
            var open = OpenBind(binds);
            if (open != null)
            {
                var match = Find(importers, open.Street, open.Number);
                if (match != null && (!match.Raw || factoryFitted))
                {
                    return match;
                }

                return new PurchasingImporter(open.Street, open.Number, false, Array.Empty<string>());
            }

            var bound = BoundKeys(binds);
            PurchasingImporter? familyHit = null;
            PurchasingImporter? retailHit = null;
            if (importers == null)
            {
                return null;
            }

            foreach (var importer in importers)
            {
                if (importer == null
                    || importer.Raw
                    || importer.Street.Length == 0
                    || importer.Number <= 0
                    || bound.Contains(Key(importer.Street, importer.Number)))
                {
                    continue;
                }

                if (retailHit == null || importer.Number < retailHit.Number)
                {
                    retailHit = importer;
                }

                if (family.Length > 0 && HasFamily(importer, family)
                    && (familyHit == null || importer.Number < familyHit.Number))
                {
                    familyHit = importer;
                }
            }

            var retail = familyHit ?? retailHit;
            if (retail != null)
            {
                return retail;
            }

            if (!factoryFitted)
            {
                return null;
            }

            return NextRaw(importers, binds);
        }

        private static PurchasingImporter? NextRaw(
            IReadOnlyList<PurchasingImporter>? importers,
            IReadOnlyList<PurchasingBind>? binds)
        {
            if (importers == null || FactoryRawReady(binds))
            {
                return null;
            }

            foreach (var importer in importers)
            {
                if (importer != null
                    && importer.Raw
                    && importer.Street == PierStreet
                    && importer.Number == FactoryFit.RawPier)
                {
                    return importer;
                }
            }

            return new PurchasingImporter(PierStreet, FactoryFit.RawPier, true, Array.Empty<string>());
        }

        private static PurchasingBind? OpenBind(IReadOnlyList<PurchasingBind>? binds)
        {
            if (binds == null)
            {
                return null;
            }

            foreach (var bind in binds)
            {
                if (bind != null
                    && bind.Street.Length > 0
                    && bind.Number > 0
                    && bind.EmployeeId.Length == 0)
                {
                    return bind;
                }
            }

            return null;
        }

        private static HashSet<string> Taken(IReadOnlyList<PurchasingBind>? binds)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (binds == null)
            {
                return ids;
            }

            foreach (var bind in binds)
            {
                if (bind != null && bind.EmployeeId.Length > 0)
                {
                    ids.Add(bind.EmployeeId);
                }
            }

            return ids;
        }

        private static HashSet<string> BoundKeys(IReadOnlyList<PurchasingBind>? binds)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            if (binds == null)
            {
                return keys;
            }

            foreach (var bind in binds)
            {
                if (bind != null && bind.Street.Length > 0 && bind.Number > 0)
                {
                    keys.Add(Key(bind.Street, bind.Number));
                }
            }

            return keys;
        }

        private static PurchasingImporter? Find(
            IReadOnlyList<PurchasingImporter>? importers,
            string street,
            int number)
        {
            if (importers == null)
            {
                return null;
            }

            foreach (var importer in importers)
            {
                if (importer != null && importer.Street == street && importer.Number == number)
                {
                    return importer;
                }
            }

            return null;
        }

        private static bool HasFamily(PurchasingImporter importer, string family)
        {
            foreach (var item in importer.Families)
            {
                if (item == family)
                {
                    return true;
                }
            }

            return false;
        }

        private static string Key(string street, int number)
        {
            return street + " " + number.ToString(CultureInfo.InvariantCulture);
        }
    }
}
