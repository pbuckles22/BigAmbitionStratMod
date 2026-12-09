using System;
using System.Collections.Generic;
using System.Linq;
using Buildings;
using Helpers;

namespace ChaoticCEO
{
    public static class RuntimeDataBridge
    {
        public static RuntimeDataSnapshot ReadLive()
        {
            var businessTypes = ReadBusinessTypes();
            var buildingTypes = ReadBuildingTypes();
            var neighborhoods = ReadNeighborhoods();
            return new RuntimeDataSnapshot(
                LoadLog.Version,
                LoadLog.PinnedBuild,
                businessTypes,
                buildingTypes,
                neighborhoods);
        }

        public static string Dump(string localAppData, string? outputPath = null)
        {
            var resolved = RuntimeDataDump.ResolvePath(
                localAppData,
                outputPath,
                Environment.GetEnvironmentVariable(RuntimeDataDump.EnvPathVar));
            var snapshot = ReadLive();
            return RuntimeDataDump.Write(resolved, localAppData, snapshot);
        }

        private static List<RuntimeBusinessTypeDto> ReadBusinessTypes()
        {
            var result = new List<RuntimeBusinessTypeDto>();
            var names = BusinessTypeHelper.BusinessTypeNames;
            if (names == null)
            {
                return result;
            }

            foreach (var name in names.OrderBy(n => n, StringComparer.Ordinal))
            {
                var data = BusinessTypeHelper.GetData(name);
                if (data == null)
                {
                    continue;
                }

                var primary = BusinessTypeHelper.GetPrimaryProducts(name)
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .ToArray();
                var all = BusinessTypeHelper.GetAllProducts(name)
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .ToArray();
                var skills = (data.employeePrimarySkills ?? Array.Empty<string>())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .OrderBy(s => s, StringComparer.Ordinal)
                    .ToArray();

                result.Add(new RuntimeBusinessTypeDto(
                    data.businessTypeName ?? name,
                    BusinessTypeBridge.SuitableBuildingType(name),
                    data.courseRequired.ToString(),
                    data.spawnCustomers,
                    data.hasEntranceFee,
                    data.defaultEntranceFee ?? "",
                    primary,
                    all,
                    skills));
            }

            return result;
        }

        private static List<RuntimeBuildingTypeDto> ReadBuildingTypes()
        {
            var result = new List<RuntimeBuildingTypeDto>();
            var dict = BuildingTypeHelper.BuildingTypes;
            if (dict == null)
            {
                return result;
            }

            foreach (var kv in dict.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                var data = kv.Value;
                if (data == null)
                {
                    continue;
                }

                var available = (data.availableBusinessTypes ?? Array.Empty<string>())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .OrderBy(s => s, StringComparer.Ordinal)
                    .ToArray();
                var skills = (data.requiredBuildingSkills ?? Array.Empty<string>())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .OrderBy(s => s, StringComparer.Ordinal)
                    .ToArray();

                result.Add(new RuntimeBuildingTypeDto(
                    data.buildingType ?? kv.Key,
                    data.hasCityMapFilter,
                    available,
                    data.buildingPriceMultiplier,
                    data.buildingPriceMultiplierForRent,
                    data.daysToCalculateDeposit,
                    skills,
                    data.NeedsCleaning));
            }

            return result;
        }

        private static List<string> ReadNeighborhoods()
        {
            var list = NeighborhoodHelper.Neighborhoods;
            if (list == null)
            {
                return new List<string>();
            }

            return list
                .Where(n => !string.IsNullOrEmpty(n))
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();
        }
    }
}
