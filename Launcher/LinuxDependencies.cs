using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using LoadsonInternal.Net;

namespace Launcher
{
    internal sealed class LinuxDependencies
    {
        internal readonly string Message;
        internal readonly string Distribution;
        internal readonly string Command;
        internal readonly bool SuggestPackages;

        private LinuxDependencies(string message, bool suggestPackages = false)
        {
            Message = message;
            SuggestPackages = suggestPackages;
            if (!suggestPackages) return;

            try
            {
                string path = File.Exists("/etc/os-release") ? "/etc/os-release" : "/usr/lib/os-release";
                Command = InstallCommand(File.ReadLines(path), out string name);
                Distribution = name;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void SetOffline() => LoadsonAPI.HttpClient.IsOffline = true;

        [DllImport("libdl.so.2", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr dlopen(string name, int flags);

        [DllImport("libdl.so.2", CallingConvention = CallingConvention.Cdecl)]
        private static extern int dlclose(IntPtr handle);

        // Mono can cache a failed P/Invoke binding for the lifetime of the game.
        // Check the native loader first so installing the library and retrying works.
        private static bool CanLoadCurl()
        {
            try
            {
                IntPtr handle = dlopen("libcurl.so.4", 2); // RTLD_NOW
                if (handle == IntPtr.Zero) return false;
                dlclose(handle);
            }
            catch (DllNotFoundException) { } // No separate libdl. Let Loadson.Net try directly.
            catch (EntryPointNotFoundException) { }
            return true;
        }

        private static LinuxDependencies MissingCurl() =>
            new LinuxDependencies("Loadson could not load libcurl.so.4 or one of its dependencies.", true);

        // A null result means the TLS handshake succeeded. Even a 404 verifies the certificate.
        internal static LinuxDependencies Check()
        {
            try
            {
                if (!CanLoadCurl()) return MissingCurl();
                return Probe();
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is FileLoadException ||
                ex is BadImageFormatException || ex is TypeLoadException || ex is MissingMethodException)
            {
                return new LinuxDependencies("Loadson.Net.dll is missing or incompatible. Restart the game and install the full Loadson update.");
            }
        }

        // Keep the optional assembly out of the caller's JIT compilation on partial installs.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static LinuxDependencies Probe()
        {
            try
            {
                using (var client = new LoadsonAPI.HttpClient { Timeout = 5000 })
                    client.Send("GET", "https://raw.githubusercontent.com/karlsonmodding/Loadson/deploy/filetree");
                return null;
            }
            catch (Exception ex) when (ex is PlatformNotSupportedException || ex is EntryPointNotFoundException ||
                ex is BadImageFormatException || ex is DllNotFoundException)
            {
                return MissingCurl();
            }
            catch (CurlException ex)
            {
                return FromCurlError(ex.Code);
            }
            catch (WebException)
            {
                return new LinuxDependencies("Could not start a secure connection. Check your connection and retry.");
            }
        }

        internal static LinuxDependencies FromCurlError(int code)
        {
            switch (code)
            {
                case 77:
                    return new LinuxDependencies("libcurl could not read the CA certificate bundle. Check its permissions or repair the certificate package.", true);
                case 60:
                    return new LinuxDependencies("The server certificate was rejected. Check your system clock, network and trusted CA certificates.");
                case 5:
                case 6:
                    return new LinuxDependencies("Could not resolve the server or proxy name. Check your DNS and internet connection.");
                case 7:
                    return new LinuxDependencies("Could not connect to GitHub. Check your network or proxy settings.");
                case 28:
                    return new LinuxDependencies("The connection to GitHub timed out. Check your internet connection and retry.");
                default:
                    return new LinuxDependencies("The HTTPS check failed with libcurl error " + code + ".");
            }
        }

        // Only copy fixed commands. Never interpolate os-release contents into a shell command.
        internal static string InstallCommand(IEnumerable<string> lines, out string name)
        {
            var fields = new Dictionary<string, string>();
            foreach (string line in lines)
            {
                int i = line.IndexOf('=');
                if (i > 0) fields[line.Substring(0, i)] = line.Substring(i + 1).Trim().Trim('"', '\'');
            }
            fields.TryGetValue("PRETTY_NAME", out name);
            fields.TryGetValue("ID", out string id);
            fields.TryGetValue("ID_LIKE", out string like);
            fields.TryGetValue("VERSION_ID", out string version);
            int.TryParse(version?.Split('.')[0], out int major);
            foreach (string family in (id + " " + like).Split(' '))
            {
                switch (family)
                {
                    case "ubuntu":
                    case "debian":
                        if (family != id || major == 0)
                            return "sudo apt install curl ca-certificates";
                        bool t64 = major >= (family == "ubuntu" ? 24 : 13);
                        return t64 ? "sudo apt install libcurl4t64 ca-certificates"
                                   : "sudo apt install libcurl4 ca-certificates";
                    case "arch":
                    case "manjaro":
                        return "sudo pacman -S --needed curl ca-certificates";
                    case "fedora":
                    case "rhel":
                        return "sudo dnf install libcurl ca-certificates";
                    case "opensuse":
                    case "opensuse-leap":
                    case "opensuse-tumbleweed":
                    case "suse":
                        return "sudo zypper install libcurl4 ca-certificates ca-certificates-mozilla";
                }
            }
            return null;
        }
    }
}
