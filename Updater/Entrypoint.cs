using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;

namespace Updater
{
    public class Entrypoint
    {
        public static void UpdaterPatched() { } // flag for Launcher to prompt game restart after v3 -> v4 update

        internal static string KernelPath { get; private set; }

        public static void Start(string kernelPath)
        {
            KernelPath = kernelPath;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += SceneManager_sceneLoaded;
        }

        public static void SceneManager_sceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode loadmode)
        {
            var managers = GameObject.Find("Managers (1)");
            if (managers != null)
                UnityEngine.Object.DestroyImmediate(managers);
            var go = new GameObject("LoadsonUpdater");
            go.AddComponent<SceneRetry>();
        }
    }

    class SceneRetry : MonoBehaviour
    {
        public void Start()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex != 0)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(0);
                return;
            }
            gameObject.AddComponent<UpdaterBehaviour>();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Entrypoint.SceneManager_sceneLoaded;
        }
    }

    class UpdaterBehaviour : MonoBehaviour
    {
        public const string API_ENDPOINT = "https://raw.githubusercontent.com/karlsonmodding/Loadson/refs/heads/deploy";
        bool guiInit = false;
        Texture2D grayTx;
        Texture2D[] splash;
        Vector2[] splash_size;
        GUIStyle centerText;
        UpdateOperation pending, offer;
        bool canLaunch, loaded, restartRequired, launcherFailed;
        string error, warning;
        Vector2 errorScroll;
        float time;
        string LOADSON_ROOT;

        static void LoadFromResources(Texture2D tex, string path)
        {
            using (var res = typeof(Entrypoint).Assembly.GetManifestResourceStream(path))
            using (var ms = new MemoryStream())
            {
                res.CopyTo(ms);
                tex.LoadImage(ms.ToArray());
            }
        }
        static Vector2 CalcSize(Texture2D tex)
        {
            // should take up 1/4 of the screen height
            float factor = (float)Screen.height / tex.height / 4f;
            return new Vector2(tex.width * factor, tex.height * factor);
        }

        public void Start()
        {
            LOADSON_ROOT = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Loadson");
            grayTx = new Texture2D(1, 1);
            grayTx.SetPixel(0, 0, new Color(35f / 255f, 31f / 255f, 32f / 255f));
            grayTx.Apply();
            splash = new Texture2D[]
            {
                Resources.GetBuiltinResource<Texture2D>("UnitySplash-cube.png"),
                new Texture2D(1, 1),
                new Texture2D(1, 1),
            };
            LoadFromResources(splash[1], "Updater.Assets.karlson.png");
            LoadFromResources(splash[2], "Updater.Assets.loadson.png");

            // check if discord exists
            DiscordAPI.Check();

            if (Environment.GetCommandLineArgs().Contains("-debug"))
            {
                DiscordAPI.needToDownload = false;
                time = 2; // skip splash screen
                return;
            }
            if (File.Exists(Path.Combine(LOADSON_ROOT, "legacy-input.flag")))
                time = 2; // skip custom splash in favour of the default one
            CheckUpdates();
        }

        void CheckUpdates()
        {
            error = warning = null;
            offer = null;
            canLaunch = false;
            pending = new UpdateOperation(LOADSON_ROOT, Entrypoint.KernelPath, Download);
        }

        void StopUpdate(string reason)
        {
            var operation = pending;
            if (operation == null || !operation.Cancel()) return;
            pending = null;
            canLaunch = operation.CanLaunch;
            warning = operation.Warning;
            error = reason;
            errorScroll = Vector2.zero;
        }

        void OnDestroy()
        {
            pending?.Abandon();
        }

        void PollUpdate()
        {
            var operation = pending;
            if (operation == null) return;
            if (!operation.Worker.IsCompleted)
            {
                if (operation.TimedOut) StopUpdate("Loadson update timed out.");
                return;
            }
            pending = null;
            canLaunch = operation.CanLaunch;
            warning = operation.Warning;
            try
            {
                operation.Complete();
                if (operation.Installing)
                {
                    restartRequired = operation.Changes.Contains(SignedRelease.Kernel);
                    offer = null;
                }
                else if (operation.Changes.Length > 0) offer = operation;
            }
            catch (Exception ex) { ShowError(ex, false); }
        }

        internal static byte[] Download(string path, int limit, CancellationToken cancellation = default)
        {
            return LoadsonInternal.Https.Download(API_ENDPOINT + path, limit, cancellation);
        }

        public void Update()
        {
            DiscordAPI.Poll(LOADSON_ROOT);
            time += Time.deltaTime;
            PollUpdate();
        }
        static float Anim(float from, float to, float time)
        {
            return from + (to - from) * time;
        }
        static void SetGUIOpacity(float opacity)
        {
            Color c = GUI.color;
            c.a = opacity;
            GUI.color = c;
        }
        public void OnGUI()
        {
            if (!guiInit)
            {
                guiInit = true;

                // load arial font (for cross-platform)
                GUI.skin.font = Resources.GetBuiltinResource<Font>("Arial.ttf");

                centerText = new GUIStyle(GUI.skin.label);
                centerText.alignment = TextAnchor.UpperCenter;
                centerText.fontSize = 30;
                centerText.fontStyle = FontStyle.Bold;

                splash_size = new Vector2[] { CalcSize(splash[0]), CalcSize(splash[1]), CalcSize(splash[2]) };
            }
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), grayTx, new Rect(0, 0, 1, 1));
            if (time < 1)
            {
                float y = Anim(3 * Screen.height / 8, 5 * Screen.height / 8, 1 - Mathf.Pow(2, -10 * time));
                GUI.DrawTexture(new Rect(Screen.width / 2 - splash_size[0].x / 2, y, splash_size[0].x, splash_size[0].y), splash[0]);
                SetGUIOpacity(time);
                GUI.DrawTexture(new Rect(Screen.width / 4 - splash_size[1].x / 2, Screen.height / 8, splash_size[1].x, splash_size[1].y), splash[1]);
                GUI.DrawTexture(new Rect(3 * Screen.width / 4 - splash_size[2].x / 2, Screen.height / 8, splash_size[2].x, splash_size[2].y), splash[2]);
                SetGUIOpacity(1f);
                return;
            }
            if (time < 2)
            {
                if(time > 1.5f)
                    SetGUIOpacity((2f - time) * 2);
                GUI.DrawTexture(new Rect(Screen.width / 2 - splash_size[0].x / 2, 5 * Screen.height / 8, splash_size[0].x, splash_size[0].y), splash[0]);
                GUI.DrawTexture(new Rect(Screen.width / 4 - splash_size[1].x / 2, Screen.height / 8, splash_size[1].x, splash_size[1].y), splash[1]);
                GUI.DrawTexture(new Rect(3 * Screen.width / 4 - splash_size[2].x / 2, Screen.height / 8, splash_size[2].x, splash_size[2].y), splash[2]);
                SetGUIOpacity(1f);
                return;
            }
            GUI.Label(new Rect(0, 0, Screen.width, 50), "Loadson Updater", centerText);
            if (error != null)
            {
                DrawError();
                return;
            }
            if (pending != null)
            {
                GUI.Window(0, new Rect(Screen.width / 2 - 160, Screen.height / 2 - 44, 320, 88), _ =>
                {
                    GUI.Label(new Rect(10, 23, 300, 24), !pending.CanCancel ? "Finishing update..." :
                        pending.Installing ? $"Downloading files: {pending.Progress} / {pending.Changes.Length}" :
                        "Checking for updates...");
                    if (pending.CanCancel && GUI.Button(new Rect(10, 51, 300, 26), "Cancel"))
                        StopUpdate("Update cancelled. No installed files were replaced.");
                }, "Updater");
                return;
            }
            if (warning != null)
            {
                DrawNotice("Installation check", warning, "Continue", () =>
                {
                    warning = null;
                    errorScroll = Vector2.zero;
                });
                return;
            }
            if (DiscordAPI.needToDownload)
            {
                if (!DiscordAPI.downloading)
                    GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 30, 300, 65), _ =>
                    {
                        GUI.Label(new Rect(5, 20, 300, 20), DiscordAPI.Failed ? "Discord SDK install failed. See log." : "Discord Game SDK is not installed.");
                        if (GUI.Button(new Rect(5, 40, 140, 20), DiscordAPI.Failed ? "Retry" : "Install Now")) DiscordAPI.Download();
                        if (GUI.Button(new Rect(155, 40, 140, 20), "Skip Discord")) DiscordAPI.Skip();
                    }, "Discord API");
                else
                    GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 30, 300, 65), _ =>
                    {
                        GUI.Label(new Rect(5, 20, 300, 20), "Downloading Discord Game SDK...");
                        if (GUI.Button(new Rect(5, 40, 290, 20), "Continue without Discord")) DiscordAPI.Skip();
                    }, "Discord API");
                return;
            }
            if (restartRequired)
            {
                GUI.Window(0, new Rect(Screen.width / 2 - 155, Screen.height / 2 - 54, 310, 108), _ =>
                {
                    GUI.Label(new Rect(10, 24, 290, 44), "The Loadson kernel was updated. Restart the game to finish installing it.");
                    if (GUI.Button(new Rect(10, 72, 290, 26), "Exit Game")) Application.Quit();
                }, "Restart required");
                return;
            }
            if (offer == null)
            {
                Load();
                return;
            }
            GUI.Window(0, new Rect(Screen.width / 2 - 170, Screen.height / 2 - 52, 340, 104), _ =>
            {
                GUI.Label(new Rect(10, 22, 320, 44), canLaunch
                    ? "Install the complete Loadson update now?"
                    : "Install Loadson now? Required files are missing. Choosing No will close the game.");
                if (GUI.Button(new Rect(10, 72, 155, 25), "Yes"))
                    pending = new UpdateOperation(LOADSON_ROOT, Entrypoint.KernelPath, Download, offer);
                if (GUI.Button(new Rect(175, 72, 155, 25), "No"))
                {
                    if (canLaunch) Load();
                    else Application.Quit();
                }
            }, "Loadson update");
        }

        void ShowError(Exception ex, bool launcher)
        {
            launcherFailed = launcher;
            error = ex.ToString();
            errorScroll = Vector2.zero;
            Debug.LogError(error);
        }

        void DrawError()
        {
            var text = warning == null ? error : warning + "\n\n" + error;
            DrawNotice(launcherFailed ? "Launcher failed to start" : "Updater", text, "Retry", () =>
            {
                if (launcherFailed) Load();
                else CheckUpdates();
            });
        }

        void DrawNotice(string title, string message, string action, Action proceed)
        {
            float width = Mathf.Min(620, Screen.width - 16), height = Mathf.Min(320, Screen.height - 16);
            GUI.Window(0, new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height), _ =>
            {
                var style = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = true, fontSize = 14 };
                var content = new GUIContent(message);
                var body = new Rect(0, 0, width - 46, style.CalcHeight(content, width - 46) + 6);
                errorScroll = GUI.BeginScrollView(new Rect(12, 28, width - 24, height - 78), errorScroll, body);
                GUI.Label(body, content, style);
                GUI.EndScrollView();
                bool offline = error != null && !launcherFailed && canLaunch;
                float step = (width - 16) / (offline ? 4 : 3);
                Rect Button(int index) => new Rect(10 + index * step, height - 38, step - 5, 28);
                if (GUI.Button(Button(0), action)) proceed();
                if (GUI.Button(Button(1), "Copy")) GUIUtility.systemCopyBuffer = message;
                if (offline && GUI.Button(Button(2), "Use installed files")) Load();
                if (GUI.Button(Button(offline ? 3 : 2), "Exit Game")) Application.Quit();
            }, title);
        }

        void Load()
        {
            if (loaded) return;
            try
            {
                var launcher = Assembly.LoadFrom(Path.Combine(LOADSON_ROOT, "Internal", "Launcher.dll"));
                var type = launcher.GetType("Launcher.Entrypoint", true);
                var start = type.GetMethod("Start", new[] { typeof(bool) });
                if (start == null) throw new MissingMethodException(type.FullName, "Start(bool)");
                start.Invoke(null, new object[] { DiscordAPI.hasDiscord });
                loaded = true;
                Destroy(gameObject);
            }
            catch (Exception ex)
            {
                ShowError(ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex, true);
            }
        }
    }
}
