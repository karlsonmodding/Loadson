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
        public const string VERSION = "v9";

        static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        static readonly string Solution = Path.Combine(Root, "LoadsonMod.sln");

        static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0 && args[0] == "--prepare-review")
                    ModSigning.PrepareReview(args);
                else if (args.Length > 0 && (args[0] == "--sign" || args[0] == "--verify"))
                    ModSigning.Run(args);
                else if (args.Length == 0 || args[0] == "--init" || args[0] == "--add")
                    Initialize(args);
                else if (args.Length == 3 && args[0] == "--package")
                    Package(args[1], args[2]);
                else if (args.Length == 1 && !args[0].StartsWith("--"))
                    Package(Root, Path.Combine(Root, "bin", "Release", args[0] + ".dll"));
                else
                    throw new ArgumentException("Usage: ModBuilder --init [AssemblyName] | --add AssemblyName | --sign | --verify");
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
            if (!File.Exists(Solution))
                throw new FileNotFoundException("Place ModBuilder.exe beside LoadsonMod.sln.");
            bool add = args.Length > 0 && args[0] == "--add";
            if (args.Length > 2 || (add && args.Length != 2))
                throw new ArgumentException("Usage: ModBuilder --init [AssemblyName] | --add AssemblyName");
            bool initialized = File.ReadLines(Solution).Any(line => line.TrimStart().StartsWith("Project("));
            string name = args.Length == 2 ? args[1] : null;
            if (add || !initialized)
            {
                if (args.Length == 0)
                {
                    Console.Write("Mod assembly name: ");
                    name = Console.ReadLine()?.Replace(" ", "_");
                }
                if (!Regex.IsMatch(name ?? "", @"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,127}\z") || name.EndsWith(".") ||
                    Regex.IsMatch(name, @"^(con|prn|aux|nul|com[1-9]|lpt[1-9]|lib|bin|obj|certs)(\.|$)", RegexOptions.IgnoreCase))
                    throw new ArgumentException("Choose a valid assembly name. For example, ModBuilder --init MyMod.");
                if (File.Exists(Path.Combine(Root, "LoadsonMod.csproj")))
                    throw new InvalidOperationException("For an older root project, initialize a new MDK and copy your mod into its project folder.");
                if (Directory.Exists(Path.Combine(Root, name)) || File.Exists(Path.Combine(Root, name)))
                    throw new IOException("Already exists: " + name);
            }
            else if (name != null)
                throw new ArgumentException("Already initialized. Use --add to create another mod.");

            if (!add) RestoreReferences();
            if (add || !initialized) AddProject(name);
            Console.WriteLine("Ready to build LoadsonMod.sln.");
        }

        static void AddProject(string name)
        {
            string template = Path.Combine(Root, "template");
            string dir = Path.Combine(Root, name);
            string staging = Path.Combine(Root, ".mdk-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(staging, "Properties"));
            try
            {
                File.Copy(Path.Combine(template, "icon.png"), Path.Combine(staging, "icon.png"));
                File.Copy(Path.Combine(template, "Mod.cs"), Path.Combine(staging, "Mod.cs"));
                string metadata = File.ReadAllText(Path.Combine(template, "metadata.txt"));
                File.WriteAllText(Path.Combine(staging, "metadata.txt"), metadata.Replace("displayname=Mod Name", "displayname=" + name));
                string info = Path.Combine("Properties", "AssemblyInfo.cs");
                File.WriteAllText(Path.Combine(staging, info), File.ReadAllText(Path.Combine(template, info)).Replace("LoadsonMDK", name));
                using (var project = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("ModBuilder.modproj")))
                    File.WriteAllText(Path.Combine(staging, name + ".csproj"), project.ReadToEnd().Replace("%name%", name));
                Directory.Move(staging, dir);
                var command = new ProcessStartInfo("dotnet", $"sln LoadsonMod.sln add \"{name}\\{name}.csproj\" --in-root")
                    { WorkingDirectory = Root, UseShellExecute = false };
                using (var process = Process.Start(command))
                {
                    process.WaitForExit();
                    if (process.ExitCode != 0) throw new IOException("Project created but could not be added to the solution.");
                }
                // dotnet sln add inserts Debug mappings even for a Release-only SDK project.
                var lines = File.ReadAllLines(Solution);
                File.WriteAllLines(Solution, lines.Where(line =>
                    !Regex.IsMatch(line, @"^\s*(?:\{[0-9A-Fa-f-]+\}\.)?Debug\|")), System.Text.Encoding.UTF8);
            }
            finally
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
        }

        static void RestoreReferences()
        {
            string library = Path.Combine(Root, "lib");
            string staging = Path.Combine(Root, ".mdk-" + Guid.NewGuid().ToString("N"));
            try
            {
                Console.WriteLine("Restoring KarlsonFiles...");
                Git($"clone --quiet --no-checkout https://github.com/karlsonmodding/KarlsonFiles.git \"{staging}\"", Root);
                Git("checkout --quiet --detach a302ded2b1467fa50c861b4d6a9a5c6119f3c3f6", staging);
                using (var client = new HttpClient())
                {
                    foreach (string file in new[] { "LoadsonAPI.dll", "LoadsonAPI.xml" })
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
        }

        static void Package(string project, string target)
        {
            string mod_guid = Path.GetFileNameWithoutExtension(target);
            if (AssemblyName.GetAssemblyName(target).Name != mod_guid)
                throw new InvalidDataException("Mod DLL filename must match its assembly name.");
            string output = Path.Combine(Root, mod_guid + ".klm");
            DateTime start = DateTime.Now;
            Console.WriteLine("Loadson ModBuilder " + VERSION);
            Console.WriteLine("Detected mod GUID: " + mod_guid);
            Console.WriteLine("Loading mod binary..");
            byte[] mod_asm = File.ReadAllBytes(target);
            Console.WriteLine("Loading metadata..");
            string metadata = File.ReadAllText(Path.Combine(project, "metadata.txt"));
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
            byte[] img_data = File.ReadAllBytes(Path.Combine(project, "icon.png"));
            Console.WriteLine("Loading assetbundle..");
            byte[] assetbundle = null;
            if (File.Exists(Path.Combine(project, "assetbundle")))
                assetbundle = File.ReadAllBytes(Path.Combine(project, "assetbundle"));
            Console.WriteLine("Building mod..");
            List<string> extDeps = new List<string>();
            foreach (var file in Directory.GetFiles(Path.GetDirectoryName(target)).OrderBy(path => path, StringComparer.Ordinal))
            {
                string dll = Path.GetFileName(file);
                if (!dll.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                    dll.Equals(mod_guid + ".dll", StringComparison.OrdinalIgnoreCase) ||
                    dll == "Assembly-CSharp.dll" || dll == "LoadsonAPI.dll" || dll == "Loadson.dll" ||
                    dll == "0Harmony.dll" || dll == "Unity.TextMeshPro.dll" ||
                    dll.StartsWith("UnityEngine") || dll.StartsWith("BepInEx.") || dll.StartsWith("AsmResolver"))
                    continue;
                extDeps.Add(file);
            }
            Console.WriteLine("External deps: " + extDeps.Count);
            using (FileStream fs = File.Create(output))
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
            Console.WriteLine($"Built {output} in {Math.Ceiling((DateTime.Now - start).TotalMilliseconds)}ms.");
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var stream = File.OpenRead(output))
                Console.WriteLine($"SHA-256: {BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant()}  {mod_guid}.klm");
        }
    }
}
