using LoadsonPackages;
using System;
using System.Collections.Generic;
using System.IO;

namespace Launcher
{
    internal static class ModInstaller
    {
        internal static void Install(string root, string source, Func<ModInfo, string, bool> allow)
        {
            string mods = Path.Combine(root, "Mods");
            string disabled = Path.Combine(mods, "Disabled");
            string common = Path.Combine(root, "Internal", "Common deps");
            string name = Path.GetFileNameWithoutExtension(source) + ".klm";
            string target = Path.Combine(mods, name);
            string inactive = Path.Combine(disabled, name);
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
                    if (Path.GetFullPath(source) == Path.GetFullPath(target)) return;
                    staged.Add(target);
                    File.Copy(source, target + suffix);
                }
                else throw new InvalidDataException("Expected a .klm or .klmi file.");

                var preview = new ModInfo(target + suffix, false);
                if (preview.Signer != null && staged.Count > 1)
                    throw new InvalidDataException("Signed mods must carry their own dependencies.");
                if (!allow(preview, wrapperHash)) return;
                foreach (string path in staged)
                {
                    if (File.Exists(path)) File.Replace(path + suffix, path, path + suffix + ".bak");
                    else File.Move(path + suffix, path);
                    committed.Push(path);
                }
                File.Delete(inactive);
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
