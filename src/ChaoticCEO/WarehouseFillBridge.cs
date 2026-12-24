using System;
using System.Collections.Generic;
using BigAmbitions.Items;
using Buildings;
using Entities;
using Helpers;
using UI.Smartphone.Apps.Contacts;
using Vehicles;
using Vehicles.VehicleTypes;

namespace ChaoticCEO
{
    public static class WarehouseFillBridge
    {
        public static bool Live(
            GameInstance current,
            Warehouse warehouse,
            bool warehouseFitted,
            decimal cash,
            decimal reserve,
            out int filledSlots,
            out string reason)
        {
            filledSlots = 0;
            reason = "";
            if (current == null || warehouse == null || warehouse.vehicleSlots == null)
            {
                reason = "no-lot";
                return false;
            }

            try
            {
                filledSlots = CountFilled(warehouse);
                AssignReady(current, warehouse);
                filledSlots = CountFilled(warehouse);

                var pending = CountPending(current, warehouse);
                var vehicleType = VehicleTierBridge.NextVehicleType(warehouse);
                var truckPrice = TruckPrice(vehicleType);
                var deliveryFee = DeliveryFee();
                var open = 0;
                for (var i = 0; i < warehouse.vehicleSlots.Count; i++)
                {
                    var slot = warehouse.vehicleSlots[i];
                    if (slot == null || !string.IsNullOrEmpty(slot.vehicleInstanceId))
                    {
                        continue;
                    }

                    if (open < pending)
                    {
                        open++;
                        continue;
                    }

                    vehicleType = VehicleTierBridge.NextVehicleType(warehouse);
                    truckPrice = TruckPrice(vehicleType);
                    var driverSkill = VehicleTierBridge.NextDriverSkill(warehouse);
                    var heldCash = cash - (pending * WarehouseFill.Cost(truckPrice, deliveryFee));
                    if (vehicleType.Length == 0
                        || !VehicleTier.ShouldOrder(
                            warehouseFitted,
                            slotFilled: false,
                            pending: false,
                            heldCash,
                            reserve,
                            driverSkill))
                    {
                        if (!warehouseFitted)
                        {
                            reason = "unfitted";
                        }
                        else if (vehicleType.Length == 0)
                        {
                            reason = VehicleTierBridge.CountHired(warehouse) <= 0 ? "driver" : "skill";
                        }
                        else if (!WarehouseFill.Afford(
                            WarehouseFill.Cost(truckPrice, deliveryFee),
                            heldCash,
                            reserve))
                        {
                            reason = "cash";
                        }

                        return filledSlots > 0;
                    }

                    if (!Order(warehouse, vehicleType))
                    {
                        reason = "order";
                        return filledSlots > 0;
                    }

                    pending++;
                    open++;
                }

                filledSlots = CountFilled(warehouse);
                return true;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "WarehouseFillBridge.Live.1", "");
                reason = "fill";
                return false;
            }
        }

        public static int CountFilled(Warehouse? warehouse)
        {
            var filled = 0;
            if (warehouse?.vehicleSlots == null)
            {
                return filled;
            }

            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot != null && !string.IsNullOrEmpty(slot.vehicleInstanceId))
                {
                    filled++;
                }
            }

            return filled;
        }

        public static decimal TruckPrice()
        {
            return TruckPrice(WarehouseFill.VehicleType);
        }

        public static decimal TruckPrice(string? vehicleType)
        {
            var type = VehicleTypeHelper.GetVehicleType(
                string.IsNullOrEmpty(vehicleType) ? WarehouseFill.VehicleType : vehicleType);
            if (type != null && type.price > 0f)
            {
                return (decimal)type.price;
            }

            var catalog = VehicleTier.Price(vehicleType);
            return catalog > 0m ? catalog : WarehouseFill.CatalogPrice;
        }

        public static decimal DeliveryFee()
        {
            var store = FindStore();
            if (store?.Address != null)
            {
                var settings = VehicleDeliveryHelper.GetVehicleStoreSettings(store.Address);
                if (settings != null && settings.deliveryPrice > 0f)
                {
                    return (decimal)settings.deliveryPrice;
                }
            }

            return WarehouseFill.DeliveryFee;
        }

        private static void AssignReady(GameInstance current, Warehouse warehouse)
        {
            if (current.VehicleInstances == null || warehouse.vehicleSlots == null)
            {
                return;
            }

            var taken = new HashSet<string>();
            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot != null && !string.IsNullOrEmpty(slot.vehicleInstanceId))
                {
                    taken.Add(slot.vehicleInstanceId);
                }
            }

            foreach (var slot in warehouse.vehicleSlots)
            {
                if (slot == null || !string.IsNullOrEmpty(slot.vehicleInstanceId))
                {
                    continue;
                }

                var vehicle = FindReady(current, warehouse, taken);
                if (vehicle == null || !WarehouseFill.ShouldAssign(slotFilled: false, vehicleReady: true))
                {
                    continue;
                }

                slot.AssignVehicle(vehicle);
                taken.Add(vehicle.id);
            }
        }

        private static VehicleInstance? FindReady(
            GameInstance current,
            Warehouse warehouse,
            HashSet<string> taken)
        {
            foreach (var vehicle in current.VehicleInstances)
            {
                if (vehicle == null
                    || string.IsNullOrEmpty(vehicle.id)
                    || taken.Contains(vehicle.id)
                    || vehicle.streetName != warehouse.StreetName
                    || vehicle.streetNumber != warehouse.StreetNumber)
                {
                    continue;
                }

                return vehicle;
            }

            return null;
        }

        public static int CountPending(GameInstance current, Warehouse warehouse)
        {
            var pending = 0;
            if (current == null
                || warehouse == null
                || current.vehicleDeliveryContracts == null
                || warehouse.Address == null)
            {
                return pending;
            }

            foreach (var contract in current.vehicleDeliveryContracts)
            {
                if (contract?.deliveryAddress != null
                    && contract.deliveryAddress.streetName == warehouse.Address.streetName
                    && contract.deliveryAddress.streetNumber == warehouse.Address.streetNumber)
                {
                    pending++;
                }
            }

            return pending;
        }

        private static bool Order(Warehouse warehouse, string? vehicleType)
        {
            var type = VehicleTypeHelper.GetVehicleType(
                string.IsNullOrEmpty(vehicleType) ? WarehouseFill.VehicleType : vehicleType);
            var store = FindStore();
            if (type == null || store == null || warehouse.Address == null)
            {
                return false;
            }

            var contact = Contact.GetContact(store, ContactCategoryName.FurnitureAndEquipment);
            if (contact == null)
            {
                return false;
            }

            var sale = new ContractVehicleForSale(type, null);
            sale.Order(warehouse.Address, contact, false);
            SaveGameManager.MarkChange();
            return true;
        }

        private static BuildingRegistration? FindStore()
        {
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.StreetName == WarehouseFill.StoreStreet
                    && registration.StreetNumber == WarehouseFill.StoreNumber)
                {
                    return registration;
                }
            }

            return BuildingHelper.GetBuildingRegistration(
                new Address(WarehouseFill.StoreStreet, WarehouseFill.StoreNumber));
        }
    }
}
