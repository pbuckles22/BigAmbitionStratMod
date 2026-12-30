using System.Collections.Generic;
using BigAmbitions.Items;
using Controllers;
using Entities;
using Helpers;
using UnityEngine;

namespace ChaoticCEO
{
    public static class CashierBridge
    {
        private static CashRegisterController[]? _registers;
        private static string _registersScene = "";
        private static int _registersGen;

        public static int StationBody(BuildingRegistration registration)
        {
            try
            {
                var station = Station(registration);
                return station != null && Body(station) != null ? 1 : 0;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.StationBody.1", "");
                return 0;
            }
        }

        public static bool HasCashier(BuildingRegistration registration)
        {
            if (registration == null)
            {
                return false;
            }

            try
            {
                var station = Station(registration);
                return station != null
                    && station.employeeInstance != null
                    && !string.IsNullOrEmpty(station.employeeInstance.id);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.HasCashier.1", "");
                return false;
            }
        }

        public static bool HasRegister(BuildingRegistration registration)
        {
            if (registration?.itemInstances == null)
            {
                return false;
            }

            foreach (var item in registration.itemInstances.Values)
            {
                if (item?.itemName != null
                    && item.itemName.IndexOf("cashregister", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static void Departure(
            BuildingRegistration registration,
            out bool resigned,
            out bool retired,
            out bool poached)
        {
            resigned = false;
            retired = false;
            poached = false;
            if (registration?.Address == null)
            {
                return;
            }

            try
            {
                var retiredList = RetiredEmployees();
                if (retiredList != null)
                {
                    foreach (EmployeeInstance employee in retiredList)
                    {
                        if (employee != null && SameAddress(employee.assignedAddress, registration))
                        {
                            retired = true;
                            break;
                        }
                    }
                }

                var resignedList = EmployeeHelper.ResignedEmployeesAndLastRegistrationAssigned;
                if (resignedList != null)
                {
                    foreach (var row in resignedList)
                    {
                        var last = row.Item2;
                        if (last != null
                            && last.StreetName == registration.StreetName
                            && last.StreetNumber == registration.StreetNumber)
                        {
                            resigned = true;
                            break;
                        }
                    }
                }

                var poachedList = registration.poachedEmployees;
                poached = poachedList != null && poachedList.Count > 0;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.Departure.1", "");
                resigned = false;
                retired = false;
                poached = false;
            }
        }

        public static bool Fill(BuildingRegistration registration, CashierPick? pick, out string reason)
        {
            reason = "";
            if (registration == null || pick == null || !pick.Hired)
            {
                reason = "empty";
                return false;
            }

            try
            {
                var existing = RegisterEmployee(registration);
                if (existing != null && FlagshipOpenBridge.IsFlagship(registration))
                {
                    // The flagship crew planner owns these shifts.
                    return true;
                }

                var station = Station(registration);
                if (existing != null && station == null)
                {
                    if (!FlagshipOpen.RemoteFillWritesToday(TodayRegisterStaffed(registration), true))
                    {
                        return true;
                    }

                    var remotePick = pick;
                    return LiveRemote(registration, remotePick, out reason, out _, out _);
                }

                if (existing != null && station != null)
                {
                    if (station.employeeInstance != null
                        && !string.IsNullOrEmpty(station.employeeInstance.id))
                    {
                        return true;
                    }

                    return AssignExisting(station, existing, out reason);
                }

                if (station != null)
                {
                    return Live(registration, pick, out reason);
                }

                return ScheduleOnItem(registration, pick, out reason);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.Fill.1", "");
                reason = "exception";
                return false;
            }
        }

        public static bool Live(BuildingRegistration registration, CashierPick? pick, out string reason)
        {
            reason = "";
            if (registration == null || pick == null || !pick.Hired)
            {
                reason = "empty";
                return false;
            }

            try
            {
                var station = Station(registration);
                if (station == null)
                {
                    reason = "nostation";
                    return false;
                }

                if (!Cashier.StationReady(
                        station.ItemInstance != null,
                        station.BuildingContext != null,
                        Started(station)))
                {
                    reason = "notstarted";
                    return false;
                }

                EnsureEmployeeType(station);

                if (station.employeeInstance != null && station.employee != null)
                {
                    return true;
                }

                EmployeeInstance? hired = station.employeeInstance;
                if (hired == null)
                {
                    if (HeadcountBridge.Blocks(Cashier.Skill))
                    {
                        hired = HeadcountBridge.Find(Cashier.Skill);
                        if (hired == null)
                        {
                            reason = "over";
                            return false;
                        }
                    }
                    else if (!TakeFee(registration, Cashier.Skill, "register", ref hired, out reason))
                    {
                        return false;
                    }
                }

                if (hired == null)
                {
                    reason = "noemployee";
                    return false;
                }

                if (hired.characterData != null && string.IsNullOrEmpty(hired.characterData.name))
                {
                    hired.characterData.name = Cashier.RoleName;
                }

                Schedule(registration, station, hired);
                var person = Body(station) ?? Spawn(station);
                if (person == null)
                {
                    reason = "nocharacter";
                    return false;
                }

                if (hired.characterData != null && person.appearanceSetter != null)
                {
                    person.appearanceSetter.SetAppearance(hired.characterData);
                }

                EnsureBodyType(person, station);
                station.AssignEmployee(person, hired);
                return station.employeeInstance != null;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.Live.1", "");
                reason = "exception";
                return false;
            }
        }

        public static bool Scheduled(BuildingRegistration registration)
        {
            if (registration == null)
            {
                return false;
            }

            try
            {
                var read = ReadSchedule(registration);
                var pick = new CashierPick(
                    true,
                    Cashier.RoleName,
                    Cashier.Skill,
                    Cashier.GiftType,
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    "hire",
                    "cashier");
                var plan = RemoteCashier.Decide(false, pick, read.Registers, read.OpenDays, read.Posted, read.LiveIds);
                return plan.Applied && !plan.Hire && plan.EmployeeId.Length > 0;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.Scheduled.1", "");
                return false;
            }
        }

        public static bool LiveRemote(
            BuildingRegistration registration,
            CashierPick? pick,
            out string reason,
            out RemoteCashierPlan? plan,
            out string employeeId)
        {
            reason = "";
            plan = null;
            employeeId = "";
            if (registration == null || pick == null || !pick.Hired)
            {
                reason = "empty";
                return false;
            }

            try
            {
                var read = ReadSchedule(registration);
                plan = RemoteCashier.Decide(false, pick, read.Registers, read.OpenDays, read.Posted, read.LiveIds);
                if (!plan.Applied)
                {
                    reason = plan.Reason;
                    return false;
                }

                if (FlagshipOpenBridge.IsFlagship(registration)
                    && !plan.Hire
                    && UsableRosterCashier(FindEmployee(plan.EmployeeId)))
                {
                    // Keep the two-shift crew; WriteOpenDays would collapse it to one seat.
                    employeeId = plan.EmployeeId;
                    return true;
                }

                Purge(registration, plan);
                var hired = Resolve(registration, plan, out reason);
                if (hired == null || string.IsNullOrEmpty(hired.id))
                {
                    if (reason.Length == 0)
                    {
                        reason = "noemployee";
                    }

                    return false;
                }

                employeeId = hired.id;
                WriteOpenDays(registration, plan, hired);
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.LiveRemote.1", "");
                reason = "exception";
                return false;
            }
        }


        private static CashRegisterController? Station(BuildingRegistration registration)
        {
            if (registration?.Address == null)
            {
                return null;
            }

            var inside = StarterBridge.Inside(
                new BuildingRent(
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    true,
                    ""));
            if (!Cashier.NeedRegisterFind(inside))
            {
                return null;
            }

            CashRegisterController? match = null;
            CashRegisterController? only = null;
            var count = 0;
            foreach (var station in CachedRegisters())
            {
                if (station == null || !station.gameObject.activeInHierarchy)
                {
                    continue;
                }

                count++;
                only = station;
                var owned = station.BuildingContext?.Registration;
                if (owned?.Address == null)
                {
                    continue;
                }

                if (owned.Address.streetName == registration.Address.streetName
                    && owned.Address.streetNumber == registration.Address.streetNumber)
                {
                    match = station;
                }
            }

            if (match != null)
            {
                return match;
            }

            return count == 1 ? only : null;
        }

        private static CashRegisterController[] CachedRegisters()
        {
            var scene = TimeAdvanceBridge.LiveScene();
            var populated = _registers != null && _registers.Length > 0;
            if (_registers != null
                && _registersGen == SceneCache.Generation
                && SceneCache.HoldFind(populated, _registersScene, scene))
            {
                return _registers;
            }

            using (PerfProbe.Measure(TimingPhase.SceneScan))
            {
                TickWork.NoteSceneFind();
                _registers = Object.FindObjectsOfType<CashRegisterController>();
            }

            _registersScene = scene;
            _registersGen = SceneCache.Generation;
            SceneCache.Remember(scene, _registers != null && _registers.Length > 0);
            return _registers ?? System.Array.Empty<CashRegisterController>();
        }

        private static void EnsureEmployeeType(CashRegisterController station)
        {
            if (Started(station))
            {
                return;
            }

            var set = typeof(CashRegisterController).GetMethod(
                "SetEmployeeType",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            set?.Invoke(station, null);
            if (Started(station))
            {
                return;
            }

            var field = typeof(EmployeeStationController).GetField(
                "employeeType",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (field == null)
            {
                return;
            }

            var customer = station.BuildingContext?.BusinessType?.customerType.ToString();
            var name = Cashier.RegisterType(customer);
            var type = System.Type.GetType(name)
                ?? typeof(SelfServiceEmployee).Assembly.GetType(name)
                ?? typeof(SelfServiceEmployee);
            field.SetValue(station, type);
        }

        private static void EnsureBodyType(ThirdPersonCharacter person, CashRegisterController station)
        {
            var customer = station.BuildingContext?.BusinessType?.customerType.ToString();
            var name = Cashier.RegisterType(customer);
            if (person.GetComponent(name) != null)
            {
                return;
            }

            var type = System.Type.GetType(name)
                ?? typeof(SelfServiceEmployee).Assembly.GetType(name)
                ?? typeof(SelfServiceEmployee);
            person.gameObject.AddComponent(type);
        }

        private static bool Started(EmployeeStationController station)
        {
            var field = typeof(EmployeeStationController).GetField(
                "employeeType",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return field == null || field.GetValue(station) != null;
        }

        private static void Schedule(
            BuildingRegistration registration,
            EmployeeStationController station,
            EmployeeInstance employee)
        {
            if (registration.scheduleDays == null
                || station.ItemInstance == null
                || string.IsNullOrEmpty(station.ItemInstance.id)
                || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            employee.assignedAddress = registration.Address;
            WriteShifts(registration, station.ItemInstance.id, employee);
        }

        private static void WriteShifts(
            BuildingRegistration registration,
            string itemId,
            EmployeeInstance employee)
        {
            if (registration.scheduleDays == null
                || string.IsNullOrEmpty(itemId)
                || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            employee.assignedAddress = registration.Address;
            foreach (var day in registration.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                var listed = false;
                foreach (var shift in day.workShifts)
                {
                    if (shift != null
                        && shift.itemInstanceId == itemId
                        && shift.employeeId == employee.id)
                    {
                        listed = true;
                        break;
                    }
                }

                if (listed)
                {
                    continue;
                }

                day.AddWorkShift(new WorkShift
                {
                    startingHour = 8,
                    endingHour = 16,
                    employeeId = employee.id,
                    itemInstanceId = itemId,
                    type = WorkShiftType.Default,
                });
            }

            employee.UpdateWeeklyHoursAndDays(registration.scheduleDays);
            employee.UpdateAssignedWorkStationItems();
        }

        private static ThirdPersonCharacter? Spawn(Component station)
        {
            var person = PrefabHelper.CreatePrefab<ThirdPersonCharacter>(StoreOps.SpawnPrefab, station.transform);
            if (person == null)
            {
                return null;
            }

            person.gameObject.SetActive(true);
            return person;
        }

        private static ThirdPersonCharacter? Body(Component station)
        {
            return station.GetComponentInChildren<ThirdPersonCharacter>(true);
        }

        private static bool ScheduleOnItem(BuildingRegistration registration, CashierPick pick, out string reason)
        {
            reason = "";
            var item = RegisterItem(registration);
            if (item == null || string.IsNullOrEmpty(item.id))
            {
                reason = "nostation";
                return false;
            }

            EmployeeInstance? hired = null;
            if (HeadcountBridge.Blocks(Cashier.Skill))
            {
                hired = HeadcountBridge.Find(Cashier.Skill);
                if (hired == null)
                {
                    reason = "over";
                    return false;
                }
            }
            else if (!TakeFee(registration, Cashier.Skill, "register", ref hired, out reason))
            {
                return false;
            }

            if (hired == null)
            {
                reason = "noemployee";
                return false;
            }

            if (hired.characterData != null && string.IsNullOrEmpty(hired.characterData.name))
            {
                hired.characterData.name = Cashier.RoleName;
            }

            WriteShifts(registration, item.id, hired);
            _ = pick;
            return !string.IsNullOrEmpty(hired.id);
        }

        private static bool AssignExisting(
            CashRegisterController station,
            EmployeeInstance employee,
            out string reason)
        {
            reason = "";
            if (!Cashier.StationReady(
                    station.ItemInstance != null,
                    station.BuildingContext != null,
                    Started(station)))
            {
                reason = "notstarted";
                return false;
            }

            EnsureEmployeeType(station);

            var person = Body(station) ?? Spawn(station);
            if (person == null)
            {
                reason = "nocharacter";
                return false;
            }

            if (employee.characterData != null && person.appearanceSetter != null)
            {
                person.appearanceSetter.SetAppearance(employee.characterData);
            }

            EnsureBodyType(person, station);
            station.AssignEmployee(person, employee);
            return station.employeeInstance != null;
        }

        private static EmployeeInstance? RegisterEmployee(BuildingRegistration registration)
        {
            if (registration?.scheduleDays == null)
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current?.EmployeeInstances == null)
            {
                return null;
            }

            foreach (var day in registration.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null
                        || string.IsNullOrEmpty(shift.employeeId)
                        || shift.type == WorkShiftType.Cleaning)
                    {
                        continue;
                    }

                    foreach (var employee in current.EmployeeInstances)
                    {
                        if (employee != null
                            && employee.id == shift.employeeId
                            && !employee.poached
                            && Cashier.ExistingShiftIsCashier(
                                shift.type == WorkShiftType.Cleaning,
                                HasCashierSkill(employee)))
                        {
                            return employee;
                        }
                    }
                }
            }

            return null;
        }

        private static ItemInstance? RegisterItem(BuildingRegistration registration)
        {
            if (registration?.itemInstances == null)
            {
                return null;
            }

            foreach (var item in registration.itemInstances.Values)
            {
                if (item?.itemName != null
                    && item.itemName.IndexOf("cashregister", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return item;
                }
            }

            return null;
        }

        private static System.Collections.IEnumerable? RetiredEmployees()
        {
            var field = typeof(EmployeeHelper).GetField(
                "RetiredEmployees",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            return field == null ? null : field.GetValue(null) as System.Collections.IEnumerable;
        }

        private sealed class ScheduleRead
        {
            public ScheduleRead(
                List<ServiceRegister> registers,
                List<bool> openDays,
                List<PostedShift> posted,
                List<string> liveIds,
                HashSet<string> knownItems)
            {
                Registers = registers;
                OpenDays = openDays;
                Posted = posted;
                LiveIds = liveIds;
                KnownItems = knownItems;
            }

            public List<ServiceRegister> Registers { get; }

            public List<bool> OpenDays { get; }

            public List<PostedShift> Posted { get; }

            public List<string> LiveIds { get; }

            public HashSet<string> KnownItems { get; }
        }

        private static ScheduleRead ReadSchedule(BuildingRegistration registration)
        {
            var registers = new List<ServiceRegister>();
            var known = new HashSet<string>(System.StringComparer.Ordinal);
            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (var item in RegisterItems(registration))
            {
                if (item == null || string.IsNullOrEmpty(item.id) || !known.Add(item.id))
                {
                    continue;
                }

                if (ServesCustomers(item) && seen.Add(item.id))
                {
                    registers.Add(new ServiceRegister(item.id, Cashier.Skill));
                }
            }

            var openDays = new List<bool>();
            var posted = new List<PostedShift>();
            var service = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (var register in registers)
            {
                service.Add(register.Id);
            }

            if (registration.scheduleDays != null)
            {
                for (var day = 0; day < registration.scheduleDays.Count; day++)
                {
                    var row = registration.scheduleDays[day];
                    openDays.Add(row != null && row.isOpen);
                    if (row?.workShifts == null)
                    {
                        continue;
                    }

                    foreach (var shift in row.workShifts)
                    {
                        if (shift == null || string.IsNullOrEmpty(shift.itemInstanceId))
                        {
                            continue;
                        }

                        var onRegister = service.Contains(shift.itemInstanceId);
                        var orphan = !onRegister
                            && shift.type == WorkShiftType.Default
                            && !known.Contains(shift.itemInstanceId);
                        if (!onRegister && !orphan)
                        {
                            continue;
                        }

                        posted.Add(new PostedShift(day, shift.employeeId, shift.itemInstanceId, orphan));
                    }
                }
            }

            return new ScheduleRead(registers, openDays, posted, LiveEmployees(registration), known);
        }

        private static List<ItemInstance> RegisterItems(BuildingRegistration registration)
        {
            var items = new List<ItemInstance>();
            if (registration.itemInstances != null)
            {
                foreach (var item in registration.itemInstances.Values)
                {
                    if (item != null)
                    {
                        items.Add(item);
                    }
                }
            }

            var assignable = new List<ItemInstance>();
            registration.GetAssignableItems(assignable);
            items.AddRange(assignable);
            return items;
        }

        private static bool ServesCustomers(ItemInstance item)
        {
            var skills = item.ItemCached != null ? item.ItemCached.suitableSkills : null;
            if (skills == null && !string.IsNullOrEmpty(item.itemName))
            {
                var named = ItemsGetter.GetByName(item.itemName);
                skills = named == null ? null : named.suitableSkills;
            }

            if (skills == null)
            {
                return item.itemName != null
                    && item.itemName.IndexOf("cashregister", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }

            foreach (var skill in skills)
            {
                if (skill == Cashier.Skill)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<string> LiveEmployees(BuildingRegistration registration)
        {
            var ids = new List<string>();
            var current = SaveGameManager.Current;
            if (current?.EmployeeInstances == null)
            {
                return ids;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee != null
                    && !string.IsNullOrEmpty(employee.id)
                    && !employee.poached
                    && SameAddress(employee.assignedAddress, registration))
                {
                    ids.Add(employee.id);
                }
            }

            return ids;
        }

        private static void Purge(BuildingRegistration registration, RemoteCashierPlan plan)
        {
            if (registration.scheduleDays == null || plan.Stale.Count == 0)
            {
                return;
            }

            for (var day = 0; day < registration.scheduleDays.Count; day++)
            {
                var row = registration.scheduleDays[day];
                if (row?.workShifts == null)
                {
                    continue;
                }

                var drop = new List<WorkShift>();
                foreach (var shift in row.workShifts)
                {
                    if (shift != null && Matches(plan.Stale, day, shift))
                    {
                        drop.Add(shift);
                    }
                }

                foreach (var shift in drop)
                {
                    row.RemoveWorkShift(shift);
                }
            }
        }

        private static bool Matches(IReadOnlyList<PostedShift> stale, int day, WorkShift shift)
        {
            foreach (var row in stale)
            {
                if (row.DayIndex == day
                    && row.EmployeeId == (shift.employeeId ?? "")
                    && row.ItemId == (shift.itemInstanceId ?? ""))
                {
                    return true;
                }
            }

            return false;
        }

        private static EmployeeInstance? Resolve(BuildingRegistration registration, RemoteCashierPlan plan, out string reason)
        {
            reason = "";
            if (plan.EmployeeId.Length > 0)
            {
                var kept = FindEmployee(plan.EmployeeId);
                if (kept != null && SameAddress(kept.assignedAddress, registration))
                {
                    return kept;
                }
            }

            return TakeCashier(registration, out reason);
        }

        private static EmployeeInstance? TakeCashier(BuildingRegistration registration, out string reason)
        {
            reason = "";
            var here = CashiersHere(registration);
            if (!RemoteCashier.Recruit(true, here))
            {
                var kept = CashierHere(registration);
                if (kept == null)
                {
                    reason = "over";
                    return null;
                }

                return kept;
            }

            if (registration.businessTypeName == RetailFlagship.Type
                && FlagshipOpen.ReuseKeptCashier(here, EmpireCashiers()))
            {
                var reused = UsableKeep() ?? AnyCashier();
                if (reused != null)
                {
                    return reused;
                }
            }

            if (registration.businessTypeName == RetailFlagship.Type)
            {
                var ready = HireReadyCandidate(registration, out reason);
                if (ready != null)
                {
                    return ready;
                }
            }

            EmployeeInstance? created = null;
            if (!TakeFee(registration, Cashier.Skill, "register", ref created, out reason) || created == null)
            {
                return null;
            }

            if (created.characterData != null && string.IsNullOrEmpty(created.characterData.name))
            {
                created.characterData.name = Cashier.RoleName;
            }

            if (string.IsNullOrEmpty(created.id) || FindEmployee(created.id) == null)
            {
                reason = "roster";
                return null;
            }

            return created;
        }

        private static bool TakeFee(
            BuildingRegistration registration,
            string skill,
            string seat,
            ref EmployeeInstance? hired,
            out string reason)
        {
            hired = AgencyHireBridge.Claim("", registration, skill, seat);
            if (hired != null)
            {
                reason = "";
                return true;
            }

            AgencyHireBridge.Ready("", registration, skill, seat, out reason, candidates: 1);
            if (reason.Length == 0)
            {
                reason = "agency";
            }

            return false;
        }

        private static bool TodayRegisterStaffed(BuildingRegistration registration)
        {
            var today = BuildingHelper.GetTodaySchedule(registration);
            if (today?.workShifts == null)
            {
                return false;
            }

            var registerIds = new List<string>();
            foreach (var item in RegisterItems(registration))
            {
                if (item != null && !string.IsNullOrEmpty(item.id) && ServesCustomers(item))
                {
                    registerIds.Add(item.id);
                }
            }

            var rows = new List<StaffShift>();
            foreach (var shift in today.workShifts)
            {
                if (shift == null)
                {
                    continue;
                }

                rows.Add(new StaffShift(shift.employeeId, shift.itemInstanceId, StaffShift.Register));
            }

            return FlagshipOpen.TodayRegisterStaffed(rows, registerIds);
        }

        private static int EmpireCashiers()
        {
            var count = 0;
            foreach (var employee in Roster())
            {
                if (UsableRosterCashier(employee))
                {
                    count++;
                }
            }

            return count;
        }

        private static EmployeeInstance? AnyCashier()
        {
            foreach (var employee in Roster())
            {
                if (UsableRosterCashier(employee))
                {
                    return employee;
                }
            }

            return null;
        }

        private static EmployeeInstance? UsableKeep()
        {
            var kept = HeadcountBridge.Find(Cashier.Skill);
            return UsableRosterCashier(kept) ? kept : null;
        }

        private static bool UsableRosterCashier(EmployeeInstance? employee)
        {
            if (employee == null || string.IsNullOrEmpty(employee.id) || !HasCashierSkill(employee))
            {
                return false;
            }

            var available = false;
            try
            {
                available = employee.IsEmployeeAvailable();
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.UsableRosterCashier.1", employee.id);
                return false;
            }

            return FlagshipOpen.UsableCashier(employee.poached, available);
        }

        private static EmployeeInstance? HireReadyCandidate(
            BuildingRegistration registration,
            out string reason)
        {
            reason = "";
            var candidate = FindReadyCandidate(registration);
            if (candidate == null)
            {
                return null;
            }

            try
            {
                candidate.assignedAddress = registration.Address;
                EmployeeHelper.HireCandidate(candidate);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.HireReadyCandidate.1", candidate.id ?? "");
                reason = "candidate";
                return null;
            }

            if (string.IsNullOrEmpty(candidate.id) || FindEmployee(candidate.id) == null)
            {
                reason = "roster";
                return null;
            }

            var current = SaveGameManager.Current;
            var folder = System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
            Cashier.Record(
                folder,
                new CashierPick(
                    true,
                    Cashier.RoleName,
                    Cashier.Skill,
                    Cashier.GiftType,
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    "Helpers.EmployeeHelper.HireCandidate",
                    "Controllers.CashRegisterController.AssignEmployee"),
                current != null ? current.Day : 0);

            return candidate;
        }

        private static EmployeeInstance? FindReadyCandidate(BuildingRegistration registration)
        {
            var current = SaveGameManager.Current;
            if (current?.CandidateEmployeeInstances == null)
            {
                return null;
            }

            var fullTimeOnly = AgencyHire.FullTimeOnly(Cashier.Skill);
            var flagship = FlagshipOpenBridge.IsFlagship(registration);
            EmployeeInstance? best = null;
            var bestRank = int.MaxValue;
            foreach (var candidate in current.CandidateEmployeeInstances)
            {
                if (candidate == null || string.IsNullOrEmpty(candidate.id))
                {
                    continue;
                }

                var assignedElsewhere = candidate.assignedAddress != null
                    && !string.IsNullOrEmpty(candidate.assignedAddress.streetName)
                    && !SameAddress(candidate.assignedAddress, registration);
                if (!FlagshipOpen.ReadyCandidate(
                    HasCashierSkill(candidate),
                    assignedElsewhere,
                    AgencyHire.AcceptsSchedule(candidate.demands, fullTimeOnly)))
                {
                    continue;
                }

                if (!flagship)
                {
                    return candidate;
                }

                // Doctrine 02: prefer a candidate whose demands fit the 49h seats.
                // An unfit one is the last resort so the register still opens.
                var rank = FlagshipOpen.BootstrapRank(candidate.demands);
                rank = rank < 0 ? int.MaxValue - 1 : rank;
                if (rank < bestRank)
                {
                    best = candidate;
                    bestRank = rank;
                    if (rank == 0)
                    {
                        break;
                    }
                }
            }

            return best;
        }

        private static IReadOnlyList<string> SeatOne(
            BuildingRegistration registration,
            IReadOnlyList<string> registers)
        {
            if (registers == null || registers.Count == 0)
            {
                return new string[0];
            }

            var stock = new List<RegisterBagStock>();
            foreach (var id in registers)
            {
                stock.Add(new RegisterBagStock(id, RegisterBags(registration, id)));
            }

            var best = FlagshipOpen.BestRegister(stock);
            return best.Length == 0 ? new[] { registers[0] } : new[] { best };
        }

        private static int RegisterBags(BuildingRegistration registration, string? registerId)
        {
            if (registration?.itemInstances == null || string.IsNullOrEmpty(registerId))
            {
                return 0;
            }

            foreach (var item in registration.itemInstances.Values)
            {
                if (item == null || item.id != registerId)
                {
                    continue;
                }

                // ItemInstance.GetStockInstance is the paper-bag pile on the register.
                var bags = item.GetStockInstance();
                return bags == null || bags.amount < 0 ? 0 : bags.amount;
            }

            return 0;
        }

        private static void ClearEmployeeShiftsElsewhere(
            EmployeeInstance employee,
            BuildingRegistration keep)
        {
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var other = building as BuildingRegistration;
                if (other?.scheduleDays == null || SameAddress(other.Address, keep))
                {
                    continue;
                }

                foreach (var row in other.scheduleDays)
                {
                    if (row?.workShifts == null)
                    {
                        continue;
                    }

                    var drop = new List<WorkShift>();
                    foreach (var shift in row.workShifts)
                    {
                        if (shift != null && shift.employeeId == employee.id)
                        {
                            drop.Add(shift);
                        }
                    }

                    foreach (var shift in drop)
                    {
                        row.RemoveWorkShift(shift);
                    }
                }

                employee.UpdateWeeklyHoursAndDays(other.scheduleDays);
            }
        }

        private static void ClearRegisterShifts(BuildingRegistration registration, IReadOnlyList<string> registers)
        {
            if (registration.scheduleDays == null || registers == null || registers.Count == 0)
            {
                return;
            }

            var service = new HashSet<string>(registers, System.StringComparer.Ordinal);
            foreach (var row in registration.scheduleDays)
            {
                if (row?.workShifts == null)
                {
                    continue;
                }

                var drop = new List<WorkShift>();
                foreach (var shift in row.workShifts)
                {
                    if (shift != null && service.Contains(shift.itemInstanceId ?? ""))
                    {
                        drop.Add(shift);
                    }
                }

                foreach (var shift in drop)
                {
                    row.RemoveWorkShift(shift);
                }
            }
        }

        private static int CashiersHere(BuildingRegistration registration)
        {
            var count = 0;
            foreach (var employee in Roster())
            {
                if (SameAddress(employee.assignedAddress, registration) && UsableRosterCashier(employee))
                {
                    count++;
                }
            }

            return count;
        }

        private static EmployeeInstance? CashierHere(BuildingRegistration registration)
        {
            foreach (var employee in Roster())
            {
                if (SameAddress(employee.assignedAddress, registration) && UsableRosterCashier(employee))
                {
                    return employee;
                }
            }

            return null;
        }

        private static List<EmployeeInstance> Roster()
        {
            var rows = new List<EmployeeInstance>();
            var current = SaveGameManager.Current;
            if (current?.EmployeeInstances == null)
            {
                return rows;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee != null && !string.IsNullOrEmpty(employee.id) && !employee.poached)
                {
                    rows.Add(employee);
                }
            }

            return rows;
        }

        private static bool HasCashierSkill(EmployeeInstance employee)
        {
            try
            {
                return employee.HasSkill(Cashier.Skill);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CashierBridge.HasCashierSkill.1", "");
                return false;
            }
        }

        private static EmployeeInstance? FindEmployee(string id)
        {
            var current = SaveGameManager.Current;
            if (current?.EmployeeInstances == null)
            {
                return null;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee != null && employee.id == id && !employee.poached)
                {
                    return employee;
                }
            }

            return null;
        }

        private static void WriteOpenDays(BuildingRegistration registration, RemoteCashierPlan plan, EmployeeInstance employee)
        {
            if (registration.scheduleDays == null || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            employee.assignedAddress = registration.Address;
            var flagship = registration.businessTypeName == RetailFlagship.Type;
            var startHour = flagship ? FlagshipOpen.StartHour : RemoteCashier.StartHour;
            var endHour = flagship ? FlagshipOpen.EndHour : RemoteCashier.EndHour;
            var registers = flagship ? SeatOne(registration, plan.RegisterIds) : plan.RegisterIds;
            if (flagship)
            {
                ClearEmployeeShiftsElsewhere(employee, registration);
                ClearRegisterShifts(registration, plan.RegisterIds);
            }

            foreach (var day in plan.ShiftDays)
            {
                if (day < 0 || day >= registration.scheduleDays.Count)
                {
                    continue;
                }

                var row = registration.scheduleDays[day];
                if (row?.workShifts == null || !row.isOpen)
                {
                    continue;
                }

                foreach (var register in registers)
                {
                    if (Listed(row, register, employee.id))
                    {
                        continue;
                    }

                    row.AddWorkShift(new WorkShift
                    {
                        startingHour = startHour,
                        endingHour = endHour,
                        employeeId = employee.id,
                        itemInstanceId = register,
                        type = WorkShiftType.Default,
                    });
                }
            }

            employee.UpdateWeeklyHoursAndDays(registration.scheduleDays);
            employee.UpdateAssignedWorkStationItems();
        }

        private static bool Listed(ScheduleDay day, string itemId, string employeeId)
        {
            foreach (var shift in day.workShifts)
            {
                if (shift != null && shift.itemInstanceId == itemId && shift.employeeId == employeeId)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SameAddress(Address? address, BuildingRegistration registration)
        {
            return address != null
                && registration.Address != null
                && address.streetName == registration.Address.streetName
                && address.streetNumber == registration.Address.streetNumber;
        }
    }
}
