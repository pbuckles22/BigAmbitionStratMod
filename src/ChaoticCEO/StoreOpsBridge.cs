using System.Collections.Generic;
using BigAmbitions.Characters.Appearance;
using BigAmbitions.Items;
using Controllers;
using Entities;
using Helpers;
using UnityEngine;

namespace ChaoticCEO
{
    public static class StoreOpsBridge
    {
        private static readonly System.Collections.Generic.Dictionary<System.Type, object> FindCaches =
            new System.Collections.Generic.Dictionary<System.Type, object>();
        private static readonly System.Collections.Generic.Dictionary<System.Type, string> FindScene =
            new System.Collections.Generic.Dictionary<System.Type, string>();
        private static int _findGen;

        private static string _log = "";

        public static bool Live(
            BuildingRegistration registration,
            StoreOpsPick? pick,
            out string reason,
            out StoreOpsCleaner? placed,
            string? localAppData = null,
            BuildingRent? rent = null,
            int day = 0)
        {
            reason = "";
            placed = null;
            _log = localAppData ?? "";
            if (registration == null || pick == null || !pick.Assigned)
            {
                reason = "empty";
                return false;
            }

            try
            {
                if (pick.Cleaner.Length > 0)
                {
                    if (!Place(registration, "ba:itemname_cleaningstation", "Cleaning", cleaner: true, out reason))
                    {
                        if (reason != "agency")
                        {
                            return false;
                        }

                        reason = "";
                    }

                    placed = ReadCleaner(registration);
                }

                if (pick.Guard.Length > 0 && !Place(registration, "ba:itemname_securityguardlocker", "SecurityGuard", cleaner: false, out reason))
                {
                    if (reason != "agency")
                    {
                        return false;
                    }

                    reason = "";
                }

                if (pick.Uniforms && !Uniforms(registration, out reason))
                {
                    return false;
                }

                return StaffShifts(registration, localAppData, rent, day, out reason);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StoreOpsBridge.Live.1", "");
                reason = "exception";
                return false;
            }
        }

        public static bool LiveRemote(
            BuildingRegistration registration,
            StoreOpsPick? pick,
            out string reason,
            out StoreOpsCleaner? placed,
            string? localAppData = null,
            BuildingRent? rent = null,
            int day = 0)
        {
            reason = "";
            placed = null;
            _log = localAppData ?? "";
            if (registration == null || pick == null || !pick.Assigned)
            {
                reason = "empty";
                return false;
            }

            try
            {
                var cleaningId = ItemId(registration, "ba:itemname_cleaningstation");
                var guardId = ItemId(registration, "ba:itemname_securityguardlocker");
                var uniformLocker = ItemId(registration, "ba:itemname_uniformlocker").Length > 0;
                var save = SaveGameManager.Current;
                var ready = registration.uniformsBySkill != null && save != null;
                var presets = PresetIds();
                if (pick.Uniforms && StoreOps.UniformPreset(presets, null).Length == 0)
                {
                    var copied = CopyPreset(registration);
                    if (copied.Length > 0)
                    {
                        presets.Add(copied);
                    }
                }

                var days = registration.scheduleDays == null ? 0 : registration.scheduleDays.Count;
                var plan = RemoteOps.Decide(
                    false,
                    pick,
                    cleaningId,
                    guardId,
                    uniformLocker,
                    ready,
                    presets,
                    days,
                    ScheduledId(registration, cleaningId, WorkShiftType.Cleaning),
                    ScheduledId(registration, guardId, WorkShiftType.Default));
                if (!plan.Applied)
                {
                    reason = plan.Reason;
                    return false;
                }

                if (plan.Uniforms && !WriteUniforms(registration, true, out reason))
                {
                    return false;
                }

                if (plan.HireGuard
                    && !HireOnto(registration, "SecurityGuard", false, plan.GuardItemId, WorkShiftType.Default, "", out reason, out _, out _))
                {
                    if (reason != "agency")
                    {
                        return false;
                    }

                    reason = "";
                }

                var cleanerName = "Cleaner";
                var cleanerEmployee = ScheduledId(registration, plan.CleanerItemId, WorkShiftType.Cleaning);
                if (plan.HireCleaner
                    && !HireOnto(registration, "Cleaning", true, plan.CleanerItemId, WorkShiftType.Cleaning, "", out reason, out cleanerEmployee, out cleanerName))
                {
                    if (reason != "agency")
                    {
                        return false;
                    }

                    reason = "";
                }

                if (plan.CleanerItemId.Length > 0 && cleanerEmployee.Length > 0)
                {
                    placed = new StoreOpsCleaner(
                        cleanerEmployee,
                        cleanerName,
                        plan.CleanerItemId,
                        true,
                        false,
                        StoreOps.UnstartedType("Cleaner"));
                }

                return StaffShifts(registration, localAppData, rent, day, out reason);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StoreOpsBridge.LiveRemote.1", "");
                reason = "exception";
                return false;
            }
        }

