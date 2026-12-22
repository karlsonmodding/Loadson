#if !LoadsonAPI
using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace LoadsonPackages
{
    internal enum TrustMode { Permissive, Standard, Strict }

    internal static class ModPolicy
    {
        const string Setting = "Loadson.TrustMode";

        internal static TrustMode Mode
        {
            get
            {
                int value = PlayerPrefs.GetInt(Setting, (int)TrustMode.Standard);
                return value >= 0 && value <= 2 ? (TrustMode)value : TrustMode.Standard;
            }
            set
            {
                PlayerPrefs.SetInt(Setting, (int)value);
                PlayerPrefs.Save();
            }
        }

        internal static string Hash(Stream stream)
        {
            long position = stream.Position;
            stream.Position = 0;
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                stream.Position = position;
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        internal static string Hash(string file)
        {
            using (var stream = File.OpenRead(file)) return Hash(stream);
        }

        internal static bool Approved(string hash) => PlayerPrefs.GetInt("Loadson.Trusted." + hash, 0) == 1;

        internal static void Approve(string hash)
        {
            PlayerPrefs.SetInt("Loadson.Trusted." + hash, 1);
            PlayerPrefs.Save();
        }

        internal static bool AllowUnsigned(Stream stream)
        {
            var mode = Mode;
            return mode == TrustMode.Permissive || (mode == TrustMode.Standard && Approved(Hash(stream)));
        }
    }
}
#endif
