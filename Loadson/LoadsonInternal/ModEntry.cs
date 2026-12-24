#if !LoadsonAPI
using Mono.Cecil;
using LoadsonPackages;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace LoadsonInternal
{
    public class ModEntry
    {
        public static List<ModEntry> List = new List<ModEntry>();

        internal string Signer;
        internal bool SpeedrunApproved;
        public string ModGUID;
        public string DisplayName;
        public string Author;
        public string Description;
        public string[] DepsRef = Array.Empty<string>();
        public string FilePath;

        public byte[] AsmData;
        public Texture2D Icon;
        public AssetBundle AssetBundle;

        public Assembly assembly;
        public Loadson.Mod instance = null;
        public bool enabled = false;
        public bool isLegacy = false;

        internal static string ExtractGUID(byte[] asm)
        {
            using (var ms = new MemoryStream(asm))
            using (var assembly = AssemblyDefinition.ReadAssembly(ms))
            {
                return assembly.Name.Name;
            }
        }

        public ModEntry(string _ModName, string _ModAuthor, string _ModDescription, byte[] _AsmData, byte[] icon, byte[] assetbundle, string filePath)
        {
            ModGUID = ExtractGUID(_AsmData);
            DisplayName = _ModName;
            Author = _ModAuthor;
            Description = _ModDescription;
            AsmData = _AsmData;
            Icon = ModDetails.LoadIcon(icon);
            if (assetbundle.Length > 0) AssetBundle = AssetBundle.LoadFromMemory(assetbundle);
            FilePath = filePath;
        }

        public static ModEntry GetCallingMod()
        {
            var target = new StackTrace().GetFrame(2).GetMethod().DeclaringType.Assembly.FullName;
            return List.FirstOrDefault(x => x.assembly?.FullName == target);
        }
    }
}
#endif