        public static StoreFixtures Fixtures(BuildingRegistration registration)
        {
            var names = new List<string>();
            foreach (var item in Items(registration))
            {
                if (item != null && item.itemName != null)
                {
                    names.Add(item.itemName);
                }
            }

            if (registration.itemInstances != null)
            {
                foreach (var pair in registration.itemInstances)
                {
                    if (pair.Value != null && pair.Value.itemName != null)
                    {
                        names.Add(pair.Value.itemName);
                    }
                }
            }

            var fixtures = StoreFixtures.FromNames(names);
            var inside = Inside(registration);
            if (StoreFixtures.NeedSceneFallback(inside, fixtures.UniformLocker)
                && ActiveCount<UniformLockerController>() > 0)
            {
                fixtures = new StoreFixtures(fixtures.CleaningStation, fixtures.GuardLocker, true);
            }

            if (StoreFixtures.NeedSceneFallback(inside, fixtures.CleaningStation)
                && ActiveCount<CleaningStationController>() > 0)
            {
                fixtures = new StoreFixtures(true, fixtures.GuardLocker, fixtures.UniformLocker);
            }

            return fixtures;
        }

        /// <summary>
        /// True when placed layout furniture exists (register / station / shelf / …).
        /// Harvest: 1.21.3.1 empty Starter Gift at 26 7th — debris in itemInstances made
        /// SceneEnter pulse=done so LoadBusinessLayoutSet never ran (black outside, no POS).
        /// </summary>
        public static bool HasItems(BuildingRegistration registration)
        {
            if (registration?.itemInstances == null)
            {
                return false;
            }

            foreach (var item in registration.itemInstances.Values)
            {
                if (item != null && StoreOps.IsLayoutFurniture(item.itemName))
                {
                    return true;
                }
            }

            return false;
        }

        public static int StationBody(BuildingRegistration registration)
        {
            try
            {
                var station = Find<CleaningStationController>(registration, "ba:itemname_cleaningstation");
                return station != null && Body(station) != null ? 1 : 0;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StoreOpsBridge.StationBody.1", "");
                return 0;
            }
        }

        public static bool HasCleaner(BuildingRegistration registration)
        {
            if (registration == null)
            {
                return false;
            }

            try
            {
                if (!SceneCache.NeedSceneFind(Inside(registration)))
                {
                    var cleaningId = ItemId(registration, "ba:itemname_cleaningstation");
                    return ScheduledId(registration, cleaningId, WorkShiftType.Cleaning).Length > 0;
                }

                var cleaner = ReadCleaner(registration);
                return cleaner != null
                    && cleaner.EmployeeId.Length > 0
                    && cleaner.Shift;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StoreOpsBridge.HasCleaner.1", "");
                return false;
            }
        }

        private static bool Place(
            BuildingRegistration registration,
            string itemName,
            string skill,
            bool cleaner,
            out string reason)
        {
            reason = "";
            EmployeeStationController? station = cleaner
                ? Find<CleaningStationController>(registration, itemName)
                : Find<SecurityGuardLockerController>(registration, itemName);
            if (station == null)
            {
                reason = "nostation";
                return false;
            }

            if (!Started(station))
            {
                reason = "ops-station-not-initialized-frame0";
                return false;
            }

            EmployeeInstance? hired = station.employeeInstance;
            if (hired == null)
            {
                if (cleaner && HeadcountBridge.Blocks(Cleaner.Skill))
                {
                    var candidate = HeadcountBridge.Find(Cleaner.Skill);
                    if (candidate != null
                        && StoreOps.CanAssignToBuilding(candidate.assignedAddress?.ToString(), registration.Address?.ToString()))
                    {
                        hired = candidate;
                    }
                    else if (!Take(registration, skill, Seat(station.ItemInstance != null ? station.ItemInstance.id : "", skill), ref hired, out reason))
                    {
                        return false;
                    }
                }
                else if (!Take(registration, skill, Seat(station.ItemInstance != null ? station.ItemInstance.id : "", skill), ref hired, out reason))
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
                hired.characterData.name = cleaner ? "Cleaner" : "Guard";
            }

            Schedule(registration, station, hired, cleaner ? WorkShiftType.Cleaning : WorkShiftType.Default);
            var role = new StoreOpsPick(true, cleaner ? "Cleaner" : "", cleaner ? "" : "Guard", false, "", "", "");
            var source = StoreOps.BodySource(
                role,
                Body(station) != null,
                Character(hired) != null,
                station.employee != null && station.employeeInstance == hired);
            if (StoreOps.Outcome(role, source) != "assigned")
            {
                reason = "nocharacter";
                return false;
            }

            if (source == "kept")
            {
                return true;
            }

            var person = source == "station"
                ? Body(station)
                : source == "record"
                    ? Character(hired)
                    : Spawn(station);
            if (person == null)
            {
                reason = "nocharacter";
                return false;
            }

            if (source == "spawn" && hired.characterData != null && person.appearanceSetter != null)
            {
                person.appearanceSetter.SetAppearance(hired.characterData);
            }

            station.AssignEmployee(person, hired);
            return true;
        }

