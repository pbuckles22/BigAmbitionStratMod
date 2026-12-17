using System.Collections.Generic;
using BigAmbitions.DayNightCycle;
using Blueprints;
using BusinessLayoutSets;

namespace ChaoticCEO
{
    public static class StarterBridge
    {
        /// <summary>
        /// LoadBusinessLayoutSet must not swap BuildingManager.buildingRegistration (black/fade harvest).
        /// </summary>
        public const bool AllowRegistrationSwap = false;

        public static bool Inside(BuildingRent rent)
        {
            if (rent == null || !rent.Rented)
            {
                return false;
            }

            var manager = InstanceBehavior<BuildingManager>.Instance;
            var registration = manager == null ? null : manager.buildingRegistration;
            return registration != null
                && registration.StreetName == rent.Street
                && registration.StreetNumber == rent.Number;
        }

        public static bool InsideReady(
            bool isInsideBuilding,
            bool insideRent,
            bool loadFlag,
            bool screenUp)
        {
            return isInsideBuilding
                && insideRent
                && TimeAdvance.CityReady(loadFlag, screenUp);
        }

        /// <summary>
        /// Empty when InsideReady. Mid-fade / load screen → transition. Else not-inside.
        /// </summary>
        public static string HoldSlug(
            bool isInsideBuilding,
            bool insideRent,
            bool loadFlag,
            bool screenUp)
        {
            if (InsideReady(isInsideBuilding, insideRent, loadFlag, screenUp))
            {
                return "";
            }

            if (isInsideBuilding && insideRent && !TimeAdvance.CityReady(loadFlag, screenUp))
            {
                return "transition";
            }

            return "not-inside";
        }

        public static bool InsideReady(BuildingRent rent)
        {
            return string.IsNullOrEmpty(HoldSlug(rent));
        }

        public static string HoldSlug(BuildingRent rent)
        {
            var loadFlag = false;
            var screenUp = false;
            try
            {
                loadFlag = UI.Load.LoadScene.isLoading;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StarterBridge.InsideReady.1", "");
                loadFlag = true;
            }

            try
            {
                screenUp = InstanceBehavior<UI.Load.LoadingScreen>.Instance != null;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StarterBridge.InsideReady.2", "");
                screenUp = true;
            }

            return HoldSlug(
                BuildingManager.IsInsideBuilding,
                Inside(rent),
                loadFlag,
                screenUp);
        }

        public static bool Landed(bool typeLanded, bool hasItems)
        {
            return typeLanded && hasItems;
        }

        public static bool TypeLanded(BuildingRegistration registration, StarterPick pick)
        {
            return registration != null
                && pick != null
                && pick.BusinessType.Length > 0
                && pick.BusinessType != BusinessTypes.Empty
                && registration.businessTypeName == pick.BusinessType;
        }

        public static IReadOnlyList<StarterOffer> Offers(BuildingRegistration registration)
        {
            var offers = new List<StarterOffer>();
            if (registration == null)
            {
                return offers;
            }

            var building = registration.BuildingCached ?? Helpers.BuildingHelper.GetBuilding(registration.Address);
            var buildingType = building?.BuildingType ?? "";
            var size = new BuildingSizeInfo(registration);
            BusinessLayoutSetHelper.GetAllBusinessLayoutSets();
            foreach (var offer in Starter.Catalog())
            {
                if (!Starter.BuildingTypeMatches(
                    buildingType,
                    BusinessTypeBridge.SuitableBuildingType(offer.BusinessType)))
                {
                    continue;
                }

                if (BusinessLayoutSetHelper.GetOrLoadBusinessLayoutSet(
                    offer.BusinessType,
                    size,
                    offer.Layout,
                    false) != null)
                {
                    offers.Add(offer);
                }
            }

            return offers;
        }

        public static bool Live(BuildingRegistration registration, StarterPick pick)
        {
            return Live(registration, pick, entered: true, insideReady: true);
        }

