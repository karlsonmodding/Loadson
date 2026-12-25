#if !LoadsonAPI
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace LoadsonPackages
{
    internal enum TrustMode { Permissive, Standard, Strict }

    internal static class ModPolicy
    {
        const string Setting = "LoadsonLocalTrust";
        static readonly HashSet<string> trusted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static TrustMode mode = TrustMode.Standard;
        static bool loaded;

        // Load once on the first policy check. Hashing alone never touches PlayerPrefs.
        static void Load()
        {
            if (loaded) return;
            string[] fields = PlayerPrefs.GetString(Setting, "").Split(',');
            if (Enum.TryParse(fields[0], out TrustMode saved) && Enum.IsDefined(typeof(TrustMode), saved))
            {
                mode = saved;
                for (int i = 1; i < fields.Length; i++)
                    if (fields[i].Length == 64) trusted.Add(fields[i]);
            }
            loaded = true;
        }

        static void Save()
        {
            PlayerPrefs.SetString(Setting, mode.ToString() + (trusted.Count == 0 ? "" : "," + string.Join(",", trusted)));
            PlayerPrefs.Save();
        }

        internal static TrustMode Mode
        {
            get
            {
                Load();
                return mode;
            }
            set
            {
                Load();
                if (mode == value) return;
                mode = value;
                Save();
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

        internal static bool Approved(string hash)
        {
            Load();
            return trusted.Contains(hash);
        }

        internal static void Approve(string hash)
        {
            Load();
            if (trusted.Add(hash)) Save();
        }

        internal static bool AllowUnsigned(string hash)
        {
            var mode = Mode;
            return mode == TrustMode.Permissive || (mode == TrustMode.Standard && Approved(hash));
        }
    }
}
#endif
