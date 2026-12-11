using System.Collections.Generic;
using BigAmbitions.Items;
using Blueprints;
using BusinessLayoutSets;
using LayoutItem = BusinessLayoutSets.Item;
using UnityEngine;

namespace ChaoticCEO
{
    public static class DeliveryPadBridge
    {
        public static bool HasNonPadItems(BuildingRegistration? building)
        {
            if (building?.itemInstances == null)
            {
                return false;
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item != null
                    && string.IsNullOrEmpty(item.parentId)
                    && item.itemName != DeliveryPad.Spot
                    && item.itemName != DeliveryPad.Truck)
                {
                    return true;
                }
            }

            return false;
        }

        public static int Trim(BuildingRegistration building)
        {
            if (building?.itemInstances == null || !DeliveryPad.Copies(building.businessTypeName))
            {
                return 0;
            }

            var placed = new List<ItemInstance>();
            var names = new List<string?>();
            foreach (var item in building.itemInstances.Values)
            {
                if (item == null || !string.IsNullOrEmpty(item.parentId))
                {
                    continue;
                }

                placed.Add(item);
                names.Add(item.itemName);
            }

            var drop = DeliveryPad.Drop(names);
            if (drop.Length == 0)
            {
                return 0;
            }

            var removed = 0;
            foreach (var index in drop)
            {
                if (index < 0 || index >= placed.Count)
                {
                    continue;
                }

                var item = placed[index];
                Hide(building, item);
                building.RemoveItemInstanceFromBuilding(item, true);
                removed++;
            }

            if (removed > 0)
            {
                SaveGameManager.MarkChange();
            }

            return removed;
        }

        public static void Ensure(
            BuildingRegistration building,
            out int spots,
            out int trucks,
            out int dropped,
            out int placed,
            out bool fromBlueprint)
        {
            spots = 0;
            trucks = 0;
            dropped = 0;
            placed = 0;
            fromBlueprint = false;
            if (building?.itemInstances == null || !DeliveryPad.Copies(building.businessTypeName))
            {
                return;
            }

            if (!Plan(building, out var spot, out var truck))
            {
                return;
            }

            fromBlueprint = true;

            var liveSpot = Find(building, DeliveryPad.Spot);
            var liveTruck = Find(building, DeliveryPad.Truck);
            if (Count(building, DeliveryPad.Spot) == 1
                && Count(building, DeliveryPad.Truck) == 1
                && liveSpot != null
                && liveTruck != null
                && DeliveryPad.Near(liveSpot.position.x, liveSpot.position.z, spot.X, spot.Z)
                && DeliveryPad.Near(liveTruck.position.x, liveTruck.position.z, truck.X, truck.Z))
            {
                spots = 1;
                trucks = 1;
                return;
            }

            dropped = RemovePads(building);
            if (Place(building, DeliveryPad.Spot, spot.X, spot.Y, spot.Z, spot.Yaw))
            {
                placed++;
            }

            if (Place(building, DeliveryPad.Truck, truck.X, truck.Y, truck.Z, truck.Yaw))
            {
                placed++;
            }

            spots = Count(building, DeliveryPad.Spot);
            trucks = Count(building, DeliveryPad.Truck);
            if (placed > 0)
            {
                SaveGameManager.MarkChange();
            }
        }

        private readonly struct Pose
        {
            public Pose(float x, float y, float z, float yaw)
            {
                X = x;
                Y = y;
                Z = z;
                Yaw = yaw;
            }

            public float X { get; }

            public float Y { get; }

            public float Z { get; }

            public float Yaw { get; }
        }

        private static bool Plan(BuildingRegistration building, out Pose spot, out Pose truck)
        {
            spot = default;
            truck = default;
            if (string.IsNullOrEmpty(building.Layout))
            {
                return false;
            }

            BusinessLayoutSet? set;
            try
            {
                set = BusinessLayoutSetHelper.GetOrLoadBusinessLayoutSet(
                    building.businessTypeName,
                    new BuildingSizeInfo(building),
                    building.Layout,
                    false);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "DeliveryPadBridge.Plan", building.Layout);
                return false;
            }

