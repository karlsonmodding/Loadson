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
        public string ModGUID;
        public string DisplayName;
        public string Author;
        public string Description;
        public List<string> Deps = new List<string>();
        public string[] DepsRef;
        public int WorkshopId;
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

        public ModEntry(string _ModName, string _ModAuthor, string _ModDescription, List<string> _ModDeps, int _ModWorkshopID, byte[] _AsmData, byte[] icon, byte[] assetbundle, string filePath)
        {
            ModGUID = ExtractGUID(_AsmData);
            DisplayName = _ModName;
            Author = _ModAuthor;
            Description = _ModDescription;
            Deps = _ModDeps;
            DepsRef = Deps.ToArray();
            WorkshopId = _ModWorkshopID;
            AsmData = _AsmData;
            Icon = ModDetails.LoadIcon(icon);
            if (assetbundle.Length > 0) AssetBundle = AssetBundle.LoadFromMemory(assetbundle);
            FilePath = filePath;
            isLegacy = true;
        }

        public ModEntry(string _ModName, string _ModAuthor, string _ModDescription, byte[] _AsmData, byte[] icon, byte[] assetbundle, string filePath)
        {
            ModGUID = ExtractGUID(_AsmData);
            DisplayName = _ModName;
            Author = _ModAuthor;
            Description = _ModDescription;
            DepsRef = Deps.ToArray();
            AsmData = _AsmData;
            Icon = ModDetails.LoadIcon(icon);
            if (assetbundle.Length > 0) AssetBundle = AssetBundle.LoadFromMemory(assetbundle);
            FilePath = filePath;
            isLegacy = false;
        }

        public static ModEntry GetCallingMod()
        {
            var target = new StackTrace().GetFrame(2).GetMethod().DeclaringType.Assembly.FullName;
            return List.FirstOrDefault(x => x.assembly?.FullName == target);
        }
    }
}
#endif
