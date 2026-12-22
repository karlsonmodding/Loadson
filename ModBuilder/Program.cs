using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ModBuilder
{
    class Program
    {
        public const string API_ENDPOINT = "https://raw.githubusercontent.com/karlsonmodding/Loadson/deploy";
        public const string VERSION = "v8";

        static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        static readonly string Project = Path.Combine(Root, "LoadsonMod.csproj");

        static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0 && (args[0] == "--sign" || args[0] == "--verify"))
                    ModSigning.Run(args);
                else if (args.Length == 0 || args[0] == "--init")
                    Initialize(args);
                else if (args.Length == 1 && !args[0].StartsWith("--"))
                    Package(args[0]);
                else
                    throw new ArgumentException("Usage: ModBuilder --init [AssemblyName] | AssemblyName | --sign | --verify");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ModBuilder: " + ex.Message);
                return 1;
            }
        }

        static void Git(string arguments, string directory)
        {
            var info = new ProcessStartInfo("git", arguments) { WorkingDirectory = directory, UseShellExecute = false };
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            using (var process = Process.Start(info))
            {
                process.WaitForExit();
                if (process.ExitCode != 0) throw new IOException("Git failed while restoring KarlsonFiles.");
            }
        }

        static void Initialize(string[] args)
        {
            if (!File.Exists(Path.Combine(Root, "LoadsonMod.sln")))
                throw new FileNotFoundException("Place ModBuilder.exe beside LoadsonMod.sln.");
            if (args.Length > 2) throw new ArgumentException("Usage: ModBuilder --init [AssemblyName]");
            string name = args.Length == 2 ? args[1] : null;
            if (!File.Exists(Project))
            {
                if (args.Length == 0)
                {
                    Console.Write("Mod assembly name: ");
                    name = Console.ReadLine()?.Replace(" ", "_");
                }
                if (!Regex.IsMatch(name ?? "", @"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,127}\z"))
                    throw new ArgumentException("Run ModBuilder --init MyMod with a valid assembly name.");
            }

            string library = Path.Combine(Root, "lib");
            string staging = Path.Combine(Root, ".mdk-" + Guid.NewGuid().ToString("N"));
            try
            {
                Console.WriteLine("Restoring KarlsonFiles...");
                Git($"clone --quiet --no-checkout https://github.com/karlsonmodding/KarlsonFiles.git \"{staging}\"", Root);
                Git("checkout --quiet --detach a302ded2b1467fa50c861b4d6a9a5c6119f3c3f6", staging);
                using (var client = new HttpClient())
                {
                    foreach (string file in new[] { "LoadsonAPI.dll", "LoadsonAPI.xml", "Loadson.Net.dll", "Loadson.Net.xml" })
                    {
                        string bundled = Path.Combine(Root, "api", file);
                        string target = Path.Combine(staging, file);
                        if (File.Exists(bundled)) File.Copy(bundled, target);
                        else File.WriteAllBytes(target, client.GetByteArrayAsync(API_ENDPOINT + "/loadsonapi/" + file).GetAwaiter().GetResult());
                    }
                }
                Directory.CreateDirectory(library);
                foreach (string file in Directory.GetFiles(staging))
                {
                    if (file.EndsWith(".dll") || file.EndsWith(".xml"))
                        File.Copy(file, Path.Combine(library, Path.GetFileName(file)), true);
                }
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    // Git marks pack files read-only on Windows.
                    foreach (string file in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
                        File.SetAttributes(file, FileAttributes.Normal);
                    Directory.Delete(staging, true);
                }
            }
            if (!File.Exists(Project))
            {
                using (var template = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("ModBuilder.modproj")))
                    File.WriteAllText(Project, template.ReadToEnd().Replace("%name%", name));
            }
            File.Delete(Path.Combine(Root, "run ModBuilder.exe to initialize project"));
            Console.WriteLine("Ready to build LoadsonMod.sln.");
        }

        static void Package(string mod_guid)
        {
            DateTime start = DateTime.Now;
            Console.WriteLine("Loadson ModBuilder " + VERSION);
            Console.WriteLine("Detected mod GUID: " + mod_guid);
            Console.WriteLine("Loading mod binary..");
            byte[] mod_asm = File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", "Release", mod_guid + ".dll"));
            Console.WriteLine("Loading metadata..");
            string metadata = File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "metadata.txt"));
            string m_name = "null", m_author = "null", m_description = "null";
            foreach (string a in metadata.Split('\n'))
            {
                string line = a.Trim();
                if (line.Length == 0) continue;
                string key = line.Substring(0, line.IndexOf('='));
                string val = line.Substring(line.IndexOf('=') + 1); // split at first '=', so val can also have '=' inside
                switch (key)
                {
                    default:
                        Console.WriteLine("WARNING: Found unknown key " + key + " in metadata.");
                        break;
                    case "displayname":
                        m_name = val;
                        break;
                    case "author":
                        m_author = val;
                        break;
                    case "description":
                        m_description = val.Replace("\\n", "\n"); // add LF
                        break;
                }
            }
            Console.WriteLine("Loading icon data..");
            byte[] img_data = File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icon.png"));
            Console.WriteLine("Loading assetbundle..");
            byte[] assetbundle = null;
            if (File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assetbundle")))
                assetbundle = File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assetbundle"));
            Console.WriteLine("Building mod..");
            if (File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, mod_guid + ".klm")))
                File.Delete(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, mod_guid + ".klm"));
            List<string> extDeps = new List<string>();
            foreach (var file in Directory.GetFiles(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", "Release")))
            {
                string dll = Path.GetFileName(file);
                if (!dll.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                    dll.Equals(mod_guid + ".dll", StringComparison.OrdinalIgnoreCase) ||
                    dll == "Assembly-CSharp.dll" || dll == "LoadsonAPI.dll" || dll == "Loadson.dll" ||
                    dll == "Loadson.Net.dll" || dll == "0Harmony.dll" || dll == "Unity.TextMeshPro.dll" ||
                    dll.StartsWith("UnityEngine") || dll.StartsWith("BepInEx.") || dll.StartsWith("AsmResolver"))
                    continue;
                extDeps.Add(file);
            }
            Console.WriteLine("External deps: " + extDeps.Count);
            using (FileStream fs = File.OpenWrite(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, mod_guid + ".klm")))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write(m_name);
                bw.Write(m_author);
                bw.Write(m_description);
                bw.Write(-1); // new format specifier
                bw.Write(extDeps.Count);
                foreach (string dep in extDeps)
                {
                    Console.WriteLine("Adding " + Path.GetFileName(dep));
                    var bytes = File.ReadAllBytes(dep);
                    var asm_name = AssemblyName.GetAssemblyName(dep);
                    bw.Write(asm_name.Name);
                    bw.Write(asm_name.Version.ToString());
                    bw.Write(bytes.Length);
                    bw.Write(bytes);
                }
                bw.Write(mod_asm.Length);
                bw.Write(mod_asm);
                bw.Write(img_data.Length);
                bw.Write(img_data);
                if (assetbundle == null) bw.Write(0);
                else { bw.Write(assetbundle.Length); bw.Write(assetbundle); }
                bw.Close();
            }
            Console.WriteLine("\nBuild succesfully in (" + Math.Ceiling((DateTime.Now - start).TotalMilliseconds) + "ms).");
            Console.WriteLine("Mod size: " + File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, mod_guid + ".klm")).Length + " B");
        }
    }
}
