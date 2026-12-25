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

        internal static void Install(string root, string source, IEnumerable<ModInfo> installed, Func<ModInfo, bool> allow)
        {
            if (!source.EndsWith(".klm", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Expected a .klm file. Rebuild older installers with the current MDK.");

            string mods = Path.Combine(root, "Mods");
            string name = Path.GetFileNameWithoutExtension(source) + ".klm";
            string target = Path.Combine(mods, name);
            if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), PathComparison)) return;

            Directory.CreateDirectory(Path.Combine(mods, "Disabled"));
            string staged = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(source, staged);
                var preview = new ModInfo(staged, false);
                var disabledSource = installed.FirstOrDefault(mod => !mod.Enabled &&
                    string.Equals(mod.FilePath, source, PathComparison));
                CheckEnabled(installed, preview.GUID, disabledSource == null ? target : null);
                if (disabledSource == null && File.Exists(target) && !installed.Any(mod =>
                    string.Equals(mod.FilePath, target, PathComparison) &&
                    string.Equals(mod.GUID, preview.GUID, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException($"Cannot replace {name} with a different mod. Rename the incoming file first.");
                if (!allow(preview)) return;
                if (disabledSource != null) Toggle(root, disabledSource, installed);
                else if (File.Exists(target)) File.Replace(staged, target, null);
                else File.Move(staged, target);
            }
            finally { Cleanup(staged); }
        }

        private static void Cleanup(string path)
        {
            try { File.Delete(path); }
            catch (Exception ex) { UnityEngine.Debug.LogWarning(ex.Message); }
        }
    }
}
