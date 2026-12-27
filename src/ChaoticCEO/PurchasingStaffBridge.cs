using System;
using System.Collections.Generic;
using Buildings;
using Entities;
using Helpers;

namespace ChaoticCEO
{
    public static class PurchasingStaffBridge
    {
        private static int LastReadyDay;
        private static int CatalogDay = int.MinValue;
        private static List<PurchasingImporter>? Catalog;

        public static void ForgetCatalog()
        {
            CatalogDay = int.MinValue;
            Catalog = null;
            LastReadyDay = 0;
        }

        public static void Advance(string? localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current == null || hq == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            if (current.importPartnerships == null)
            {
                current.importPartnerships = new List<ImportPartnership>();
            }

            var warehouseOwned = WarehouseOwned(current);
            var hrReady = HrReady(current, hq);
            var binds = Binds(current);
            var unseated = HasUnseated(current, hq);
            var factory = FindOwnedFactory(current);
            var factoryFitted = factory != null && FactoryFitBridge.Fitted(factory);
            var factoryRawDue = FactoryFit.ShouldBindRaw(
                factoryFitted,
                PurchasingStaff.FactoryRawReady(binds));
            if (warehouseOwned && hrReady && !unseated)
            {
                var readyImporters = Importers(current.Day);
                if (PurchasingStaff.HoldSteady(
                    PurchasingStaff.RetailReady(readyImporters, binds),
                    unseated: false,
                    factoryRawDue))
                {
                    if (factoryFitted && factory != null)
                    {
                        FactoryFitBridge.EnsureRaw(localAppData, current, factory);
                    }

                    if (LogisticsStaff.ReadyDue(current.Day, LastReadyDay))
                    {
                        LastReadyDay = current.Day;
                        PurchasingStaff.Record(
                            localAppData,
                            PurchasingStaff.Ready(
                                current.Day,
                                hq.StreetName ?? "",
                                hq.StreetNumber,
                                BoundCount(binds)));
                    }

                    return;
                }
            }

            var importers = Importers(current.Day);
            var family = Family(current);
            var person = Person(current, hq, Taken(binds));
            var pick = PurchasingStaff.Decide(
                warehouseOwned,
                hqFitted: true,
                hrReady,
                (hq.StreetName ?? "") + " " + hq.StreetNumber.ToString(),
                family,
                importers,
                binds,
                person,
                current.Day,
                hq.StreetName,
                hq.StreetNumber,
                factoryFitted);

            SeatUnseated(localAppData, current, hq);

            if (pick.Step == PurchasingStep.None)
            {
                if (warehouseOwned
                    && hrReady
                    && PurchasingStaff.RetailReady(importers, binds)
                    && LogisticsStaff.ReadyDue(current.Day, LastReadyDay))
                {
                    LastReadyDay = current.Day;
                    PurchasingStaff.Record(
                        localAppData,
                        PurchasingStaff.Ready(
                            current.Day,
                            hq.StreetName ?? "",
                            hq.StreetNumber,
                            BoundCount(binds)));
                }

                return;
            }

            if (pick.Step == PurchasingStep.Order)
            {
                AgencyHireBridge.Ready(localAppData, hq, PurchasingStaff.Skill, "hq-pa", out _);
                return;
            }

            if (pick.Step == PurchasingStep.Bind)
            {
                Bind(localAppData, current, hq, pick);
                return;
            }

            var hired = Hire(localAppData, current, hq, person);
            if (hired == null || string.IsNullOrEmpty(hired.id))
            {
                return;
            }

            hired.assignedAddress = hq.Address;
            var open = HrStaffBridge.OpenDesk(hq);
            var shifted = open.Length > 0 && HrStaffBridge.Seat(hq, hired, open);
            SaveGameManager.MarkChange();
            PurchasingStaff.Record(localAppData, pick.HiredLine);
            PurchasingStaff.Record(
                localAppData,
                PurchasingStaff.Seated(
                    current.Day,
                    hq.StreetName ?? "",
                    hq.StreetNumber,
                    hired.id,
                    shifted,
                    open));
            if (!shifted)
            {
                PurchasingStaff.Record(
                    localAppData,
                    PurchasingStaff.SeatMiss(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        hired.id,
                        "shift=0"));
            }
        }

        public static bool ImporterBound(GameInstance? current)
        {
            return PurchasingStaff.ImporterBound(Binds(current));
        }

