using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace ChaoticCEO.Tests
{
    // Structural lint for the 19.3.1 bridge boundary. Not a decision chain.
    // A file that imports a game or Unity namespace must be a bridge, or one of the named shells.
    public class BridgeBoundaryTests
    {
        private static readonly Regex UsingLine = new Regex(
            @"^\s*using\s+([A-Za-z_][A-Za-z0-9_.]*)\s*;",
            RegexOptions.Multiline);

        // Files that may import game or Unity namespaces. Bridges, the live reader, the mod entry, the GameApi adapter, and the F9 panel shell.
        private static bool IsAllowedShell(string fileName)
        {
            return fileName.EndsWith("Bridge.cs", StringComparison.Ordinal)
                || fileName == "LiveDump.cs"
                || fileName == "ChaoticCeoMod.cs"
                || fileName == "GameApi.cs"
                || fileName == "PanelView.cs";
        }

        // Named debt. Each file imports a game namespace outside a bridge. This set may only shrink.
        // Story 19.3.2 moves the game calls into a bridge file and removes the entry.
        private static readonly string[] Debt =
        {
            "ClosePress.cs",
            "RedoPress.cs",
            "SpendDump.cs",
        };

        private static string SourceDir([CallerFilePath] string thisFile = "")
        {
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile) ?? "", "..", "ChaoticCEO"));
        }

        private static IEnumerable<string> UsingsOf(string path)
        {
            foreach (Match m in UsingLine.Matches(File.ReadAllText(path)))
            {
                yield return m.Groups[1].Value;
            }
        }

        private static bool IsSystem(string ns)
        {
            return ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal);
        }

        [Fact]
        public void Only_bridges_and_named_shells_import_non_System_namespaces_outside_the_debt_list()
        {
            var violators = new List<string>();
            foreach (var path in Directory.GetFiles(SourceDir(), "*.cs"))
            {
                var name = Path.GetFileName(path);
                if (IsAllowedShell(name) || Debt.Contains(name))
                {
                    continue;
                }

                if (UsingsOf(path).Any(ns => !IsSystem(ns)))
                {
                    violators.Add(name);
                }
            }

            violators.Sort(StringComparer.Ordinal);
            Assert.Empty(violators);
        }

        [Fact]
        public void Debt_list_names_exactly_the_files_that_still_import_outside_a_bridge()
        {
            // Equality: fixing a debt file must remove it from Debt, and a new violator must be named or moved.
            var actual = new List<string>();
            foreach (var path in Directory.GetFiles(SourceDir(), "*.cs"))
            {
                var name = Path.GetFileName(path);
                if (IsAllowedShell(name))
                {
                    continue;
                }

                if (UsingsOf(path).Any(ns => !IsSystem(ns)))
                {
                    actual.Add(name);
                }
            }

            actual.Sort(StringComparer.Ordinal);
            var expected = Debt.OrderBy(d => d, StringComparer.Ordinal).ToList();
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void Panel_shell_imports_only_Unity_and_System_namespaces()
        {
            var path = Path.Combine(SourceDir(), "PanelView.cs");
            var bad = UsingsOf(path)
                .Where(ns => !IsSystem(ns) && !ns.StartsWith("UnityEngine", StringComparison.Ordinal))
                .ToList();
            Assert.Empty(bad);
        }
    }
}
