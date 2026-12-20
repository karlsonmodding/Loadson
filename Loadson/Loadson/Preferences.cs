#if !LoadsonAPI
using LoadsonInternal;
#endif
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Loadson
{
    public class Preferences
    {
        /// <summary>
        /// [DEPRECATED] Use <see cref="Mod.GetPreferences"/>
        /// Get your set preferences. All modifications to the dictionary are automatically saved.
        /// </summary>
        /// <returns>Your dictionary. Empty dictionary if it doesn't exist (first load)</returns>
        [Obsolete("Use Loadson.Mod::GetPreferences")]
        public static Dictionary<string, string> GetPreferences()
        {
#if !LoadsonAPI
            return _get(ModEntry.GetCallingMod()?.ModGUID) ?? null;
#else
            return null;
#endif
        }
#if !LoadsonAPI
        private static Dictionary<string, Dictionary<string, string>> all_data = new Dictionary<string, Dictionary<string, string>>();

        public static Dictionary<string,string> _get(string guid)
        {
            if (!all_data.ContainsKey(guid))
                all_data.Add(guid, new Dictionary<string, string>());
            return all_data[guid];
        }

        public static void _load()
        {
            Console.Log("Loading user preferences");
            if (!PlayerPrefs.HasKey("LoadsonUserPrefs"))
            {
                Console.Log("creating save");
                _save();
            }
            all_data = Decode(PlayerPrefs.GetString("LoadsonUserPrefs"));
        }

        public static void _save()
        {
            Console.Log("saving player preferences");
            PlayerPrefs.SetString("LoadsonUserPrefs", Encode(all_data));
        }

        private static Dictionary<string, Dictionary<string, string>> Decode(string data)
        {
            Dictionary<string, Dictionary<string, string>> dict = new Dictionary<string, Dictionary<string, string>>();
            using (BinaryReader br = new BinaryReader(new MemoryStream(Convert.FromBase64String(data))))
            {
                int count = br.ReadInt32();
                while (count-- > 0)
                {
                    string name = br.ReadString();
                    dict.Add(name, new Dictionary<string, string>());
                    int _cnt = br.ReadInt32();
                    while (_cnt-- > 0)
                    {
                        dict[name].Add(br.ReadString(), br.ReadString());
                    }
                }
            }
            return dict;
        }

        private static string Encode(Dictionary<string, Dictionary<string, string>> data)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(data.Count);
                foreach (var kv in data.ToList())
                {
                    bw.Write(kv.Key);
                    bw.Write(kv.Value.Count);
                    foreach (var kv2 in kv.Value.ToList())
                    {
                        bw.Write(kv2.Key);
                        bw.Write(kv2.Value);
                    }
                }
                bw.Flush();
                return Convert.ToBase64String(ms.ToArray());
            }
        }
#endif
    }
}
