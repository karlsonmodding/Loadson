#if !LoadsonAPI
using LoadsonInternal;
#endif
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using TMPro;

namespace LoadsonAPI
{
    public class TimerText
    {
        public delegate string resolver();

        /// <summary>
        /// Add text below the in-game timer.
        /// </summary>
        /// <param name="text">Lambda function that returns a string. If result is empty string "", nothing is printed.</param>
        public static void AddText(resolver text)
        {
            // i might also change this but eh.. it's good enough
#if !LoadsonAPI
            var entry = ModEntry.GetCallingMod();
            if (entry.enabled)
            {
                Console.Log("<color=red>[" + entry + "] Tried adding timer text outside of OnEnable</color>");
                Console.OpenConsole();
                return;
            }
            strings.Add(text);
        }

        public static List<resolver> strings = new List<resolver>();
#else
        }
#endif
    }

#if !LoadsonAPI
    [HarmonyPatch(typeof(Timer), "Update")]
    public class Hook_Timer_Update
    {
        public static void Postfix(Timer __instance, TextMeshProUGUI ___text, float ___timer)
        {
            ___text.text = __instance.GetFormattedTime(___timer);
            foreach (var r in TimerText.strings)
            {
                string res = ModLoader.SafeCall(() => r());
                if (res == null || res.Length == 0) continue;
                ___text.text += "\n" + res;
            }
        }
    }
#endif
}
