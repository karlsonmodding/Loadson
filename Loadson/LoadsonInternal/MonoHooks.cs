#if !LoadsonAPI
using System.Linq;
using UnityEngine;

namespace LoadsonInternal
{
    public class MonoHooks : MonoBehaviour
    {
        GUIStyle names;

        public void OnGUI()
        {
            Console._ongui();
            ModMenu._ongui();
            Launcher.FilePicker._ongui(); // take over the launcher mono behaviour
            foreach (ModEntry mod in from x in ModEntry.List where x.instance != null select x)
                ModLoader.SafeCall(mod.instance.OnGUI);

            string explorer = Hook_Managers_Start.unity_explorer ? "<color=cyan>UE</color> and " : "";
            string status = ModLoader.HasUnsignedMods ? " <color=yellow><b>[UNSIGNED]</b></color>" :
                ModLoader.OnlySpeedrunMods ? " <color=lime><b>[APPROVED]</b></color>" : "";
            string noun = ModLoader.LoadedMods == 1 ? "mod" : "mods";
            GUI.Label(new Rect(1, Screen.height - 17, 1000, 100),
                $"<b>Loadson v{Version.ver}</b> Loaded {explorer}{ModLoader.LoadedMods}{status} {noun}.");

            if (!ModLoader.OnlySpeedrunMods || ActivelyPlaying()) return;
            int size = Mathf.Max(16, Mathf.RoundToInt(Screen.height / 60f));
            if (names == null || names.fontSize != size)
            {
                names = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size, fontStyle = FontStyle.Bold, richText = false,
                    wordWrap = true, alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset()
                };
                names.normal.textColor = Color.white;
            }
            DrawLine(ModLoader.ApprovedModNames, names, Screen.height - 19);
        }

        static bool ActivelyPlaying()
        {
            var game = Game.Instance;
            var player = PlayerMovement.Instance;
            return game != null && game.playing && player != null && !player.paused && !player.IsDead();
        }

        static void DrawLine(string text, GUIStyle style, float bottom)
        {
            var content = new GUIContent(text);
            float width = Screen.width - 12;
            float height = Mathf.Ceil(style.CalcHeight(content, width));
            var rect = new Rect(6, bottom - height, width, height);
            var previous = GUI.color;
            GUI.color = Color.black;
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, width, height), content, style);
            GUI.color = Color.white;
            GUI.Label(rect, content, style);
            GUI.color = previous;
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