        public static bool Verify(BuildingRegistration registration, out bool shift, out bool person, out string type, out string uniform)
        {
            shift = false;
            person = false;
            type = "";
            uniform = "";
            if (registration.uniformsBySkill != null
                && registration.uniformsBySkill.TryGetValue(StoreOps.CleanerSkill, out var dressed))
            {
                uniform = dressed ?? "";
            }

            if (!SceneCache.NeedSceneFind(Inside(registration)))
            {
                var cleaningId = ItemId(registration, "ba:itemname_cleaningstation");
                var employeeId = ScheduledId(registration, cleaningId, WorkShiftType.Cleaning);
                shift = employeeId.Length > 0;
                person = shift;
                type = shift ? StoreOps.UnstartedType("Cleaner") : "";
                return shift;
            }

            var cleaner = ReadCleaner(registration);
            if (cleaner == null)
            {
                return false;
            }

            shift = cleaner.Shift;
            person = cleaner.Person;
            type = cleaner.Type;
            return true;
        }

        private static StoreOpsCleaner? ReadCleaner(BuildingRegistration registration)
        {
            var shift = false;
            try
            {
                var station = Find<CleaningStationController>(registration, "ba:itemname_cleaningstation");
                if (station == null)
                {
                    return null;
                }

                var itemId = station.ItemInstance?.id;
                var employeeId = station.employeeInstance?.id;
                if (registration.scheduleDays != null && !string.IsNullOrEmpty(itemId) && !string.IsNullOrEmpty(employeeId))
                {
                    foreach (var day in registration.scheduleDays)
                    {
                        if (day?.workShifts == null)
                        {
                            continue;
                        }

                        foreach (var listed in day.workShifts)
                        {
                            if (listed != null
                                && listed.itemInstanceId == itemId
                                && listed.employeeId == employeeId
                                && listed.type == WorkShiftType.Cleaning)
                            {
                                shift = true;
                            }
                        }
                    }
                }

                var employee = station.employee;
                return new StoreOpsCleaner(
                    employeeId,
                    station.employeeInstance?.characterData?.name,
                    itemId,
                    shift,
                    employee != null && employee.gameObject.activeInHierarchy,
                    employee == null ? "" : employee.GetType().Name);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StoreOpsBridge.ReadCleaner.1", "");
                return null;
            }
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
            EmployeeInstance employee,
            WorkShiftType kind)
        {
            if (registration.scheduleDays == null
                || station.ItemInstance == null
                || string.IsNullOrEmpty(station.ItemInstance.id)
                || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            ScheduleOnItem(registration, station.ItemInstance.id, employee, kind);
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

        private static bool Uniforms(BuildingRegistration registration, out string reason)
        {
            var locker = Find<UniformLockerController>(registration, "ba:itemname_uniformlocker");
            return WriteUniforms(registration, locker != null, out reason);
        }

        private static bool WriteUniforms(BuildingRegistration registration, bool locker, out string reason)
        {
            var bySkill = registration.uniformsBySkill;
            var save = SaveGameManager.Current;
            reason = StoreOps.UniformReason(locker, bySkill != null && save != null, "-", dressed: true);
            if (reason.Length > 0 || bySkill == null || save == null)
            {
                return false;
            }

            var business = BusinessTypeHelper.GetData(registration);
            var presets = save.employeePresets;
            var ids = new List<string>();
            foreach (var preset in presets ?? new List<EmployeePreset>())
            {
                ids.Add(preset?.id ?? "");
            }

            var presetId = StoreOps.UniformPreset(ids, null);
            if (presetId.Length == 0 && presets != null && business?.uniforms != null && business.uniforms.Count > 0)
            {
                var source = business.uniforms[0];
                var copy = new EmployeePreset
                {
                    name = source.name,
                    maleElements = new List<AppearanceElementData>(source.maleElements),
                    femaleElements = new List<AppearanceElementData>(source.femaleElements),
                };
                presets.Add(copy);
                presetId = copy.id;
            }

            var skills = StoreOps.UniformSkills(
                business?.employeePrimarySkills,
                Buildings.BuildingTypeHelper.GetData(registration)?.requiredBuildingSkills,
                StoreOps.CleanerSkill);
            StoreOps.SeedUniforms(bySkill, skills, presetId);
            reason = StoreOps.UniformReason(
                true,
                true,
                presetId,
                StoreOps.Dressed(registration.uniformsBySkill, StoreOps.CleanerSkill));
            if (reason.Length > 0)
            {
                return false;
            }

            CustomerDemandHelper.ReloadCachedFulfilled(registration.Address);
            var manager = InstanceBehavior<BuildingManager>.Instance;
            foreach (var skill in skills)
            {
                if (manager != null && registration.uniformsBySkill.TryGetValue(skill, out var chosen))
                {
                    manager.onUniformChanged.Invoke(skill, chosen);
                }
            }

            GameEvent.Invoke("ba:gameevent_employeeuniformassigned");
            reason = "";
            return true;
        }

        private static bool Inside(BuildingRegistration registration)
        {
            return StarterBridge.Inside(
                new BuildingRent(
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    true,
                    ""));
        }

        private static T? Find<T>(BuildingRegistration registration, string itemName) where T : Component
        {
            if (!SceneCache.NeedSceneFind(Inside(registration)))
            {
                return null;
            }

            ItemInstance? match = null;
            foreach (var item in Items(registration))
            {
                if (item != null && item.itemName == itemName)
                {
                    match = item;
                    break;
                }
            }

            if (match == null)
            {
                return OnlyActive<T>();
            }

            T? nearest = null;
            var best = 25f;
            var count = 0;
            T? only = null;
            foreach (var station in CachedFind<T>())
            {
                if (station == null || !station.gameObject.activeInHierarchy)
                {
                    continue;
                }

                count++;
                only = station;
                var delta = station.transform.position - match.position;
                var dist = delta.sqrMagnitude;
                if (dist < best)
                {
                    best = dist;
                    nearest = station;
                }
            }

            if (nearest != null)
            {
                return nearest;
            }

            return count == 1 ? only : null;
        }

        private static T? OnlyActive<T>() where T : Component
        {
            T? only = null;
            var count = 0;
            foreach (var station in CachedFind<T>())
            {
                if (station == null || !station.gameObject.activeInHierarchy)
                {
                    continue;
                }

                count++;
                only = station;
            }

            return count == 1 ? only : null;
        }

        private static int ActiveCount<T>() where T : Component
        {
            var count = 0;
            foreach (var station in CachedFind<T>())
            {
                if (station != null && station.gameObject.activeInHierarchy)
                {
                    count++;
                }
            }

            return count;
        }

        private static T[] CachedFind<T>() where T : Object
        {
            var type = typeof(T);
            var scene = TimeAdvanceBridge.LiveScene();
            if (_findGen != SceneCache.Generation)
            {
                FindCaches.Clear();
                FindScene.Clear();
                _findGen = SceneCache.Generation;
            }

            if (FindCaches.TryGetValue(type, out var cached)
                && cached is T[] hit
                && FindScene.TryGetValue(type, out var cachedScene)
                && SceneCache.HoldFind(hit.Length > 0, cachedScene, scene))
            {
                return hit;
            }

            T[] found;
            using (PerfProbe.Measure(TimingPhase.SceneScan))
            {
                TickWork.NoteSceneFind();
                found = Object.FindObjectsOfType<T>();
            }

            FindCaches[type] = found;
            FindScene[type] = scene;
            SceneCache.Remember(scene, found.Length > 0);
            return found;
        }

        private static List<ItemInstance> Items(BuildingRegistration registration)
        {
            var items = new List<ItemInstance>();
            registration.GetAssignableItems(items);
            return items;
        }

        public static void Deliver(
            BuildingRegistration registration,
            string? localAppData,
            BuildingRent? rent,
            int day)
        {
            if (registration == null)
            {
                return;
            }

            _log = localAppData ?? "";
            if (registration.businessTypeName == BusinessTypes.Gym)
            {
                StaffShifts(registration, _log, rent, day, out _);
                return;
            }

            var cleaningId = ItemId(registration, "ba:itemname_cleaningstation");
            if (cleaningId.Length > 0
                && ScheduledId(registration, cleaningId, WorkShiftType.Cleaning).Length == 0)
            {
                HireOnto(registration, "Cleaning", true, cleaningId, WorkShiftType.Cleaning, "", out _, out _, out _);
            }

            var guardId = ItemId(registration, "ba:itemname_securityguardlocker");
            if (!RetailSecurity.NeedsGuard(registration.businessTypeName)
                && guardId.Length > 0
                && ScheduledId(registration, guardId, WorkShiftType.Default).Length == 0)
            {
                HireOnto(registration, "SecurityGuard", false, guardId, WorkShiftType.Default, "", out _, out _, out _);
            }

            if (StoreOps.RetryStationCover(registration.businessTypeName))
            {
                StaffShifts(registration, _log, rent, day, out _);
            }
        }

        private static bool Take(
            BuildingRegistration registration,
            string skill,
            string seat,
            ref EmployeeInstance? hired,
            out string reason,
            int candidates = 1)
        {
            var skillId = SkillId(skill);
            hired = AgencyHireBridge.Claim(_log, registration, skillId, seat);
            if (hired != null)
            {
                reason = "";
                return true;
            }

            AgencyHireBridge.Ready(_log, registration, skillId, seat, out reason, candidates);
            if (reason.Length == 0)
            {
                reason = "agency";
            }

            return false;
        }

        private static string SkillId(string? skill)
        {
            if (skill == "Cleaning")
            {
                return GameIds.SkillCleaning;
            }

            if (skill == "SecurityGuard")
            {
                return "ba:skill_securityguard";
            }

            return skill ?? "";
        }

        private static string Seat(string? itemId, string skill)
        {
            return string.IsNullOrEmpty(itemId) ? SkillId(skill) : itemId;
        }

        private static bool HireOnto(
            BuildingRegistration registration,
            string skill,
            bool cleaner,
            string itemId,
            WorkShiftType kind,
            string name,
            out string reason,
            out string employeeId,
            out string employeeName)
        {
            reason = "";
            employeeId = "";
            employeeName = name.Length > 0 ? name : cleaner ? "Cleaner" : "Guard";
            EmployeeInstance? hired = null;
            var kept = cleaner && HeadcountBridge.Blocks(Cleaner.Skill);
            if (kept)
            {
                var candidate = HeadcountBridge.Find(Cleaner.Skill);
                if (candidate != null
                    && StoreOps.CanAssignToBuilding(candidate.assignedAddress?.ToString(), registration.Address?.ToString()))
                {
                    hired = candidate;
                }
                else if (!Take(registration, skill, Seat(itemId, skill), ref hired, out reason))
                {
                    return false;
                }
            }
            else if (!Take(registration, skill, Seat(itemId, skill), ref hired, out reason))
            {
                return false;
            }

            if (hired == null)
            {
                reason = "noemployee";
                return false;
            }

            if (hired.characterData != null)
            {
                if (string.IsNullOrEmpty(hired.characterData.name))
                {
                    hired.characterData.name = employeeName;
                }
                else
                {
                    employeeName = hired.characterData.name;
                }
            }

            ScheduleOnItem(registration, itemId, hired, kind);
            employeeId = hired.id ?? "";
            if (employeeId.Length == 0)
            {
                reason = "noemployee";
                return false;
            }

            return true;
        }

        private static void ScheduleOnItem(
            BuildingRegistration registration,
            string itemId,
            EmployeeInstance employee,
            WorkShiftType kind,
            GymWindow? only = null)
        {
            if (registration.scheduleDays == null
                || string.IsNullOrEmpty(itemId)
                || string.IsNullOrEmpty(employee.id))
            {
                return;
            }

            employee.assignedAddress = registration.Address;
            PruneOrphanShifts(registration);
            var windows = GymShifts.Assign(OpenWindows(registration), only);
            foreach (var day in registration.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var window in windows)
                {
                    if (Listed(day, itemId, employee.id, window))
                    {
                        continue;
                    }

                    day.AddWorkShift(new WorkShift
                    {
                        startingHour = window.From,
                        endingHour = window.To,
                        employeeId = employee.id,
                        itemInstanceId = itemId,
                        type = kind,
                    });
                }
            }

            employee.UpdateWeeklyHoursAndDays(registration.scheduleDays);
            employee.UpdateAssignedWorkStationItems();
        }

        private static void PruneOrphanShifts(BuildingRegistration registration)
        {
            if (registration?.scheduleDays == null)
            {
                return;
            }

            var target = registration.Address?.ToString() ?? "";
            foreach (var day in registration.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                for (var i = day.workShifts.Count - 1; i >= 0; i--)
                {
                    var shift = day.workShifts[i];
                    if (shift == null || string.IsNullOrEmpty(shift.employeeId))
                    {
                        day.workShifts.RemoveAt(i);
                        continue;
                    }

                    var emp = Helpers.EmployeeHelper.GetEmployeeById(shift.employeeId, showError: false);
                    if (emp == null || !StoreOps.CanAssignToBuilding(emp.assignedAddress?.ToString(), target))
                    {
                        day.workShifts.RemoveAt(i);
                    }
                }
            }
        }

        private static bool StaffShifts(
            BuildingRegistration registration,
            string? localAppData,
            BuildingRent? rent,
            int day,
            out string reason)
        {
            reason = "";
            var live = LiveOpen(registration);
            var gymStaffed = live.To - live.From == SchedulePolicy.GoldenDailyHours;
            var gymHours = SchedulePolicy.ForBusiness(
                registration.businessTypeName,
                gymStaffed ? 2 : 1,
                gymStaffed);
            if (gymHours.Archetype == ScheduleArchetype.UnstaffedAlwaysOpen)
            {
                var unstaffedCleanerId = ItemId(registration, "ba:itemname_cleaningstation");
                if (unstaffedCleanerId.Length > 0 && gymHours.CleanerShift != null)
                {
                    var cleanerWindow = new GymWindow(gymHours.CleanerShift.StartHour, gymHours.CleanerShift.EndHour);
                    FillWindows(
                        registration,
                        "Cleaning",
                        unstaffedCleanerId,
                        WorkShiftType.Cleaning,
                        "Cleaner",
                        new[] { cleanerWindow },
                        localAppData,
                        rent,
                        day,
                        out reason);
                }

                var seated = unstaffedCleanerId.Length > 0
                    && ScheduledId(registration, unstaffedCleanerId, WorkShiftType.Cleaning).Length > 0;
                if (!SchedulePolicy.AcceptsCustomers(gymHours, seated))
                {
                    registration.TemporarilyClose(true);
                    if (reason.Length == 0)
                    {
                        reason = unstaffedCleanerId.Length == 0 ? "nostation" : "nocleaner";
                    }

                    return false;
                }

                registration.TemporarilyClose(false);
                reason = "";
                return true;
            }

            var windows = gymHours.StationShifts.Count > 0
                ? GymShifts.From(gymHours.StationShifts)
                : OpenWindows(registration);
            if (OfficeLeap.IsLawFirm(registration.businessTypeName))
            {
                return CoverLawyer(registration, localAppData, rent, day, out reason);
            }

            if (registration.businessTypeName != BusinessTypes.Gym || windows.Count < 2)
            {
                return CoverTrainer(registration, localAppData, rent, day, out reason);
            }

            var boardId = ItemId(registration, GymShifts.BoardItem);
            if (boardId.Length > 0)
            {
                FillWindows(
                    registration,
                    GymShifts.TrainerSkill,
                    boardId,
                    WorkShiftType.Default,
                    "Trainer",
                    windows,
                    localAppData,
                    rent,
                    day,
                    out reason);
            }

            var cleaningId = ItemId(registration, "ba:itemname_cleaningstation");
            if (cleaningId.Length > 0)
            {
                FillWindows(
                    registration,
                    "Cleaning",
                    cleaningId,
                    WorkShiftType.Cleaning,
                    "Cleaner",
                    GymShifts.CleanerWindows(gymHours),
                    localAppData,
                    rent,
                    day,
                    out reason);
            }

            if (boardId.Length > 0
                && ScheduledId(registration, boardId, WorkShiftType.Default).Length > 0)
            {
                GymShifts.Record(localAppData ?? "", rent, day, GymShifts.Staff(gymHours));
            }

            return true;
        }

        private static void FillWindows(
            BuildingRegistration registration,
            string skill,
            string itemId,
            WorkShiftType kind,
            string name,
            IReadOnlyList<GymWindow> windows,
            string? localAppData,
            BuildingRent? rent,
            int day,
            out string reason,
            bool clearWhenCovered = true)
        {
            reason = "";
            var missing = new List<GymWindow>();
            foreach (var window in windows)
            {
                if (window != null && !Covered(registration, itemId, window))
                {
                    missing.Add(window);
                }
            }

            var skillId = SkillId(skill);
            if (missing.Count == 0)
            {
                if (clearWhenCovered)
                {
                    AgencyHireBridge.ClearSkill(_log, registration, skillId);
                }

                return;
            }

            var need = missing.Count;
            foreach (var window in missing)
            {
                if (HireWindow(
                    registration,
                    skill,
                    itemId,
                    kind,
                    name,
                    window,
                    need,
                    localAppData,
                    rent,
                    day,
                    out reason))
                {
                    need--;
                    continue;
                }

                if (reason != "agency")
                {
                    return;
                }

                reason = "";
                return;
            }

            if (need <= 0 && clearWhenCovered)
            {
                AgencyHireBridge.ClearSkill(_log, registration, skillId);
            }
        }

        private static bool HireWindow(
            BuildingRegistration registration,
            string skill,
            string itemId,
            WorkShiftType kind,
            string name,
            GymWindow window,
            int candidates,
            string? localAppData,
            BuildingRent? rent,
            int day,
            out string reason)
        {
            reason = "";
            EmployeeInstance? hired = null;
            var seat = (itemId ?? "") + "@"
                + window.From.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-"
                + window.To.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!Take(registration, skill, seat, ref hired, out reason, candidates) || hired == null)
            {
                return false;
            }

            if (hired.characterData != null && string.IsNullOrEmpty(hired.characterData.name))
            {
                hired.characterData.name = name;
            }

            ScheduleOnItem(registration, itemId ?? "", hired, kind, window);
            if (string.IsNullOrEmpty(hired.id))
            {
                reason = "noemployee";
                return false;
            }

            var who = hired.characterData != null && !string.IsNullOrEmpty(hired.characterData.name)
                ? hired.characterData.name
                : name;
            StoreOps.NoteHiredCleaner(localAppData, rent, day, skill, hired.id, who, itemId);
            return true;
        }

