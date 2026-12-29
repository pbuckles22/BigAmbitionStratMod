using System;
using System.IO;
using System.Text.Json;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests
{
    public class RuntimeDataDumpTests
    {
        [Fact]
        public void RuntimeDataDump_ToJson_serializes_business_types_building_types_and_neighborhoods()
        {
            var snapshot = new RuntimeDataSnapshot(
                "1.25.31.10",
                "3682",
                new[]
                {
                    new RuntimeBusinessTypeDto(
                        "ba:businesstype_gym",
                        "ba:buildingtype_retail",
                        "None",
                        true,
                        true,
                        "ba:itemname_gymmembership",
                        new[] { "ba:itemname_gymmembership" },
                        new[] { "ba:itemname_gymmembership", "ba:itemname_waterbottle" },
                        new[] { "ba:skill_gymtrainer" })
                },
                new[]
                {
                    new RuntimeBuildingTypeDto(
                        "ba:buildingtype_retail",
                        true,
                        new[] { "ba:businesstype_gym", "ba:businesstype_giftshop" },
                        1.5f,
                        1.25f,
                        30,
                        new[] { "ba:skill_cleaning" },
                        true)
                },
                new[] { "ba:neighborhood_garmentdistrict", "ba:neighborhood_hellskitchen" });

            var json = RuntimeDataDump.ToJson(snapshot);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            Assert.Equal("1.25.31.10", root.GetProperty("version").GetString());
            Assert.Equal("3682", root.GetProperty("gameBuild").GetString());

            var biz = root.GetProperty("businessTypes")[0];
            Assert.Equal("ba:businesstype_gym", biz.GetProperty("name").GetString());
            Assert.Equal("ba:buildingtype_retail", biz.GetProperty("suitableBuildingType").GetString());
            Assert.True(biz.GetProperty("spawnCustomers").GetBoolean());
            Assert.True(biz.GetProperty("hasEntranceFee").GetBoolean());
            Assert.Equal("ba:itemname_gymmembership", biz.GetProperty("defaultEntranceFee").GetString());
            Assert.Equal(2, biz.GetProperty("allProducts").GetArrayLength());
            Assert.Equal("ba:skill_gymtrainer", biz.GetProperty("employeePrimarySkills")[0].GetString());

            var bld = root.GetProperty("buildingTypes")[0];
            Assert.Equal("ba:buildingtype_retail", bld.GetProperty("buildingType").GetString());
            Assert.True(bld.GetProperty("needsCleaning").GetBoolean());
            Assert.Equal(30, bld.GetProperty("daysToCalculateDeposit").GetInt32());

            Assert.Equal(2, root.GetProperty("neighborhoods").GetArrayLength());
        }

        [Fact]
        public void RuntimeDataDump_ToJson_escapes_special_characters_and_handles_empty_lists()
        {
            var snapshot = new RuntimeDataSnapshot(
                "1.25.31.10",
                "3682",
                new[]
                {
                    new RuntimeBusinessTypeDto(
                        "quote\"slash\\line\nname",
                        "",
                        "None",
                        false,
                        false,
                        "",
                        Array.Empty<string>(),
                        Array.Empty<string>(),
                        Array.Empty<string>())
                },
                Array.Empty<RuntimeBuildingTypeDto>(),
                Array.Empty<string>());

            var json = RuntimeDataDump.ToJson(snapshot);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            Assert.Equal("quote\"slash\\line\nname", root.GetProperty("businessTypes")[0].GetProperty("name").GetString());
            Assert.Equal(0, root.GetProperty("buildingTypes").GetArrayLength());
            Assert.Equal(0, root.GetProperty("neighborhoods").GetArrayLength());
        }

        [Fact]
        public void RuntimeDataDump_ResolvePath_prefers_explicit_then_env_then_localAppData()
        {
            var local = Path.Combine("C:", "Temp", "Local");
            Assert.Equal("C:\\custom\\out.json", RuntimeDataDump.ResolvePath(local, "C:\\custom\\out.json", "C:\\env\\out.json"));
            Assert.Equal("C:\\env\\out.json", RuntimeDataDump.ResolvePath(local, null, "C:\\env\\out.json"));
            Assert.Equal(
                Path.Combine(local, LoadLog.ModId, RuntimeDataDump.FileName),
                RuntimeDataDump.ResolvePath(local, null, null));
        }

        [Fact]
        public void Chain_mod_loaded_then_opt_in_runtime_dump_writes_json_and_evidence()
        {
            // Chain: mod.loaded → opt-in runtime dump → runtime-data.json + runtime.dumped
            var tempRoot = Path.Combine(Path.GetTempPath(), "ChaoticCEO_RuntimeDump_" + Guid.NewGuid().ToString("N"));
            try
            {
                LoadLog.StartSession(tempRoot);
                var defaultOut = RuntimeDataDump.ResolvePath(tempRoot);

                // Opt-in only: mod.loaded must never create runtime-data.json or log runtime.dumped.
                Assert.False(File.Exists(defaultOut));
                var logBefore = LoadLog.ReadAllText(LoadLog.CeoLogPath(tempRoot));
                Assert.Contains("mod.loaded version=" + LoadLog.Version, logBefore);
                Assert.DoesNotContain("runtime.dumped", logBefore);

                var snapshot = new RuntimeDataSnapshot(
                    LoadLog.Version,
                    LoadLog.PinnedBuild,
                    new[]
                    {
                        new RuntimeBusinessTypeDto(
                            "ba:businesstype_gym",
                            "ba:buildingtype_retail",
                            "None",
                            true,
                            true,
                            "ba:itemname_gymmembership",
                            new[] { "ba:itemname_gymmembership" },
                            new[] { "ba:itemname_gymmembership" },
                            new[] { "ba:skill_gymtrainer" })
                    },
                    new[]
                    {
                        new RuntimeBuildingTypeDto(
                            "ba:buildingtype_retail",
                            true,
                            new[] { "ba:businesstype_gym" },
                            1f,
                            1f,
                            30,
                            new[] { "ba:skill_cleaning" },
                            true)
                    },
                    new[] { "ba:neighborhood_garmentdistrict" });

                var line = RuntimeDataDump.Write(defaultOut, tempRoot, snapshot);

                Assert.True(File.Exists(defaultOut));
                using var doc = JsonDocument.Parse(LoadLog.ReadAllText(defaultOut));
                Assert.Equal(LoadLog.Version, doc.RootElement.GetProperty("version").GetString());
                Assert.Equal(1, doc.RootElement.GetProperty("businessTypes").GetArrayLength());

                Assert.Contains("runtime.dumped version=" + LoadLog.Version, line);
                Assert.Contains("businessTypes=1 buildingTypes=1 neighborhoods=1", line);

                var logAfter = LoadLog.ReadAllText(LoadLog.CeoLogPath(tempRoot));
                Assert.Contains(line, logAfter);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, true);
                }
            }
        }
    }
}
