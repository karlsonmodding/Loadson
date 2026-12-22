#if !LoadsonAPI
using System.Linq;
using UnityEngine;

namespace LoadsonInternal
{
    public class MonoHooks : MonoBehaviour
    {
        public void OnGUI()
        {
            Console._ongui();
            ModMenu._ongui();
            Launcher.FilePicker._ongui(); // take over the launcher mono behaviour
            foreach (ModEntry mod in from x in ModEntry.List where x.instance != null select x)
                ModLoader.SafeCall(mod.instance.OnGUI);

            string explorer = Hook_Managers_Start.unity_explorer ? "UE and " : "";
            string unsigned = ModLoader.HasUnsignedMods ? " <color=#FFFF00><b>[UNSIGNED]</b></color>" : "";
            string noun = ModLoader.LoadedMods == 1 ? "mod" : "mods";
            GUI.Label(new Rect(1, Screen.height - 17, 1000, 100),
                $"<b>Loadson v{Version.ver}</b> Loaded {explorer}{ModLoader.LoadedMods}{unsigned} {noun}.");
        }

        public void Update()
        {
            Console._update();
            foreach (ModEntry mod in from x in ModEntry.List where x.instance != null select x)
                ModLoader.SafeCall(() => mod.instance.Update(Time.deltaTime));
            if (Loader.discord_exists)
            {
                try
                {
                    Loader.discord.RunCallbacks();
                }
                catch
                {
                    // disable discord if error
                    Loader.discord_exists = false;
                }
            }
        }

        public void FixedUpdate()
        {
            foreach (ModEntry mod in from x in ModEntry.List where x.instance != null select x)
                ModLoader.SafeCall(() => mod.instance.FixedUpdate(Time.fixedDeltaTime));
        }

        public void OnApplicationQuit()
        {
            foreach (ModEntry mod in from x in ModEntry.List where x.instance != null select x)
                ModLoader.SafeCall(mod.instance.OnDisable);
            Loadson.Preferences._save();
            Preferences.Save();
            PlayerPrefs.Save();
        }
    }
}
#endif