        private static bool Covered(BuildingRegistration registration, string itemId, GymWindow window)
        {
            if (registration.scheduleDays == null || string.IsNullOrEmpty(itemId))
            {
                return false;
            }

            foreach (var day in registration.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift != null
                        && shift.itemInstanceId == itemId
                        && shift.startingHour == window.From
                        && shift.endingHour == window.To
                        && !string.IsNullOrEmpty(shift.employeeId))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool CoverLawyer(
            BuildingRegistration registration,
            string? localAppData,
            BuildingRent? rent,
            int day,
            out string reason)
        {
            reason = "";
            var computers = ItemIds(registration, Modes.Computer);
            if (OfficeLeap.LawyerSeats(computers.Count) == 0)
            {
                reason = "nostation";
                return false;
            }

            var hours = SchedulePolicy.ForBusiness(BusinessTypes.LawFirm, 1);
            var windows = hours.StationShifts.Count > 0
                ? GymShifts.From(hours.StationShifts)
                : OpenWindows(registration);
            var covered = CoveredComputers(registration, computers, windows);
            var deskId = OfficeLeap.NextLawyerSeat(computers, covered);
            if (deskId.Length == 0)
            {
                AgencyHireBridge.ClearSkill(_log, registration, SkillId(OfficeLeap.LawyerSkill));
                return true;
            }

            FillWindows(
                registration,
                OfficeLeap.LawyerSkill,
                deskId,
                WorkShiftType.Default,
                "Lawyer",
                windows,
                localAppData,
                rent,
                day,
                out reason,
                clearWhenCovered: false);
            if (reason == "agency")
            {
                reason = "";
            }

            covered = CoveredComputers(registration, computers, windows);
            if (OfficeLeap.NextLawyerSeat(computers, covered).Length == 0)
            {
                AgencyHireBridge.ClearSkill(_log, registration, SkillId(OfficeLeap.LawyerSkill));
                return true;
            }

            return covered.Count > 0 || reason.Length == 0;
        }

        private static bool CoverTrainer(
            BuildingRegistration registration,
            string? localAppData,
            BuildingRent? rent,
            int day,
            out string reason)
        {
            reason = "";
            if (registration.businessTypeName != BusinessTypes.Gym)
            {
                return true;
            }

            var boardId = ItemId(registration, GymShifts.BoardItem);
            if (boardId.Length == 0)
            {
                return true;
            }

            var existing = ScheduledId(registration, boardId, WorkShiftType.Default);
            if (existing.Length == 0)
            {
                if (!HireOnto(
                    registration,
                    GymShifts.TrainerSkill,
                    false,
                    boardId,
                    WorkShiftType.Default,
                    "Trainer",
                    out reason,
                    out _,
                    out _))
                {
                    if (reason != "agency")
                    {
                        return false;
                    }

                    reason = "";
                }
            }
            else
            {
                var hired = FindEmployee(existing);
                if (hired != null)
                {
                    ScheduleOnItem(registration, boardId, hired, WorkShiftType.Default);
                }
            }

            if (ScheduledId(registration, boardId, WorkShiftType.Default).Length > 0)
            {
                GymShifts.Record(localAppData ?? "", rent, day, GymShifts.Pair(OpenWindows(registration)));
            }

            return true;
        }

        private static GymWindow LiveOpen(BuildingRegistration registration)
        {
            var from = RemoteOps.StartHour;
            var to = RemoteOps.EndHour;
            if (registration.scheduleDays != null)
            {
                foreach (var day in registration.scheduleDays)
                {
                    if (day == null || !day.isOpen || day.openingHourSlots == null || day.openingHourSlots.Count == 0)
                    {
                        continue;
                    }

                    var slot = day.openingHourSlots[0];
                    if (slot == null)
                    {
                        continue;
                    }

                    from = slot.startingHour;
                    to = slot.endingHour;
                    break;
                }
            }

            return new GymWindow(from, to);
        }

        private static IReadOnlyList<GymWindow> OpenWindows(BuildingRegistration registration)
        {
            var live = LiveOpen(registration);
            return GymShifts.Split(live.From, live.To);
        }

        private static bool Listed(ScheduleDay day, string itemId, string employeeId, GymWindow window)
        {
            foreach (var shift in day.workShifts)
            {
                if (shift != null
                    && shift.itemInstanceId == itemId
                    && shift.employeeId == employeeId
                    && shift.startingHour == window.From
                    && shift.endingHour == window.To)
                {
                    return true;
                }
            }

            return false;
        }

        private static EmployeeInstance? FindEmployee(string id)
        {
            var current = SaveGameManager.Current;
            if (current?.EmployeeInstances == null || id.Length == 0)
            {
                return null;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee != null && employee.id == id)
                {
                    return employee;
                }
            }

            return null;
        }