        public static bool Live(
            BuildingRegistration registration,
            StarterPick pick,
            bool entered,
            bool insideReady)
        {
            if (registration == null || pick == null || !pick.Loaded)
            {
                return false;
            }

            if (entered && !insideReady)
            {
                return false;
            }

            if (!Stamp(registration, pick))
            {
                return false;
            }

            if (!entered)
            {
                if (RemoteLayout.Decide(StoreOpsBridge.HasItems(registration), TypeLanded(registration, pick)) == "insert")
                {
                    Insert(registration, pick);
                }

                return TypeLanded(registration, pick);
            }

            try
            {
                _ = AllowRegistrationSwap;
                BusinessLayoutSetHelper.LoadBusinessLayoutSet(pick.Layout);
                return Landed(
                    TypeLanded(registration, pick),
                    StoreOpsBridge.HasItems(registration));
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StarterBridge.Live.1", "");
                return false;
            }
        }

        public static bool Insert(BuildingRegistration registration, StarterPick pick)
        {
            if (registration == null || pick == null || !pick.Loaded)
            {
                return false;
            }

            if (StoreOpsBridge.HasItems(registration))
            {
                return true;
            }

            try
            {
                var size = new BuildingSizeInfo(registration);
                var set = BusinessLayoutSetHelper.GetOrLoadBusinessLayoutSet(
                    pick.BusinessType,
                    size,
                    pick.Layout,
                    false);
                if (set == null)
                {
                    return false;
                }

                BusinessLayoutSetHelper.InsertLayoutSet(registration, set, false, false);
                DeliveryPadBridge.Trim(registration);
                return StoreOpsBridge.HasItems(registration);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StarterBridge.Insert.1", "");
                return false;
            }
        }

        public static bool NameIfBlank(string? localAppData, int day, BuildingRegistration registration)
        {
            if (registration == null
                || registration.businessTypeName != BusinessTypes.Headquarters
                || !string.IsNullOrEmpty(registration.BusinessName))
            {
                return false;
            }

            var name = Starter.BusinessName(
                registration.businessTypeName,
                registration.Neighborhood,
                registration.StreetName,
                registration.StreetNumber);
            if (name.Length == 0)
            {
                return false;
            }

            registration.BusinessName = name;
            Starter.RecordName(localAppData ?? "", day, registration.StreetName, registration.StreetNumber, name);
            SaveGameManager.MarkChange();
            return true;
        }

        private static bool Stamp(BuildingRegistration registration, StarterPick pick)
        {
            try
            {
                var name = Starter.BusinessName(
                    pick.BusinessType,
                    registration.Neighborhood,
                    registration.StreetName,
                    registration.StreetNumber);
                var stored = name.Length == 0 ? pick.Name : name;
                registration.BusinessName = stored;
                registration.businessTypeName = pick.BusinessType;
                registration.Layout = pick.Layout;
                var hours = SchedulePolicy.ForBusiness(pick.BusinessType, 1);
                registration.scheduleDays = Week(hours);
                registration.TemporarilyClose(!SchedulePolicy.AcceptsCustomers(hours, false));
                var current = SaveGameManager.Current;
                if (current != null)
                {
                    registration.creationDay = current.Day;
                    Starter.RecordName(
                        System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                        current.Day,
                        registration.StreetName,
                        registration.StreetNumber,
                        stored);
                }

                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "StarterBridge.Stamp.1", "");
                return false;
            }
        }

        private static List<ScheduleDay> Week(ScheduleTemplate template)
        {
            var ordered = new[]
            {
                DayOfWeekOrdered.Monday,
                DayOfWeekOrdered.Tuesday,
                DayOfWeekOrdered.Wednesday,
                DayOfWeekOrdered.Thursday,
                DayOfWeekOrdered.Friday,
                DayOfWeekOrdered.Saturday,
                DayOfWeekOrdered.Sunday,
            };
            var days = new List<ScheduleDay>();
            for (var i = 0; i < ordered.Length; i++)
            {
                days.Add(Day(
                    ordered[i],
                    template.OpenHour,
                    template.CloseHour,
                    template.IsDayOpen(i)));
            }

            return days;
        }

        private static ScheduleDay Day(DayOfWeekOrdered day, int openFrom, int openTo, bool open)
        {
            return new ScheduleDay
            {
                day = day,
                isOpen = open,
                openingHourSlots = new List<OpeningHourSlot>
                {
                    new OpeningHourSlot(openFrom, openTo),
                },
            };
        }
    }
}
