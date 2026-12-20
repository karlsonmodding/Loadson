using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace GGMPatcher
{
    static class Patch
    {
        static string Hash(string file)
        {
            using (var md = MD5.Create())
            using (var fs = File.OpenRead(file))
                return BitConverter.ToString(md.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }
        
        static bool RunPatch(string src, string dst, long SIZE, string ORIGINAL, string PATCHED, int offset_1)
        {
            if (File.Exists(dst) && new FileInfo(dst).Length == SIZE && Hash(dst) == PATCHED)
                return true; // already patched and good
            if (!File.Exists(src) || new FileInfo(src).Length != SIZE || Hash(src) != ORIGINAL)
                return false; // invalid original file

            byte[] orig = File.ReadAllBytes(src);
            orig[0x105C] = 0; // m_ShowSplashScreen
            orig[0x1114] = 0; // displayResolutionDialog (skip the configuration window since there's a new one inside loadson)
            orig[offset_1] = 1; // hasPROVersion
            File.WriteAllBytes(dst, orig);
            return true;
        }

        public static bool PatchFile(string src, string dst)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                if (IntPtr.Size == 8)
                    return RunPatch(src, dst, 62104, "f870baecae4aa66ce89d65293fa3a93b", "2bc46648f2f4cfb2e3f966cdab339952", 0x7240); // Win64
                return RunPatch(src, dst, 62104, "247f18efb396b16e0bf01090d3893ae8", "1d666537fcadc3a58190fa86795b4094", 0x7240); // Win32
            }
            if (Environment.OSVersion.Platform == PlatformID.MacOSX)
                return RunPatch(src, dst, 62144, "cb00e306e671f00ca56b8464638d2f93", "d0b4b04379b687696b60e39105324da7", 0x7268); // MacOS
            return RunPatch(src, dst, 62136, "090cb634a8945e4d50c7336244290141", "ed1168a8abee94d7264c540fe7d37151", 0x7260); // Linux
        }
    }
}
