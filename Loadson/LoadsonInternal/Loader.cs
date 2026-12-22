#if !LoadsonAPI
using Discord;
using HarmonyLib;
using System;
using System.IO;
using UnityEngine;

namespace LoadsonInternal
{
    public class Loader
    {
        public static string LOADSON_ROOT;
        public static Harmony Harmony;
        public static MonoHooks MonoHooks;
        public static Discord.Discord discord;
        public static Activity activity;
        public static string discord_token = "";
        public static User discord_user = new User { Id = 0 };
        public static bool discord_exists;
        public static long DISCORD_CLIENTID = 1101662131868409947;
        public static bool discord_lib_installed;

        public enum Platform
        {
            Win64,
            Win32,
            Linux,
            MacOS
        }
        public static Platform platform;

        public static void Start(bool discord)
        {
            discord_lib_installed = discord;

            // determine platform
            var managed_path = Application.dataPath;
            if (managed_path.EndsWith("Karlson_Data"))
            {
                if (Environment.Is64BitProcess)
                    platform = Platform.Win64;
                else
                    platform = Platform.Win32;
            }
            else if (managed_path.EndsWith("Karlson_linux_Data"))
                platform = Platform.Linux;
            else
                platform = Platform.MacOS;

            UnityEngine.Debug.Log("Hello from LoadsonInternal");
            Preferences.Load();

            LOADSON_ROOT = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Loadson");

            Console.Init();
            Application.logMessageReceived += (condition, stackTrace, _) =>
            {
                if (Preferences.instance.unityLog) Console.Log(condition + " " + stackTrace);
            };

            GameObject go = new GameObject("Loadson_MonoHooks");
            MonoHooks = go.AddComponent<MonoHooks>();
            UnityEngine.Object.DontDestroyOnLoad(go);

            Harmony = new Harmony("loadson");
            UnsecureHTTP.RunPatches(Harmony);
            try
            {
                Harmony.PatchAll();
                Harmony.Patch(AccessTools.Method(typeof(PlayerMovement), "MyInput"), transpiler: new HarmonyMethod(AccessTools.Method(typeof(InputHandler), "MyInputTranspiler")));
                if (platform == Platform.Linux)
                {
                    Harmony.Patch(AccessTools.Method(typeof(PlayerMovement), "Pause"), postfix: new HarmonyMethod(AccessTools.Method(typeof(LinuxCursorX11Fix), "PausePostfix")));
                    Harmony.Patch(AccessTools.Method(typeof(Game), "MainMenu"), postfix: new HarmonyMethod(AccessTools.Method(typeof(LinuxCursorX11Fix), "MainMenuPostfix")));
                    var generic = new HarmonyMethod(AccessTools.Method(typeof(LinuxCursorX11Fix), "CenterPostfix"));
                    Harmony.Patch(AccessTools.Method(typeof(Debug), "OpenConsole"), postfix: generic);
                    Harmony.Patch(AccessTools.Method(typeof(Game), "Win"), postfix: generic);
                    Harmony.Patch(AccessTools.Method(typeof(PlayerMovement), "KillPlayer"), postfix: generic);

                    // warmup the cursor fix (at the expense that it may move the cursor)
                    LinuxCursorX11Fix.CenterInWindow();
                }
            }
            catch (Exception e)
            {
                Console.Log(e.ToString());
                Console.OpenConsole();
            }

            UnityEngine.SceneManagement.SceneManager.LoadScene(0);
        }

        public static void InitDiscord()
        {
            if (!discord_lib_installed)
            {
                discord_exists = false;
                Console.Log($"<color=red>Failed to initialize Discord. Discord Game SDK is not installed</color>");
                return;
            }
            try
            {
                discord = new Discord.Discord(DISCORD_CLIENTID, (uint)CreateFlags.NoRequireDiscord);
                discord.SetLogHook(LogLevel.Debug, (LogLevel level, string message) =>
                {
                    Console.Log($"[Discord/{level}] {message}");
                });
                discord.RunCallbacks();
            }
            catch (ResultException result)
            {
                discord_exists = false;
                Console.Log($"<color=red>Failed to initialize Discord. {result}</color>");
                Console.OpenConsole();
                return;
            }
            discord_exists = true;
            discord.GetApplicationManager().GetOAuth2Token((Result result, ref Discord.OAuth2Token token) =>
            {
                if (result != Result.Ok) return;
                discord_token = token.AccessToken;
            });
            discord.GetUserManager().OnCurrentUserUpdate += () =>
            {
                discord_user = discord.GetUserManager().GetCurrentUser();
            };

            DiscordRPC.Init();
        }
    }
}
#endif
