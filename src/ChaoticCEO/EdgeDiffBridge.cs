using System;
using System.Collections.Generic;

namespace ChaoticCEO
{
    // 10.6a.4h. Reads live edges around each ConnectBridge mutator. A capture
    // failure drops the record and never interrupts the mutation.
    public static partial class ConnectBridge
    {
        private static EdgeBatch? Batch;
        private static HashSet<string> HubIds = new HashSet<string>(StringComparer.Ordinal);

        private static void Begin(GameInstance current, string entry, string phase = "restock")
        {
            Batch = null;
            try
            {
                HubIds = new HashSet<string>(StringComparer.Ordinal);
                if (current.BuildingRegistrations != null)
                {
                    foreach (var building in current.BuildingRegistrations)
                    {
                        if (building != null && building.RentedByPlayer && building.businessTypeName == GameIds.BusinessWarehouse)
                        {
                            HubIds.Add(Place(building));
                        }
                    }
                }

                Batch = new EdgeBatch(current.Day, current.Hour, phase, entry, EdgeDiff.Memory);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "ConnectBridge.Begin.1", "");
            }
        }

        private static void End(string? localAppData)
        {
            var batch = Batch;
            Batch = null;
            try
            {
                batch?.Flush(localAppData);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "ConnectBridge.End.1", "");
            }
        }

        private static int Diff(string mutator, List<Edge>? before, List<Edge>? after, string gate)
        {
            if (Batch == null || before == null || after == null)
            {
                return 0;
            }

            return Batch.Record(mutator, before, after, gate);
        }

        private static string KindTo(string to)
        {
            return HubIds.Contains(to) ? EdgeDiff.HubToHub : EdgeDiff.HubToStore;
        }

        private static List<Edge>? Edges(GameInstance current, string? onlyTo, string? onlyItem)
        {
            if (Batch == null)
            {
                return null;
            }

            try
            {
                var edges = new List<Edge>();
                if (current.logisticsManagerPlans == null)
                {
                    return edges;
                }

                foreach (var plan in current.logisticsManagerPlans)
                {
                    if (plan?.destinations == null || plan.targetAddress == null)
                    {
                        continue;
                    }

                    var from = Place(plan.targetAddress);
                    for (var index = 0; index < plan.destinations.Count; index++)
                    {
                        var destination = plan.destinations[index];
                        if (destination?.deliveryTargetAddress == null || destination.stockTargets == null)
                        {
                            continue;
                        }

                        var to = Place(destination.deliveryTargetAddress);
                        if (onlyTo != null && to != onlyTo)
                        {
                            continue;
                        }

                        var kind = plan.isFactory ? EdgeDiff.FactoryOut : KindTo(to);
                        foreach (var row in destination.stockTargets)
                        {
                            if (row == null || string.IsNullOrEmpty(row.itemName) || (onlyItem != null && row.itemName != onlyItem))
                            {
                                continue;
                            }

                            edges.Add(new Edge(from, to, row.itemName, row.targetAmount, index + 1, kind));
                        }
                    }
                }

                return edges;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "ConnectBridge.Edges.1", "");
                return null;
            }
        }

        private static List<Edge>? ContractEdges(GameInstance current, string street, int number, string item)
        {
            if (Batch == null)
            {
                return null;
            }

            try
            {
                var edges = new List<Edge>();
                if (current.DeliveryContracts == null)
                {
                    return edges;
                }

                foreach (var contract in current.DeliveryContracts)
                {
                    if (contract?.items == null
                        || contract.businessAddress == null
                        || contract.wholesaleAddress == null
                        || contract.businessAddress.streetName != street
                        || contract.businessAddress.streetNumber != number)
                    {
                        continue;
                    }

                    foreach (var row in contract.items)
                    {
                        if (row != null && row.itemName == item)
                        {
                            edges.Add(new Edge(
                                Place(contract.wholesaleAddress),
                                Place(contract.businessAddress),
                                item,
                                row.amount,
                                0,
                                EdgeDiff.Wholesaler,
                                contract.nextDeliveryDay));
                        }
                    }
                }

                return edges;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "ConnectBridge.ContractEdges.1", "");
                return null;
            }
        }
    }
}
