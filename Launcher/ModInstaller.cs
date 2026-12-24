using LoadsonPackages;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Launcher
{
    internal static class ModInstaller
    {
        static readonly StringComparison PathComparison = Path.DirectorySeparatorChar == '\\'
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        static void CheckEnabled(IEnumerable<ModInfo> mods, string id, string replacing = null)
        {
            var existing = mods.FirstOrDefault(mod => mod.Enabled && mod.SignatureError == null && !string.Equals(mod.FilePath, replacing, PathComparison) &&
                string.Equals(mod.GUID, id, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
                throw new InvalidDataException($"{id} is already enabled as {Path.GetFileName(existing.FilePath)}. Disable that copy first.");
        }

        internal static void Toggle(string root, ModInfo mod, IEnumerable<ModInfo> mods)
        {
            if (!mod.Enabled && mod.SignatureError != null)
                throw new InvalidDataException("Cannot enable a mod with an invalid signature.");
            if (!mod.Enabled) CheckEnabled(mods, mod.GUID);
            string directory = Path.Combine(root, "Mods");
            if (mod.Enabled) directory = Path.Combine(directory, "Disabled");
            Directory.CreateDirectory(directory);

            string destination = Path.Combine(directory, Path.GetFileName(mod.FilePath));
            string stem = Path.GetFileNameWithoutExtension(mod.FilePath);
            for (int copy = 2; File.Exists(destination) || Directory.Exists(destination); copy++)
                destination = Path.Combine(directory, $"{stem} ({copy}).klm");

            File.Move(mod.FilePath, destination);
            mod.FilePath = destination;
            mod.Enabled = !mod.Enabled;
        }

        internal static void Install(string root, string source, IEnumerable<ModInfo> installed, Func<ModInfo, string, bool> allow)
        {
            string mods = Path.Combine(root, "Mods");
            string disabled = Path.Combine(mods, "Disabled");
            string common = Path.Combine(root, "Internal", "Common deps");
            string name = Path.GetFileNameWithoutExtension(source) + ".klm";
            string target = Path.Combine(mods, name);
            string suffix = "." + Guid.NewGuid().ToString("N") + ".tmp";
            var staged = new List<string>();
            var committed = new Stack<string>();
            string wrapperHash = null;
            Directory.CreateDirectory(disabled);
            try
            {
                if (source.EndsWith(".klmi", StringComparison.OrdinalIgnoreCase))
                {
                    Directory.CreateDirectory(common);
                    using (var reader = new ModReader(source))
                    {
                        wrapperHash = ModPolicy.Hash(reader.BaseStream);
                        int count = reader.ReadSize();
                        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < count; i++)
                        {
                            string dependency = reader.ReadString();
                            if (dependency.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
                                !dependency.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                                !names.Add(dependency))
                                throw new InvalidDataException("Invalid dependency name: " + dependency);
                            string path = Path.Combine(common, dependency);
                            staged.Add(path);
                            File.WriteAllBytes(path + suffix, reader.ReadSection());
                        }
                        staged.Add(target);
                        File.WriteAllBytes(target + suffix, reader.ReadSection());
                    }
                }
                else if (source.EndsWith(".klm", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), PathComparison)) return;
                    staged.Add(target);
                    File.Copy(source, target + suffix);
                }
                else throw new InvalidDataException("Expected a .klm or .klmi file.");

                var preview = new ModInfo(target + suffix, false);
                if (preview.Trusted && staged.Count > 1)
                    throw new InvalidDataException("Trusted mods must carry their own dependencies.");
                var disabledSource = installed.FirstOrDefault(mod => !mod.Enabled &&
                    string.Equals(mod.FilePath, source, PathComparison));
                CheckEnabled(installed, preview.GUID, disabledSource == null ? target : null);
                if (disabledSource == null && File.Exists(target) && !installed.Any(mod =>
                    string.Equals(mod.FilePath, target, PathComparison) &&
                    string.Equals(mod.GUID, preview.GUID, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException($"Cannot replace {name} with a different mod. Rename the incoming file first.");
                if (!allow(preview, wrapperHash)) return;
                if (disabledSource != null)
                {
                    Toggle(root, disabledSource, installed);
                    return;
                }
                foreach (string path in staged)
                {
                    if (File.Exists(path)) File.Replace(path + suffix, path, path + suffix + ".bak");
                    else File.Move(path + suffix, path);
                    committed.Push(path);
                }
            }
            catch
            {
                foreach (string path in committed)
                {
                    string backup = path + suffix + ".bak";
                    if (File.Exists(backup)) File.Replace(backup, path, null);
                    else File.Delete(path);
                }
                throw;
            }
            finally
            {
                foreach (string path in staged) Cleanup(path + suffix);
            }
            foreach (string path in committed) Cleanup(path + suffix + ".bak");
        }

        private static void Cleanup(string path)
        {
            try { File.Delete(path); }
            catch (Exception ex) { UnityEngine.Debug.LogWarning(ex.Message); }
        }
    }
}
