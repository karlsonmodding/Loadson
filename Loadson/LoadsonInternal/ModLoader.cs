#if !LoadsonAPI
using Loadson;
using LoadsonPackages;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace LoadsonInternal
{
    public class ModLoader
    {
        public static void SafeCall(Action call)
        {
            try
            {
                call();
            }
            catch (Exception e)
            {
                Console.Log(e.ToString());
            }
        }
        public static T SafeCall<T>(Func<T> call)
        {
            try
            {
                return call();
            }
            catch (Exception e)
            {
                Console.Log(e.ToString());
                return default;
            }
        }

        static readonly Dictionary<string, (System.Version, byte[])> external_deps = new Dictionary<string, (System.Version, byte[])>(StringComparer.OrdinalIgnoreCase);

        static readonly HashSet<string> pinned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> signedMods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static bool SignedHeader(string file)
        {
            using (var reader = new ModReader(file))
            {
                reader.ReadString();
                reader.ReadString();
                reader.ReadString();
                return reader.ReadInt32() == ModPackage.Signed;
            }
        }

        public static void BuildList()
        {
            Console.Log("Loadson root: " + Loader.LOADSON_ROOT);
            var files = Directory.GetFiles(Path.Combine(Loader.LOADSON_ROOT, "Mods"))
                .Where(file => file.EndsWith(".klm", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(file => SafeCall(() => SignedHeader(file)))
                .ThenBy(file => file, StringComparer.Ordinal);
            foreach (string file in files)
                SafeCall(() => Preload(file));
        }

        private static void Preload(string file)
        {
            Console.Log("Preloading " + Path.GetFileName(file));
            using (var reader = new ModReader(file))
            {
                string name = reader.ReadString();
                string author = reader.ReadString();
                string description = reader.ReadString();
                int format = reader.ReadInt32();
                string hash = ModPolicy.Hash(reader.BaseStream);
                bool approved = SpeedrunApprovals.Contains(hash);
                if (!approved && format != ModPackage.Signed && !ModPolicy.AllowUnsigned(hash))
                {
                    Console.Log($"Skipping unsigned mod {Path.GetFileName(file)} under {ModPolicy.Mode} policy.");
                    return;
                }
                if (format >= 0)
                {
                    reader.ReadLegacyHeader(format);
                    byte[] binary = reader.ReadSection();
                    CheckModName(ModEntry.ExtractGUID(binary), file);
                    ModEntry.List.Add(new ModEntry(name, author, description, binary, reader.ReadSection(),
                        reader.ReadSection(), file) { isLegacy = true, SpeedrunApproved = approved });
                    return;
                }
                var package = approved ? ModPackage.ReadPayload(reader, format) :
                    ModPackage.Read(reader, format, ModEntry.ExtractGUID);

                string id = package.AssemblyId ?? ModEntry.ExtractGUID(package.Binary);
                CheckModName(id, file);
                bool signed = approved || package.Signer != null;
                // Commit dependency choices only after the entire mod is accepted.
                var pending = new Dictionary<string, (System.Version, byte[])>(external_deps.Comparer);
                foreach (var dep in package.Dependencies)
                {
                    string dependency = dep.Name;
                    var version = dep.Version;
                    byte[] data = dep.Data;
                    using (var stream = new MemoryStream(data))
                    using (var assembly = Mono.Cecil.AssemblyDefinition.ReadAssembly(stream))
                    {
                        if (assembly.Name.Name != dependency || assembly.Name.Version != version)
                            throw new InvalidDataException($"Skipping {id}: incorrect identity for {dependency}.");
                    }
                    if (signedMods.Contains(dependency) || (signed && (string.Equals(id, dependency, StringComparison.OrdinalIgnoreCase) ||
                        pending.ContainsKey(dependency) || HasRuntimeAssembly(dependency))))
                        throw new InvalidDataException($"Skipping {id}: cannot bind signed dependency {dependency} unambiguously.");
                    if (pending.TryGetValue(dependency, out var current) ||
                        external_deps.TryGetValue(dependency, out current))
                    {
                        if (signed || pinned.Contains(dependency))
                        {
                            if (!current.Item2.SequenceEqual(data))
                                throw new InvalidDataException($"Skipping {id}: {dependency} differs from a signed dependency.");
                            continue;
                        }
                        if (current.Item1.Major != version.Major)
                        {
                            Console.Log($"Skipping {name}: {dependency} {version} conflicts with {current.Item1}.");
                            return;
                        }
                        if (current.Item1 >= version) continue;
                    }
                    pending[dependency] = (version, data);
                }
                ModEntry.List.Add(new ModEntry(name, author, description, package.Binary, package.Icon, package.Bundle, file)
                {
                    Signer = package.Signer,
                    SpeedrunApproved = approved,
                    DepsRef = package.Dependencies.Select(dep => $"{dep.Name} {dep.Version}").ToArray()
                });
                Console.Log(approved ? "Speedrun approved by SHA-256" :
                    package.Signer == null ? "Unsigned mod" : "Verified mod signer: " + package.Signer);
                foreach (var dependency in pending)
                    external_deps[dependency.Key] = dependency.Value;
                if (signed)
                {
                    signedMods.Add(id);
                    foreach (var dep in package.Dependencies) pinned.Add(dep.Name);
                }
            }
        }

        private static void CheckModName(string id, string file)
        {
            var existing = ModEntry.List.FirstOrDefault(mod =>
                string.Equals(mod.ModGUID, id, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
                throw new InvalidDataException($"Skipping {Path.GetFileName(file)}: assembly {id} already provided by {Path.GetFileName(existing.FilePath)}.");
            if (pinned.Contains(id))
                throw new InvalidDataException($"Assembly {id} is already reserved by a signed mod.");
        }

        private static bool HasRuntimeAssembly(string name)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
                string.Equals(assembly.GetName().Name, name, StringComparison.OrdinalIgnoreCase)) ||
                File.Exists(Path.Combine(Loader.LOADSON_ROOT, "Internal", "Loadson deps", name + ".dll")) ||
                File.Exists(Path.Combine(UnityEngine.Application.dataPath, "Managed", name + ".dll"));
        }

        public static int LoadedMods { get; private set; } = 0;
        internal static bool HasUnsignedMods { get; private set; }
        internal static bool OnlySpeedrunMods { get; private set; }
        internal static string ApprovedModNames { get; private set; }

        static void UpdateModStatus(ModEntry[] attempted)
        {
            LoadedMods = attempted.Count(mod => mod.enabled);
            // A constructor or OnEnable can run code before throwing.
            HasUnsignedMods = attempted.Any(mod => !mod.SpeedrunApproved && mod.Signer == null);
            OnlySpeedrunMods = LoadedMods > 0 && !Hook_Managers_Start.unity_explorer &&
                attempted.All(mod => mod.SpeedrunApproved);
            ApprovedModNames = OnlySpeedrunMods
                ? string.Join(", ", attempted.Where(mod => mod.enabled).Select(mod =>
                    string.IsNullOrWhiteSpace(mod.DisplayName) ? mod.ModGUID : mod.DisplayName.Replace('\n', ' ').Replace('\r', ' ').Trim()))
                : null;
        }

        static bool allowLegacyDependencies;
        public static void LoadList()
        {
            allowLegacyDependencies = ModPolicy.Mode != TrustMode.Strict;
            Console.Log("Injecting assembly resolve");
            AppDomain.CurrentDomain.AssemblyResolve += GenericAssemblyResolve;
            Console.Log("Loading mods..");
            var attempted = ModEntry.List.ToArray();
            foreach (var mod in attempted)
            {
                if (mod.instance != null) continue;
                Console.Log("Loading " + mod.DisplayName);
                try
                {
                    mod.assembly = AppDomain.CurrentDomain.Load(mod.AsmData);
                    var type = mod.assembly.GetTypes().FirstOrDefault(t => t.BaseType == typeof(Mod) && !t.IsAbstract);
                    if (type == null) throw new InvalidDataException("Missing Mod class in " + mod.FilePath);
                    mod.instance = (Mod)Activator.CreateInstance(type);
                    mod.instance.entry = mod;
                    mod.instance.OnEnable();
                    mod.enabled = true;
                }
                catch (Exception ex)
                {
                    Console.Log($"Failed to load {mod.ModGUID}: {ex}");
                    ModEntry.List.Remove(mod);
                    Console.OpenConsole();
                }
            }
            UpdateModStatus(attempted);
            Console.Log("Loaded " + LoadedMods + " mods");
            if (Loader.discord_exists)
                DiscordRPC.UpdateRPC(details: "Running with " + LoadedMods + " mod" + (LoadedMods == 1 ? "" : "s"));
        }

        private static Assembly GenericAssemblyResolve(object sender, ResolveEventArgs args)
        {
            var Name = new AssemblyName(args.Name);
            Console.Log("Resolving " + Name.Name + " (" + args.Name + ")");

            string resolved = Path.Combine(Loader.LOADSON_ROOT, "Internal", "Loadson deps", Name.Name + ".dll");
            if (File.Exists(resolved)) return Assembly.LoadFile(resolved);

            if (external_deps.ContainsKey(Name.Name))
                // don't really need to check for compatiblity because preloader takes care of that
                return Assembly.Load(external_deps[Name.Name].Item2);

            // common deps will also get depracated in favor of embedded ones
            if (allowLegacyDependencies)
            {
                resolved = Path.Combine(Loader.LOADSON_ROOT, "Internal", "Common deps", Name.Name + ".dll");
                if (File.Exists(resolved)) return Assembly.LoadFile(resolved);
            }

            ModEntry resolveMod = ModEntry.List.FirstOrDefault(x => x.assembly?.FullName == args.Name);
            if (resolveMod != null) return resolveMod.assembly;

            return null; // jump to next
        }
    }
}
#endif
