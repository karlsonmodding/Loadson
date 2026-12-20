using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GGMPatcher
{
    static class GamePaths
    {
        public static string GetDataDir()
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            string dir = Path.GetDirectoryName(exe);
            string name = Path.GetFileNameWithoutExtension(exe);   // "Game.x86_64" -> "Game"

            string p = Path.Combine(dir, name + "_Data");
            if (Directory.Exists(p)) return p;

            // macOS: <App>.app/Contents/MacOS/<exe>  ->  <App>.app/Contents/Resources/Data
            string mac = Path.GetFullPath(Path.Combine(dir, "..", "Resources", "Data"));
            if (Directory.Exists(mac)) return mac;

            // Fallback: any single *_Data folder next to the exe
            foreach (var d in Directory.GetDirectories(dir, "*_Data"))
                if (File.Exists(Path.Combine(d, "globalgamemanagers"))) return d;

            return null;
        }

        public static string GetGgmPath()
        {
            string data = GetDataDir();
            return data == null ? null : Path.Combine(data, "globalgamemanagers");
        }
    }
}
