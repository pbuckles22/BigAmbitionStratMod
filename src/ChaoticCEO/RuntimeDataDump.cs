using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ChaoticCEO
{
    public sealed class RuntimeBusinessTypeDto
    {
        public string Name { get; }
        public string SuitableBuildingType { get; }
        public string CourseRequired { get; }
        public bool SpawnCustomers { get; }
        public bool HasEntranceFee { get; }
        public string DefaultEntranceFee { get; }
        public IReadOnlyList<string> PrimaryProducts { get; }
        public IReadOnlyList<string> AllProducts { get; }
        public IReadOnlyList<string> EmployeePrimarySkills { get; }

        public RuntimeBusinessTypeDto(
            string name,
            string suitableBuildingType,
            string courseRequired,
            bool spawnCustomers,
            bool hasEntranceFee,
            string defaultEntranceFee,
            IReadOnlyList<string> primaryProducts,
            IReadOnlyList<string> allProducts,
            IReadOnlyList<string> employeePrimarySkills)
        {
            Name = name ?? "";
            SuitableBuildingType = suitableBuildingType ?? "";
            CourseRequired = courseRequired ?? "";
            SpawnCustomers = spawnCustomers;
            HasEntranceFee = hasEntranceFee;
            DefaultEntranceFee = defaultEntranceFee ?? "";
            PrimaryProducts = primaryProducts ?? Array.Empty<string>();
            AllProducts = allProducts ?? Array.Empty<string>();
            EmployeePrimarySkills = employeePrimarySkills ?? Array.Empty<string>();
        }
    }

    public sealed class RuntimeBuildingTypeDto
    {
        public string BuildingType { get; }
        public bool HasCityMapFilter { get; }
        public IReadOnlyList<string> AvailableBusinessTypes { get; }
        public float BuildingPriceMultiplier { get; }
        public float BuildingPriceMultiplierForRent { get; }
        public int DaysToCalculateDeposit { get; }
        public IReadOnlyList<string> RequiredBuildingSkills { get; }
        public bool NeedsCleaning { get; }

        public RuntimeBuildingTypeDto(
            string buildingType,
            bool hasCityMapFilter,
            IReadOnlyList<string> availableBusinessTypes,
            float buildingPriceMultiplier,
            float buildingPriceMultiplierForRent,
            int daysToCalculateDeposit,
            IReadOnlyList<string> requiredBuildingSkills,
            bool needsCleaning)
        {
            BuildingType = buildingType ?? "";
            HasCityMapFilter = hasCityMapFilter;
            AvailableBusinessTypes = availableBusinessTypes ?? Array.Empty<string>();
            BuildingPriceMultiplier = buildingPriceMultiplier;
            BuildingPriceMultiplierForRent = buildingPriceMultiplierForRent;
            DaysToCalculateDeposit = daysToCalculateDeposit;
            RequiredBuildingSkills = requiredBuildingSkills ?? Array.Empty<string>();
            NeedsCleaning = needsCleaning;
        }
    }

    public sealed class RuntimeDataSnapshot
    {
        public string Version { get; }
        public string GameBuild { get; }
        public IReadOnlyList<RuntimeBusinessTypeDto> BusinessTypes { get; }
        public IReadOnlyList<RuntimeBuildingTypeDto> BuildingTypes { get; }
        public IReadOnlyList<string> Neighborhoods { get; }

        public RuntimeDataSnapshot(
            string version,
            string gameBuild,
            IReadOnlyList<RuntimeBusinessTypeDto> businessTypes,
            IReadOnlyList<RuntimeBuildingTypeDto> buildingTypes,
            IReadOnlyList<string> neighborhoods)
        {
            Version = version ?? "";
            GameBuild = gameBuild ?? "";
            BusinessTypes = businessTypes ?? Array.Empty<RuntimeBusinessTypeDto>();
            BuildingTypes = buildingTypes ?? Array.Empty<RuntimeBuildingTypeDto>();
            Neighborhoods = neighborhoods ?? Array.Empty<string>();
        }
    }

    public static class RuntimeDataDump
    {
        public const string EnvPathVar = "CHAOTIC_CEO_RUNTIME_DUMP_PATH";
        public const string FileName = "runtime-data.json";

        public static string ResolvePath(string localAppData, string? explicitPath = null, string? envPath = null)
        {
            if (!string.IsNullOrWhiteSpace(explicitPath))
            {
                return explicitPath!.Trim();
            }

            if (!string.IsNullOrWhiteSpace(envPath))
            {
                return envPath!.Trim();
            }

            return Path.Combine(localAppData, LoadLog.ModId, FileName);
        }

        public static string Write(string outputPath, string localAppData, RuntimeDataSnapshot snapshot)
        {
            var json = ToJson(snapshot);
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LinkWriter.WriteAllText(outputPath, json, Encoding.UTF8);
            LinkWriter.Ready();

            var line = "runtime.dumped version=" + snapshot.Version
                + " businessTypes=" + snapshot.BusinessTypes.Count
                + " buildingTypes=" + snapshot.BuildingTypes.Count
                + " neighborhoods=" + snapshot.Neighborhoods.Count
                + " path=" + outputPath;

            var logPath = LoadLog.CeoLogPath(localAppData);
            var logDir = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrEmpty(logDir))
            {
                Directory.CreateDirectory(logDir);
            }

            LoadLog.AppendRaw(logPath, line + Environment.NewLine);
            return line;
        }

        public static string ToJson(RuntimeDataSnapshot snapshot)
        {
            var sb = new StringBuilder(4096);
            sb.Append("{\n");
            AppendProp(sb, 2, "version", snapshot.Version, true);
            AppendProp(sb, 2, "gameBuild", snapshot.GameBuild, true);

            sb.Append("  \"businessTypes\": [");
            for (var i = 0; i < snapshot.BusinessTypes.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append('\n');
                AppendBusinessType(sb, snapshot.BusinessTypes[i]);
            }

            sb.Append(snapshot.BusinessTypes.Count > 0 ? "\n  ],\n" : "],\n");

            sb.Append("  \"buildingTypes\": [");
            for (var i = 0; i < snapshot.BuildingTypes.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append('\n');
                AppendBuildingType(sb, snapshot.BuildingTypes[i]);
            }

            sb.Append(snapshot.BuildingTypes.Count > 0 ? "\n  ],\n" : "],\n");

            sb.Append("  \"neighborhoods\": ");
            AppendStringArray(sb, snapshot.Neighborhoods);
            sb.Append("\n}\n");
            return sb.ToString();
        }

        private static void AppendBusinessType(StringBuilder sb, RuntimeBusinessTypeDto item)
        {
            sb.Append("    {\n");
            AppendProp(sb, 6, "name", item.Name, true);
            AppendProp(sb, 6, "suitableBuildingType", item.SuitableBuildingType, true);
            AppendProp(sb, 6, "courseRequired", item.CourseRequired, true);
            AppendBoolProp(sb, 6, "spawnCustomers", item.SpawnCustomers, true);
            AppendBoolProp(sb, 6, "hasEntranceFee", item.HasEntranceFee, true);
            AppendProp(sb, 6, "defaultEntranceFee", item.DefaultEntranceFee, true);
            AppendArrayProp(sb, 6, "primaryProducts", item.PrimaryProducts, true);
            AppendArrayProp(sb, 6, "allProducts", item.AllProducts, true);
            AppendArrayProp(sb, 6, "employeePrimarySkills", item.EmployeePrimarySkills, false);
            sb.Append("    }");
        }

        private static void AppendBuildingType(StringBuilder sb, RuntimeBuildingTypeDto item)
        {
            sb.Append("    {\n");
            AppendProp(sb, 6, "buildingType", item.BuildingType, true);
            AppendBoolProp(sb, 6, "hasCityMapFilter", item.HasCityMapFilter, true);
            AppendArrayProp(sb, 6, "availableBusinessTypes", item.AvailableBusinessTypes, true);
            AppendFloatProp(sb, 6, "buildingPriceMultiplier", item.BuildingPriceMultiplier, true);
            AppendFloatProp(sb, 6, "buildingPriceMultiplierForRent", item.BuildingPriceMultiplierForRent, true);
            AppendIntProp(sb, 6, "daysToCalculateDeposit", item.DaysToCalculateDeposit, true);
            AppendArrayProp(sb, 6, "requiredBuildingSkills", item.RequiredBuildingSkills, true);
            AppendBoolProp(sb, 6, "needsCleaning", item.NeedsCleaning, false);
            sb.Append("    }");
        }

        private static void AppendProp(StringBuilder sb, int indent, string key, string value, bool comma)
        {
            sb.Append(' ', indent);
            AppendQuoted(sb, key);
            sb.Append(": ");
            AppendQuoted(sb, value);
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendBoolProp(StringBuilder sb, int indent, string key, bool value, bool comma)
        {
            sb.Append(' ', indent);
            AppendQuoted(sb, key);
            sb.Append(": ");
            sb.Append(value ? "true" : "false");
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendIntProp(StringBuilder sb, int indent, string key, int value, bool comma)
        {
            sb.Append(' ', indent);
            AppendQuoted(sb, key);
            sb.Append(": ");
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendFloatProp(StringBuilder sb, int indent, string key, float value, bool comma)
        {
            sb.Append(' ', indent);
            AppendQuoted(sb, key);
            sb.Append(": ");
            sb.Append(float.IsNaN(value) || float.IsInfinity(value)
                ? "0"
                : value.ToString("R", CultureInfo.InvariantCulture));
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendArrayProp(StringBuilder sb, int indent, string key, IReadOnlyList<string> values, bool comma)
        {
            sb.Append(' ', indent);
            AppendQuoted(sb, key);
            sb.Append(": ");
            AppendStringArray(sb, values);
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendStringArray(StringBuilder sb, IReadOnlyList<string> values)
        {
            sb.Append('[');
            for (var i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                AppendQuoted(sb, values[i] ?? "");
            }

            sb.Append(']');
        }

        private static void AppendQuoted(StringBuilder sb, string value)
        {
            sb.Append('"');
            foreach (var ch in value)
            {
                switch (ch)
                {
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '\b':
                        sb.Append("\\b");
                        break;
                    case '\f':
                        sb.Append("\\f");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    default:
                        if (ch < ' ')
                        {
                            sb.Append("\\u");
                            sb.Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(ch);
                        }

                        break;
                }
            }

            sb.Append('"');
        }
    }
}
