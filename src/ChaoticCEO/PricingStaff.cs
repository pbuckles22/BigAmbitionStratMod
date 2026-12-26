using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public enum PricingStep
    {
        None = 0,
        Order = 1,
        Hire = 2,
        Bind = 3,
    }

    public sealed class PricingPerson
    {
        public PricingPerson(string id, float skill, bool candidate)
        {
            Id = id ?? "";
            Skill = skill;
            Candidate = candidate;
        }

        public string Id { get; }

        public float Skill { get; }

        public bool Candidate { get; }
    }

    public sealed class PricingPlanMark
    {
        public PricingPlanMark(string neighborhood, string managerId)
        {
            Neighborhood = neighborhood ?? "";
            ManagerId = managerId ?? "";
        }

        public string Neighborhood { get; }

        public string ManagerId { get; }
    }

    public sealed class PricingEmployee
    {
        public PricingEmployee(string id, bool candidate, bool pricing, string? street, int number)
        {
            Id = id ?? "";
            Candidate = candidate;
            Pricing = pricing;
            Street = street ?? "";
            Number = number;
        }

        public string Id { get; }

        public bool Candidate { get; }

        public bool Pricing { get; }

        public string Street { get; }

        public int Number { get; }
    }

    public sealed class PricingPick
    {
        public PricingPick(
            PricingStep step,
            string managerId,
            string neighborhood,
            string hiredLine,
            string boundLine,
            string priceCall,
            bool writesPrice)
        {
            Step = step;
            ManagerId = managerId ?? "";
            Neighborhood = neighborhood ?? "";
            HiredLine = hiredLine ?? "";
            BoundLine = boundLine ?? "";
            PriceCall = priceCall ?? "";
            WritesPrice = writesPrice;
        }

        public PricingStep Step { get; }

        public string ManagerId { get; }

        public string Neighborhood { get; }

        public string HiredLine { get; }

        public string BoundLine { get; }

        public string PriceCall { get; }

        public bool WritesPrice { get; }

        public static PricingPick None()
        {
            return new PricingPick(PricingStep.None, "", "", "", "", "", false);
        }
    }

    /// <summary>
    /// Story 10.5c. One Pricing Manager per district, max 7 citywide.
    /// Story 10.5-cash.1c: Stages 1–2 keep UseNativePricingManager false so
    /// FluidPricing owns peacetime; this path stays for optional Stage 3+.
    /// Plan create mirrors PricingManagersPlanList.AddPlan
    /// (.decompiled/.../PricingManagersPlanList.cs:63-76).
    /// Assign mirrors PricingManagerPlan.AssignEmployee
    /// (.decompiled/.../PricingManagerPlan.cs:57-63).
    /// District bind mirrors PricingManagerPlan.SetSupervisedNeighborhood
    /// (.decompiled/.../PricingManagerPlan.cs:72-81) and
    /// PricingManagerHelper.IsNeighborhoodSupervised
    /// (.decompiled/.../PricingManagerHelper.cs:144-154).
    /// The game manager runs at PricingManagerSettings.updateHour = 8
    /// and leaves manually priced items alone
    /// (PricingManagerPlan.ReapplyManagedPrices, lines 134-143).
    /// This decision does not write a price.
    /// </summary>
    public static class PricingStaff
    {
        private static readonly HashSet<string> Noted = new HashSet<string>(StringComparer.Ordinal);

        private static object? _save;

        // Stages 1–2 keep this off (10.5-cash.1c). Stage 3+ may flip it on.
        public static bool UseNativePricingManager { get; } = false;

        public const int CityCap = 7;

        public const int UpdateHour = 8;

        public const string Skill = "ba:skill_pricingmanager";

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string CreateCall = "UI.Smartphone.Apps.BizMan.PricingManagers.PricingManagersPlanList.AddPlan";

        public const string AssignCall = "Buildings.Office.Headquarters.PricingManagerPlan.AssignEmployee";

        public const string BindCall = "Buildings.Office.Headquarters.PricingManagerPlan.SetSupervisedNeighborhood";

        public const string PriceCall = "Buildings.Office.Headquarters.PricingManagerPlan.SetPrice";

        public static void Reset()
        {
            Noted.Clear();
            _save = null;
        }

        public static void ResetIfNewSave(object? save)
        {
            if (save == null || ReferenceEquals(_save, save))
            {
                return;
            }

            Noted.Clear();
            _save = save;
        }

        public static bool NoteOnce(string? key)
        {
            return Noted.Add(key ?? "");
        }

        public static string Workstation(IReadOnlyList<HrFixture>? fixtures)
        {
            var desks = Desks(fixtures);
            return desks.Count == 0 ? "" : desks[0];
        }

        public static List<string> Stations(IReadOnlyList<HrFixture>? fixtures)
        {
            return Desks(fixtures);
        }

        public static List<string> Desks(IReadOnlyList<HrFixture>? fixtures)
        {
            var ids = new List<string>();
            AddDesks(ids, fixtures, fixture => fixture.Skill == Skill);
            AddDesks(ids, fixtures, fixture => fixture.Assignable && fixture.Workstation);
            AddDesks(ids, fixtures, fixture => fixture.Workstation && IsDesk(fixture.Name));
            AddDesks(ids, fixtures, fixture => IsDesk(fixture.Name));
            AddDesks(ids, fixtures, fixture => fixture.Workstation);
            return ids;
        }

        public static List<string> Spare(IReadOnlyList<PricingEmployee?>? employees, string? hqStreet, int hqNumber)
        {
            var ids = new List<string>();
            if (employees == null)
            {
                return ids;
            }

            var street = hqStreet ?? "";
            foreach (var employee in employees)
            {
                if (!Hired(employee) || ids.Contains(employee!.Id))
                {
                    continue;
                }

                if (employee.Street == street && employee.Number == hqNumber && !HrStaff.UnassignedWorkplace(employee.Street, employee.Number))
                {
                    ids.Add(employee.Id);
                }
            }

            foreach (var employee in employees)
            {
                if (!Hired(employee) || ids.Contains(employee!.Id))
                {
                    continue;
                }

                if (HrStaff.UnassignedWorkplace(employee.Street, employee.Number))
                {
                    ids.Add(employee.Id);
                }
            }

            return ids;
        }

        public static PricingPick Decide(
            bool stageTwo,
            bool hqFitted,
            bool hrReady,
            string? hqAddress,
            IReadOnlyList<string>? districts,
            IReadOnlyList<PricingPlanMark>? plans,
            PricingPerson? person,
            int day,
            string? street,
            int number,
            bool useNativePricingManager = false)
        {
            if (!useNativePricingManager)
            {
                return PricingPick.None();
            }

            if (!stageTwo || !hqFitted || !hrReady || string.IsNullOrWhiteSpace(hqAddress))
            {
                return PricingPick.None();
            }

            var open = OpenDistricts(districts);
            if (open.Count == 0)
            {
                return PricingPick.None();
            }

            var supervised = Supervised(plans);
            var managers = Managers(plans);
            var unbound = UnboundPlan(plans);
            if (unbound != null)
            {
                var district = FirstFree(open, supervised);
                if (district.Length == 0)
                {
                    return PricingPick.None();
                }

                return Finish(PricingStep.Bind, unbound.ManagerId, district, 0f, day, street ?? "", number);
            }

            if (managers >= CityCap)
            {
                return PricingPick.None();
            }

            var next = FirstFree(open, supervised);
            if (next.Length == 0)
            {
                return PricingPick.None();
            }

            if (person == null || person.Id.Length == 0)
            {
                return new PricingPick(PricingStep.Order, "", next, "", "", "", false);
            }

            return Finish(PricingStep.Hire, person.Id, next, person.Skill, day, street ?? "", number);
        }

        public static string Hired(int day, string street, int number, string employee, float skill, string neighborhood)
        {
            return "pricing.hired version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " skill=" + skill.ToString("0.##", CultureInfo.InvariantCulture)
                + " neighborhood=" + (neighborhood ?? "")
                + " call=" + HireCall;
        }

        public static string Seated(int day, string street, int number, string employee, bool shift, string item = "")
        {
            var line = "pricing.seated version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " assign=" + AssignCall
                + " shift=" + (shift ? "1" : "0");
            if (!string.IsNullOrEmpty(item))
            {
                line += " item=" + item;
            }

            return line;
        }

        public static string Bound(int day, string street, int number, string employee, string neighborhood)
        {
            return "pricing.bound version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " employee=" + (employee ?? "")
                + " neighborhood=" + (neighborhood ?? "")
                + " create=" + CreateCall
                + " assign=" + AssignCall
                + " bind=" + BindCall
                + " manual=keep"
                + " hour=" + UpdateHour.ToString(CultureInfo.InvariantCulture);
        }

        public static string SeatMiss(int day, string street, int number, string employee, string reason)
        {
            return "pricing.missed version=" + LoadLog.Version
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

            var path = LoadLog.CeoLogPath(localAppData);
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

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        private static PricingPick Finish(
            PricingStep step,
            string managerId,
            string neighborhood,
            float skill,
            int day,
            string street,
            int number)
        {
            var hired = step == PricingStep.Hire
                ? Hired(day, street, number, managerId, skill, neighborhood)
                : "";
            return new PricingPick(
                step,
                managerId,
                neighborhood,
                hired,
                Bound(day, street, number, managerId, neighborhood),
                "",
                false);
        }

        private static List<string> OpenDistricts(IReadOnlyList<string>? districts)
        {
            var open = new List<string>();
            if (districts == null)
            {
                return open;
            }

            foreach (var district in districts)
            {
                if (string.IsNullOrWhiteSpace(district) || open.Contains(district))
                {
                    continue;
                }

                open.Add(district);
            }

            return open;
        }

        private static HashSet<string> Supervised(IReadOnlyList<PricingPlanMark>? plans)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (plans == null)
            {
                return set;
            }

            foreach (var plan in plans)
            {
                if (plan == null || plan.Neighborhood.Length == 0)
                {
                    continue;
                }

                set.Add(plan.Neighborhood);
            }

            return set;
        }

        private static int Managers(IReadOnlyList<PricingPlanMark>? plans)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (plans == null)
            {
                return 0;
            }

            foreach (var plan in plans)
            {
                if (plan == null || plan.ManagerId.Length == 0)
                {
                    continue;
                }

                ids.Add(plan.ManagerId);
            }

            return ids.Count;
        }

        private static PricingPlanMark? UnboundPlan(IReadOnlyList<PricingPlanMark>? plans)
        {
            if (plans == null)
            {
                return null;
            }

            foreach (var plan in plans)
            {
                if (plan != null && plan.ManagerId.Length > 0 && plan.Neighborhood.Length == 0)
                {
                    return plan;
                }
            }

            return null;
        }

        private static string FirstFree(List<string> open, HashSet<string> supervised)
        {
            foreach (var district in open)
            {
                if (!supervised.Contains(district))
                {
                    return district;
                }
            }

            return "";
        }

        private static bool Hired(PricingEmployee? employee)
        {
            return employee != null && !employee.Candidate && employee.Pricing && employee.Id.Length > 0;
        }

        private static void AddDesks(
            List<string> ids,
            IReadOnlyList<HrFixture>? fixtures,
            Func<HrFixture, bool> match)
        {
            if (fixtures == null)
            {
                return;
            }

            foreach (var fixture in fixtures)
            {
                if (fixture == null || fixture.Id.Length == 0 || ids.Contains(fixture.Id) || !match(fixture))
                {
                    continue;
                }

                ids.Add(fixture.Id);
            }
        }

        private static bool IsDesk(string? name)
        {
            var item = name ?? "";
            return item.IndexOf("officedesk", StringComparison.OrdinalIgnoreCase) >= 0
                || item.IndexOf("computer", StringComparison.OrdinalIgnoreCase) >= 0
                || item == "ba:itemname_desk";
        }
    }
}
