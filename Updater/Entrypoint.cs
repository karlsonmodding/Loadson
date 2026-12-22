using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using UnityEngine;

namespace Updater
{
    public class Entrypoint
    {
        public static void UpdaterPatched() { } // flag for Launcher to prompt game restart after v3 -> v4 update

        public static void Start()
        {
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
        volatile bool checking = true, failed, downloading, load;
        volatile int downloadProgress;
        bool canLaunch;
        SignedRelease release;
        readonly List<string> update = new List<string>();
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
                checking = false;
                return;
            }

            new Thread(() =>
            {
                try
                {
                    Directory.CreateDirectory(Path.Combine(LOADSON_ROOT, "Internal", "Loadson deps"));
                    Directory.CreateDirectory(Path.Combine(LOADSON_ROOT, "Internal", "Common deps"));
                    Directory.CreateDirectory(Path.Combine(LOADSON_ROOT, "Mods", "Disabled"));
                    canLaunch = SignedRelease.Targets.All(file => File.Exists(Destination(file)));
                    release = new SignedRelease(Download("/release.key", 2048), Download("/release.key.sig", 384),
                        Download("/manifest", 4096), Download("/manifest.sig", 384));
                    release.Remember(StatePath);
                    foreach (string file in SignedRelease.Targets)
                        if (!release.Matches(file, Destination(file))) update.Add(file);
                    checking = false;
                }
                catch (Exception ex)
                {
                    Debug.Log(ex.ToString());
                    failed = true;
                }
            }).Start();
        }
        float time = 0;
        string StatePath => Path.Combine(LOADSON_ROOT, "Internal", "release.state");

        string Destination(string file) => file == SignedRelease.Kernel
            ? Path.Combine(Directory.GetCurrentDirectory(), file)
            : Path.Combine(LOADSON_ROOT, file.Replace('/', Path.DirectorySeparatorChar));

        internal static byte[] Download(string path, int limit, CancellationToken cancellation = default)
        {
            var request = (HttpWebRequest)WebRequest.Create(API_ENDPOINT + path);
            // Unity 2019 cannot reliably validate the host chain. Only this request
            // uses the exception. SignedRelease or the SDK digest authenticates the bytes.
            request.ServerCertificateValidationCallback = (sender, cert, chain, errors) => true;
            request.AllowAutoRedirect = false;
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            using (cancellation.Register(request.Abort))
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var input = response.GetResponseStream())
            using (var output = new MemoryStream())
            {
                if (response.StatusCode != HttpStatusCode.OK) throw new WebException("Unexpected HTTP status: " + response.StatusCode);
                var buffer = new byte[16384];
                int count;
                while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    if (output.Length + count > limit) throw new InvalidDataException("Oversized download: " + path);
                    output.Write(buffer, 0, count);
                }
                return output.ToArray();
            }
        }

        public void Update()
        {
            DiscordAPI.Poll(LOADSON_ROOT);
            time += Time.deltaTime;
            if (load)
                Load();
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
            if (failed)
            {
                GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 30, 300, 65), _ =>
                {
                    GUI.Label(new Rect(5, 20, 300, 20), "Could not verify or install update. See log.");
                    if (canLaunch && GUI.Button(new Rect(5, 40, 140, 20), "Use installed files")) { Load(); }
                    if (GUI.Button(new Rect(155, 40, 140, 20), "Exit Game")) { Application.Quit(); }
                }, "Updater error");
                return;
            }
            if (checking)
            {
                GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 30, 300, 65), _ =>
                {
                    GUI.Label(new Rect(5, 20, 300, 20), "Please wait..");
                    GUI.Label(new Rect(5, 40, 300, 20), "Checking for updates");
                }, "Updater");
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
            if (update.Count == 0)
            {
                Load();
                return;
            }
            if (!downloading)
            {
                if(updated_kernel)
                {
                    GUI.Window(0, new Rect(Screen.width / 2 - 100, Screen.height / 2 - 75, 200, 150), _ =>
                    {
                        GUI.Label(new Rect(5, 20, 190, 200), "Because the Kernel (_Loadson.dll) was updated, you need to restart the game.");
                        if (GUI.Button(new Rect(0, 120, 200, 30), "Quit Game")) Application.Quit();
                    }, "Restart required");
                    return;
                }
                GUI.Window(0, new Rect(Screen.width / 2 - 170, Screen.height / 2 - 52, 340, 104), _ =>
                {
                    GUI.Label(new Rect(10, 22, 320, 44), canLaunch
                        ? "Install the complete Loadson update now?"
                        : "Install Loadson now? Required files are missing. Choosing No will close the game.");
                    if (GUI.Button(new Rect(10, 72, 155, 25), "Yes")) UpdateFiles();
                    if (GUI.Button(new Rect(175, 72, 155, 25), "No"))
                    {
                        if (canLaunch) Load();
                        else Application.Quit();
                    }
                }, "Loadson update");
                return;
            }
            GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 30, 300, 65), _ =>
            {
                GUI.Label(new Rect(5, 20, 300, 20), "Please wait, downloading files..");
                GUI.Label(new Rect(5, 40, 300, 20), $"Progress: {downloadProgress} / {update.Count}");
            }, "Updating files");
        }
        static bool loaded = false;
        static bool updated_kernel = false;
        void Load()
        {
            if (loaded) return;
            loaded = true;
            Assembly.LoadFrom(Path.Combine(LOADSON_ROOT, "Internal", "Launcher.dll"))
            .GetType("Launcher.Entrypoint").GetMethod("Start").Invoke(null, new object[] { DiscordAPI.hasDiscord });
            Destroy(gameObject);
        }
        void UpdateFiles()
        {
            downloading = true;
            downloadProgress = 0;
            new Thread(() =>
            {
                try
                {
                    release.Remember(StatePath);
                    release.Install(update, Destination, file =>
                    {
                        var bytes = Download("/files/" + file.Replace(" ", "%20"), 64 * 1024 * 1024);
                        ++downloadProgress;
                        return bytes;
                    });
                    if (update.Contains(SignedRelease.Kernel))
                    {
                        updated_kernel = true;
                        downloading = false;
                    }
                    else
                        load = true; // run the Load() method on main thread
                }
                catch (Exception ex)
                {
                    Debug.Log(ex.ToString());
                    canLaunch = false;
                    failed = true;
                }
            }).Start();
        }
    }
}