        private static void Bind(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            PurchasingPick pick)
        {
            var importer = FindImporter(pick.ImportStreet, pick.ImportNumber);
            if (importer == null || string.IsNullOrEmpty(pick.EmployeeId))
            {
                return;
            }

            var existing = OpenPartnership(current, importer);
            if (existing != null)
            {
                existing.employeeInstanceId = pick.EmployeeId;
                existing.headquartersAddress = hq.Address;
            }
            else
            {
                // ImportManagerDialog.OnImportPartnershipSettingsSet
                // (.decompiled/.../ImportManagerDialog.cs:100-108).
                var partnership = new ImportPartnership
                {
                    importAddress = importer.Address,
                    employeeInstanceId = pick.EmployeeId,
                    headquartersAddress = hq.Address,
                    nextDeliveryDay = DeliveryHelper.GetNextDeliveryDay(),
                };
                current.importPartnerships.Add(partnership);
                GameEvent.Invoke("ba:gameevent_newimportpartnership");
            }

            SaveGameManager.MarkChange();
            PurchasingStaff.Record(localAppData, pick.BoundLine);
            if (pick.ImportNumber == FactoryFit.RawPier)
            {
                var factory = FindOwnedFactory(current);
                if (factory != null && FactoryFitBridge.Fitted(factory))
                {
                    FactoryFitBridge.EnsureRaw(localAppData, current, factory);
                }
            }
        }

        private static BuildingRegistration? FindOwnedFactory(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.Factory)
                {
                    return registration;
                }
            }