        private static string ScheduledId(BuildingRegistration registration, string itemId, WorkShiftType kind)
        {
            if (registration.scheduleDays == null || string.IsNullOrEmpty(itemId))
            {
                return "";
            }

            foreach (var day in registration.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift != null
                        && shift.itemInstanceId == itemId
                        && shift.type == kind
                        && !string.IsNullOrEmpty(shift.employeeId))
                    {
                        return shift.employeeId;
                    }
                }
            }

            return "";
        }

        private static List<string> ItemIds(BuildingRegistration registration, string itemName)
        {
            var ids = new List<string>();
            var seen = new HashSet<string>();
            if (registration.itemInstances != null)
            {
                foreach (var item in registration.itemInstances.Values)
                {
                    if (item != null
                        && item.itemName == itemName
                        && !string.IsNullOrEmpty(item.id)
                        && seen.Add(item.id))
                    {
                        ids.Add(item.id);
                    }
                }
            }

            foreach (var item in Items(registration))
            {
                if (item != null
                    && item.itemName == itemName
                    && !string.IsNullOrEmpty(item.id)
                    && seen.Add(item.id))
                {
                    ids.Add(item.id);
                }
            }

            return ids;
        }

        private static List<string> CoveredComputers(
            BuildingRegistration registration,
            IReadOnlyList<string> computers,
            IReadOnlyList<GymWindow> windows)
        {
            var covered = new List<string>();
            foreach (var computer in computers)
            {
                var seated = windows.Count > 0;
                foreach (var window in windows)
                {
                    if (window == null || !Covered(registration, computer, window))
                    {
                        seated = false;
                        break;
                    }
                }

                if (seated)
                {
                    covered.Add(computer);
                }
            }

            return covered;
        }

        private static string ItemId(BuildingRegistration registration, string itemName)
        {
            if (registration.itemInstances != null)
            {
                foreach (var item in registration.itemInstances.Values)
                {
                    if (item != null && item.itemName == itemName && !string.IsNullOrEmpty(item.id))
                    {
                        return item.id;
                    }
                }
            }

            foreach (var item in Items(registration))
            {
                if (item != null && item.itemName == itemName && !string.IsNullOrEmpty(item.id))
                {
                    return item.id;
                }
            }

            return "";
        }

        private static List<string> PresetIds()
        {
            var ids = new List<string>();
            var save = SaveGameManager.Current;
            if (save?.employeePresets == null)
            {
                return ids;
            }

            foreach (var preset in save.employeePresets)
            {
                ids.Add(preset?.id ?? "");
            }

            return ids;
        }

        private static string CopyPreset(BuildingRegistration registration)
        {
            var current = SaveGameManager.Current;
            if (current?.employeePresets == null)
            {
                return "";
            }

            var business = BusinessTypeHelper.GetData(registration);
            if (business?.uniforms == null || business.uniforms.Count == 0)
            {
                return "";
            }

            var source = business.uniforms[0];
            var copy = new EmployeePreset
            {
                name = source.name,
                maleElements = new List<AppearanceElementData>(source.maleElements),
                femaleElements = new List<AppearanceElementData>(source.femaleElements),
            };
            current.employeePresets.Add(copy);
            return copy.id ?? "";
        }

        private static ThirdPersonCharacter? Character(EmployeeInstance employee)
        {
            var flags = System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic;
            foreach (var property in employee.GetType().GetProperties(flags))
            {
                if (property.GetValue(employee) is ThirdPersonCharacter named)
                {
                    return named;
                }
            }

            foreach (var field in employee.GetType().GetFields(flags))
            {
                if (field.GetValue(employee) is ThirdPersonCharacter named)
                {
                    return named;
                }
            }

            return null;
        }
    }
}