            if (set?.Items == null)
            {
                return false;
            }

            LayoutItem? layoutSpot = null;
            LayoutItem? layoutTruck = null;
            foreach (var item in set.Items)
            {
                if (item == null)
                {
                    continue;
                }

                if (item.itemName == DeliveryPad.Spot)
                {
                    layoutSpot ??= item;
                }
                else if (item.itemName == DeliveryPad.Truck)
                {
                    layoutTruck ??= item;
                }
            }

            if (layoutSpot == null || layoutTruck == null || !Anchor(building, set.Items, out var layoutAnchor, out var liveAnchor, out var yaw))
            {
                return false;
            }

            spot = PoseOf(layoutSpot, layoutAnchor, liveAnchor, yaw);
            truck = PoseOf(layoutTruck, layoutAnchor, liveAnchor, yaw);
            return true;
        }

        private static Pose PoseOf(LayoutItem layout, LayoutItem layoutAnchor, ItemInstance liveAnchor, float buildingYaw)
        {
            DeliveryPad.Install(
                hasLayoutPad: true,
                layout.position.x,
                layout.position.z,
                layoutAnchor.position.x,
                layoutAnchor.position.z,
                liveAnchor.position.x,
                liveAnchor.position.z,
                buildingYaw,
                out var x,
                out var z);
            var y = liveAnchor.position.y + (layout.position.y - layoutAnchor.position.y);
            var rot = layout.rotation;
            var yaw = DeliveryPad.Yaw(rot.w, rot.x, rot.y, rot.z) + buildingYaw;
            return new Pose(x, y, z, yaw);
        }

        private static bool Anchor(
            BuildingRegistration building,
            List<LayoutItem> items,
            out LayoutItem layoutAnchor,
            out ItemInstance liveAnchor,
            out float buildingYaw)
        {
            layoutAnchor = null!;
            liveAnchor = null!;
            buildingYaw = 0f;
            var names = new[] { "ba:itemname_treadmill", "ba:itemname_storageshelf", "ba:itemname_bench01", "ba:itemname_drinksfridge" };
            LayoutItem? firstLayout = null;
            ItemInstance? firstLive = null;
            LayoutItem? secondLayout = null;
            ItemInstance? secondLive = null;
            var seen = new HashSet<string>();
            foreach (var name in names)
            {
                Consider(building, items, name, seen, ref firstLayout, ref firstLive, ref secondLayout, ref secondLive);
            }

            foreach (var item in items)
            {
                if (secondLayout != null || item == null)
                {
                    continue;
                }

                Consider(building, items, item.itemName, seen, ref firstLayout, ref firstLive, ref secondLayout, ref secondLive);
            }

            if (firstLayout == null || firstLive == null)
            {
                return false;
            }

            layoutAnchor = firstLayout;
            liveAnchor = firstLive;
            if (secondLayout != null && secondLive != null)
            {
                buildingYaw = DeliveryPad.BuildingYaw(
                    firstLayout.position.x,
                    firstLayout.position.z,
                    secondLayout.position.x,
                    secondLayout.position.z,
                    firstLive.position.x,
                    firstLive.position.z,
                    secondLive.position.x,
                    secondLive.position.z);
            }

            return true;
        }

        private static void Consider(
            BuildingRegistration building,
            List<LayoutItem> items,
            string? name,
            HashSet<string> seen,
            ref LayoutItem? firstLayout,
            ref ItemInstance? firstLive,
            ref LayoutItem? secondLayout,
            ref ItemInstance? secondLive)
        {
            if (string.IsNullOrEmpty(name) || name == DeliveryPad.Spot || name == DeliveryPad.Truck || !seen.Add(name))
            {
                return;
            }

            if (!Unique(building, items, name, out var layout, out var live))
            {
                return;
            }

            if (firstLayout == null)
            {
                firstLayout = layout;
                firstLive = live;
                return;
            }

            secondLayout ??= layout;
            secondLive ??= live;
        }

        private static bool Unique(BuildingRegistration building, List<LayoutItem> items, string name, out LayoutItem layout, out ItemInstance live)
        {
            layout = null!;
            live = null!;
            var layoutCount = 0;
            LayoutItem? found = null;
            foreach (var item in items)
            {
                if (item == null || item.itemName != name)
                {
                    continue;
                }

                layoutCount++;
                found ??= item;
            }

            var liveItem = Find(building, name);
            if (layoutCount != 1 || found == null || liveItem == null || Count(building, name) != 1)
            {
                return false;
            }

            layout = found;
            live = liveItem;
            return true;
        }

        private static int RemovePads(BuildingRegistration building)
        {
            var doomed = new List<ItemInstance>();
            if (building.itemInstances == null)
            {
                return 0;
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item == null || !string.IsNullOrEmpty(item.parentId))
                {
                    continue;
                }

                if (item.itemName == DeliveryPad.Spot || item.itemName == DeliveryPad.Truck)
                {
                    doomed.Add(item);
                }
            }

            foreach (var item in doomed)
            {
                Hide(building, item);
                building.RemoveItemInstanceFromBuilding(item, true);
            }

            return doomed.Count;
        }

        private static ItemInstance? Find(BuildingRegistration building, string name)
        {
            if (building.itemInstances == null)
            {
                return null;
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item != null && string.IsNullOrEmpty(item.parentId) && item.itemName == name)
                {
                    return item;
                }
            }

            return null;
        }

        private static int Count(BuildingRegistration building, string name)
        {
            var count = 0;
            if (building.itemInstances == null)
            {
                return 0;
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item != null && string.IsNullOrEmpty(item.parentId) && item.itemName == name)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool Place(BuildingRegistration building, string itemName, float x, float y, float z, float yaw)
        {
            try
            {
                var placed = ItemHelper.InitializeNewInstance(itemName);
                if (placed == null)
                {
                    return false;
                }

                placed.position = new SerializableVector3(x, y, z);
                placed.yRotation = yaw;
                building.AddItemInstanceToBuilding(placed);
                Nudge(building, placed);
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "DeliveryPadBridge.Place", itemName);
                return false;
            }
        }

        private static void Nudge(BuildingRegistration building, ItemInstance placed)
        {
            var manager = InstanceBehavior<BuildingManager>.Instance;
            if (!BuildingManager.IsInsideBuilding || manager == null || manager.buildingRegistration != building)
            {
                return;
            }

            var all = manager.allItemControllers;
            if (all == null)
            {
                return;
            }

            for (var i = 0; i < all.Count; i++)
            {
                var controller = all[i];
                if (controller == null || controller.ItemInstance != placed)
                {
                    continue;
                }

                controller.transform.position = new Vector3(placed.position.x, placed.position.y, placed.position.z);
                controller.transform.rotation = Quaternion.Euler(0f, placed.yRotation, 0f);
                controller.OnItemPositionUpdated();
                return;
            }
        }

        private static void Hide(BuildingRegistration building, ItemInstance item)
        {
            var manager = InstanceBehavior<BuildingManager>.Instance;
            if (!BuildingManager.IsInsideBuilding || manager == null || manager.buildingRegistration != building)
            {
                return;
            }

            var all = manager.allItemControllers;
            if (all == null)
            {
                return;
            }

            for (var i = all.Count - 1; i >= 0; i--)
            {
                var controller = all[i];
                if (controller == null || controller.ItemInstance != item)
                {
                    continue;
                }

                all.RemoveAt(i);
                UnityEngine.Object.Destroy(controller.gameObject);
            }
        }
    }
}
