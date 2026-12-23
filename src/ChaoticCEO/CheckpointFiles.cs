using System;
using System.Collections.Generic;
using System.IO;

namespace ChaoticCEO
{
    public static class CheckpointFiles
    {
        public static IReadOnlyList<string> NamesIn(string? folder)
        {
            var found = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return found;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(folder, "cp_*.hsg");
            }
            catch (Exception)
            {
                return found;
            }

            for (var i = 0; i < CheckpointPolicy.Names.Length; i++)
            {
                var name = CheckpointPolicy.Names[i];
                for (var j = 0; j < files.Length; j++)
                {
                    var stem = Path.GetFileNameWithoutExtension(files[j]);
                    if (string.Equals(stem, name, StringComparison.Ordinal))
                    {
                        found.Add(name);
                        break;
                    }
                }
            }

            return found;
        }

        public static bool Exists(string? folder, string? name)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(name) || !CheckpointPolicy.IsSafeName(name))
            {
                return false;
            }

            try
            {
                return File.Exists(Path.Combine(folder, name + ".hsg"));
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