            return null;
        }

        private static EmployeeInstance? Hire(
            string localAppData,
            GameInstance current,
            BuildingRegistration hq,
            PurchasingPerson? person)
        {
            if (person != null && !person.Candidate)
            {
                return HrStaffBridge.Find(current, person.Id);
            }

            return AgencyHireBridge.Claim(localAppData, hq, PurchasingStaff.Skill, "hq-pa");
        }

        private static void SeatUnseated(string localAppData, GameInstance current, BuildingRegistration hq)
        {
            if (current.EmployeeInstances == null)
            {
                return;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || !employee.HasSkill(PurchasingStaff.Skill)
                    || !HrStaffBridge.Same(employee.assignedAddress, hq)
                    || employee.IsAssignedToAnyWorkShift())
                {
                    continue;
                }

                var open = HrStaffBridge.OpenDesk(hq);
                var shifted = open.Length > 0 && HrStaffBridge.Seat(hq, employee, open);
                PurchasingStaff.Record(
                    localAppData,
                    PurchasingStaff.Seated(
                        current.Day,
                        hq.StreetName ?? "",
                        hq.StreetNumber,
                        employee.id,
                        shifted,
                        open));
            }
        }

        private static PurchasingPerson? Person(
            GameInstance current,
            BuildingRegistration hq,
            HashSet<string> taken)
        {
            if (current.EmployeeInstances != null)
            {
                EmployeeInstance? unseated = null;
                foreach (var employee in current.EmployeeInstances)
                {
                    if (employee == null
                        || employee.IsCandidate
                        || string.IsNullOrEmpty(employee.id)
                        || taken.Contains(employee.id)
                        || !employee.HasSkill(PurchasingStaff.Skill)
                        || !HrStaffBridge.Same(employee.assignedAddress, hq))
                    {
                        continue;
                    }

                    if (employee.IsAssignedToAnyWorkShift())
                    {
                        return new PurchasingPerson(
                            employee.id,
                            employee.GetSkillValue(PurchasingStaff.Skill),
                            candidate: false,
                            seated: true);
                    }

                    if (unseated == null)
                    {
                        unseated = employee;
                    }
                }

                if (unseated != null)
                {
                    return new PurchasingPerson(
                        unseated.id,
                        unseated.GetSkillValue(PurchasingStaff.Skill),
                        candidate: false,
                        seated: false);
                }
            }

            var candidate = Candidate(current, hq);
            if (candidate == null)
            {
                return null;
            }

            return new PurchasingPerson(
                candidate.id,
                candidate.GetSkillValue(PurchasingStaff.Skill),
                candidate: true,
                seated: false);
        }

        private static EmployeeInstance? Candidate(GameInstance current, BuildingRegistration hq)
        {
            if (current.CandidateEmployeeInstances == null)
            {
                return null;
            }

            foreach (var candidate in current.CandidateEmployeeInstances)
            {
                if (candidate == null
                    || string.IsNullOrEmpty(candidate.id)
                    || !candidate.HasSkill(PurchasingStaff.Skill)
                    || !HrStaffBridge.Same(candidate.assignedAddress, hq)
                    || !AgencyHire.AcceptsSchedule(candidate.demands, AgencyHire.FullTimeOnly(PurchasingStaff.Skill)))
                {
                    continue;
                }

                return candidate;
            }

            return null;
        }

        private static bool HasUnseated(GameInstance current, BuildingRegistration hq)
        {
            if (current.EmployeeInstances == null)
            {
                return false;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || !employee.HasSkill(PurchasingStaff.Skill)
                    || !HrStaffBridge.Same(employee.assignedAddress, hq))
                {
                    continue;
                }

                if (!employee.IsAssignedToAnyWorkShift())
                {
                    return true;
                }
            }

            return false;
        }

        private static List<PurchasingImporter> Importers(int day)
        {
            if (Catalog != null && !PurchasingStaff.CatalogDue(day, CatalogDay))
            {
                return Catalog;
            }

            Catalog = ReadImporters();
            CatalogDay = day;
            return Catalog;
        }

        private static List<PurchasingImporter> ReadImporters()
        {
            var rows = new List<PurchasingImporter>();
            List<BuildingRegistration>? list = null;
            try
            {
                list = BuildingHelper.GetImportExportBuildingRegistrations();
            }
            catch (Exception)
            {
                return rows;
            }

            if (list == null)
            {
                return rows;
            }

            foreach (var registration in list)
            {
                if (registration == null)
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                var raw = false;
                var families = new List<string>();
                try
                {
                    var building = BuildingHelper.GetBuilding(registration.Address);
                    raw = building?.SpecialService != null && building.SpecialService.isRawMaterialsImporter;
                    var settings = building?.SpecialService?.settings as ImportExportSettings;
                    if (settings != null)
                    {
                        foreach (var item in settings.GetItemsAvailable())
                        {
                            var family = Advisor.CargoFamily(item);
                            if ((family == "food" || family == "durables" || family == "specialty")
                                && !families.Contains(family))
                            {
                                families.Add(family);
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }

                rows.Add(new PurchasingImporter(street, number, raw, families));
            }

            return rows;
        }

        private static string Family(GameInstance current)
        {
            var types = new List<string>();
            if (current.BuildingRegistrations == null)
            {
                return "";
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                types.Add(registration.businessTypeName ?? "");
            }

            return PurchasingStaff.Family(types);
        }

        private static List<PurchasingBind> Binds(GameInstance? current)
        {
            var rows = new List<PurchasingBind>();
            if (current?.importPartnerships == null)
            {
                return rows;
            }

            foreach (var partnership in current.importPartnerships)
            {
                if (partnership?.importAddress == null)
                {
                    continue;
                }

                rows.Add(new PurchasingBind(
                    partnership.importAddress.streetName ?? "",
                    partnership.importAddress.streetNumber,
                    partnership.employeeInstanceId ?? ""));
            }

            return rows;
        }

        private static int BoundCount(List<PurchasingBind> binds)
        {
            var count = 0;
            foreach (var bind in binds)
            {
                if (bind.EmployeeId.Length > 0 && bind.Street.Length > 0 && bind.Number > 0)
                {
                    count++;
                }
            }

            return count;
        }

        private static HashSet<string> Taken(List<PurchasingBind> binds)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var bind in binds)
            {
                if (bind.EmployeeId.Length > 0)
                {
                    ids.Add(bind.EmployeeId);
                }
            }

            return ids;
        }

        private static bool WarehouseOwned(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return false;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.Warehouse)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HrReady(GameInstance current, BuildingRegistration hq)
        {
            if (current.hrManagerPlans != null)
            {
                foreach (var plan in current.hrManagerPlans)
                {
                    if (plan != null
                        && plan.headquartersAddress == hq.Address
                        && !string.IsNullOrEmpty(plan.assignedEmployeeId))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static BuildingRegistration? FindImporter(string street, int number)
        {
            foreach (var registration in BuildingHelper.GetImportExportBuildingRegistrations())
            {
                if (registration != null
                    && registration.StreetName == street
                    && registration.StreetNumber == number)
                {
                    return registration;
                }
            }

            return null;
        }

        private static ImportPartnership? OpenPartnership(GameInstance current, BuildingRegistration importer)
        {
            foreach (var partnership in current.importPartnerships)
            {
                if (partnership?.importAddress == null)
                {
                    continue;
                }

                if (partnership.importAddress.streetName == importer.StreetName
                    && partnership.importAddress.streetNumber == importer.StreetNumber
                    && string.IsNullOrEmpty(partnership.employeeInstanceId))
                {
                    return partnership;
                }
            }

            return null;
        }
    }
}
