using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

// static void Doorstop.Entrypoint.Start()
namespace Doorstop
{
    public class Entrypoint
    {
        static string LOADSON_ROOT;
        static string kernelPath;
        static byte[] updater, ggmpatcher;
        static string[] deps = { "MonoMod.Utils", "MonoMod.RuntimeDetour", "MonoMod.Core", "MonoMod.Backports", "MonoMod.ILHelpers", "MonoMod.Iced", "Mono.Cecil", "System.ValueTuple" };
        static Dictionary<string, byte[]> deps_data = new Dictionary<string, byte[]>();

        static byte[] LoadEmbedded(string name)
        {
            var resource = typeof(Entrypoint).Assembly.GetManifestResourceNames().FirstOrDefault(x => x.EndsWith(name));
            if (resource == null)
                return null;
            using(var stream = typeof(Entrypoint).Assembly.GetManifestResourceStream(resource))
            using(var ms = new MemoryStream())
            {
                stream.CopyTo(ms);
                return ms.ToArray();
            }
        }

        static string ResolveKernelPath()
        {
            // Doorstop can supply a relative path. Resolve it before Unity changes directories.
            string target = Environment.GetEnvironmentVariable("DOORSTOP_INVOKE_DLL_PATH");
            if (string.IsNullOrEmpty(target)) target = "_Loadson.dll";
            if (!File.Exists(target)) return null;
            string path = Path.GetFullPath(target);
            var comparison = Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return string.Equals(Path.GetFileName(path), "_Loadson.dll", comparison) ? path : null;
        }

        public static void Start()
        {
            if (Environment.GetCommandLineArgs().Contains("-vanilla")) return;
            kernelPath = ResolveKernelPath();
            LOADSON_ROOT = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Loadson");
            Directory.CreateDirectory(Path.Combine(LOADSON_ROOT, "Internal"));

            updater = LoadEmbedded("Updater.dll");
            AppDomain.CurrentDomain.AssemblyResolve += CurrentDomain_AssemblyResolve;
            AppDomain.CurrentDomain.AssemblyLoad += CurrentDomain_AssemblyLoad;

            if (!File.Exists(Path.Combine(LOADSON_ROOT, "legacy-input.flag")))
            {
                ggmpatcher = LoadEmbedded("GGMPatcher.dll");
                foreach (var dep in deps)
                    deps_data[dep] = LoadEmbedded(dep + ".dll");
                AppDomain.CurrentDomain.Load(ggmpatcher).GetType("GGMPatcher.Entrypoint").GetMethod("Run").Invoke(null, Array.Empty<object>());
            }
        }

        static bool updater_loaded = false;
        private static void CurrentDomain_AssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            loadedAssemblies[args.LoadedAssembly.FullName] = args.LoadedAssembly;
            if(args.LoadedAssembly.GetName().Name == "UnityEngine.CoreModule" && !updater_loaded)
            {
                updater_loaded = true;
                AppDomain.CurrentDomain.Load(updater).GetType("Updater.Entrypoint").GetMethod("Start").Invoke(null, new object[] { kernelPath });
            }
        }

        static ConcurrentDictionary<string, Assembly> loadedAssemblies = new ConcurrentDictionary<string, Assembly>();
        private static Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs args)
        {
            if (loadedAssemblies.ContainsKey(args.Name))
                return loadedAssemblies[args.Name];
            var name = new AssemblyName(args.Name).Name;
            if (deps.Contains(name))
                return AppDomain.CurrentDomain.Load(deps_data[name]);
            var resolved = Path.Combine(LOADSON_ROOT, "Internal", "Loadson deps", name + ".dll");
            if (File.Exists(resolved)) return Assembly.LoadFrom(resolved);
            return null;
        }
    }
}
