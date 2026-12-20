using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography;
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
        public static WebClient wc;
        bool guiInit = false;
        Texture2D grayTx;
        Texture2D[] splash;
        Vector2[] splash_size;
        GUIStyle centerText;
        bool checking = true;
        bool failed = false;
        readonly List<string> update = new List<string>();
        bool[] checkmarks;
        string LOADSON_ROOT;
        bool downloading = false;
        int downloadProgress = 0, downloadTotal = 0;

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
                time = 2; // skip splash screen
                checking = false;
                return;
            }

            ServicePointManager.ServerCertificateValidationCallback = new RemoteCertificateValidationCallback(delegate { return true; });
            wc = new WebClient();
            new Thread(() =>
            {
                try
                {
                    var filetree = wc.DownloadString(API_ENDPOINT + "/filetree").Split('\n');
                    var hashmap_raw = wc.DownloadString(API_ENDPOINT + "/hashmap");
                    var hashmap = new Dictionary<string, string>();
                    foreach (var hashinfo in hashmap_raw.Split('\n'))
                    {
                        if (hashinfo.Length == 0) continue;
                        hashmap.Add(hashinfo.Split(':')[0], hashinfo.Split(':')[1]);
                    }
                    foreach (var _file in filetree)
                    {
                        if (_file.Length == 0) continue;
                        string root = LOADSON_ROOT;
                        string file = _file;
                        if (file.StartsWith("/"))
                        {
                            file = file.Substring(1);
                            root = Directory.GetCurrentDirectory();
                        }
                        if (file.EndsWith("/"))
                        {
                            List<string> path = new List<string> { root };
                            path.AddRange(file.Substring(0, file.Length - 1).Split('/'));
                            if (!Directory.Exists(Path.Combine(path.ToArray())))
                                Directory.CreateDirectory(Path.Combine(path.ToArray()));
                        }
                        else
                        {
                            List<string> path = new List<string> { root };
                            path.AddRange(file.Split('/'));
                            if (!File.Exists(Path.Combine(path.ToArray())))
                                update.Add(file);
                            else if (hashmap.ContainsKey(_file) && hashmap[_file] != CheckHash(Path.Combine(path.ToArray())))
                            {
                                update.Add(_file);
                            }
                        }
                    }
                    checkmarks = new bool[update.Count];
                    for (int i = 0; i < checkmarks.Length; i++)
                        checkmarks[i] = true;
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
        public void Update()
        {
            time += Time.deltaTime;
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
                    GUI.Label(new Rect(5, 20, 300, 20), "Updater failed (check your internet connection)");
                    if (GUI.Button(new Rect(5, 40, 140, 20), "Skip Updater")) { Load(); }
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
                        GUI.Label(new Rect(5, 20, 300, 20), "Discord Game SDK is not installed.");
                        if (GUI.Button(new Rect(5, 40, 140, 20), "Install Now")) DiscordAPI.Download();
                        if (GUI.Button(new Rect(155, 40, 140, 20), "Don't Install")) DiscordAPI.needToDownload = false;
                    }, "Discord API");
                else
                    GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 30, 300, 65), _ =>
                    {
                        GUI.Label(new Rect(5, 20, 300, 20), "Please wait..");
                        GUI.Label(new Rect(5, 40, 300, 20), "Downloading Discord Game SDK");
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
                GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 150, 300, 305), _ =>
                {
                    // TODO: calculate height
                    scrollPos = GUI.BeginScrollView(new Rect(5, 20, 290, 255), scrollPos, new Rect(0, 0, 275, update.Count * 20 + 25));
                    GUI.Label(new Rect(0, 0, 280, 20), "The following files need to be updated:");
                    for (int i = 0; i < update.Count; i++)
                        checkmarks[i] = GUI.Toggle(new Rect(0, 20 + 20 * i, 280, 20), checkmarks[i], update[i]);
                    GUI.EndScrollView();
                    if (GUI.Button(new Rect(5, 280, 140, 20), checkmarks.All(x => x) ? "Update all files" : checkmarks.Any(x => x) ? "Update selected files" : "Don't update")) { UpdateFiles(); }
                    if (GUI.Button(new Rect(155, 280, 140, 20), "Exit Game")) { Application.Quit(); }
                }, "Updater list");
                return;
            }
            GUI.Window(0, new Rect(Screen.width / 2 - 150, Screen.height / 2 - 30, 300, 65), _ =>
            {
                GUI.Label(new Rect(5, 20, 300, 20), "Please wait, downloading files..");
                GUI.Label(new Rect(5, 40, 300, 20), $"Progress: {downloadProgress} / {downloadTotal}");
            }, "Updating files");
        }
        Vector2 scrollPos = new Vector2(0, 0);

        static string CheckHash(string filename)
        {
            using (var md5 = MD5.Create())
            {
                using (var stream = File.OpenRead(filename))
                {
                    var hash = md5.ComputeHash(stream);
                    return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }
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
            if (!checkmarks.Any(x => x))
            { // no files selected, go straight to loading
                Load();
                return;
            }
            downloading = true;
            downloadProgress = 0;
            downloadTotal = checkmarks.Count(x => x);
            new Thread(() =>
            {
                for (int i = 0; i < update.Count; i++)
                {
                    if (!checkmarks[i])
                        continue;
                    var file = update[i];
                    List<string> path;
                    if (file.StartsWith("/"))
                    {
                        updated_kernel = true;
                        path = new List<string> { Directory.GetCurrentDirectory() };
                        file = file.Substring(1);
                    }
                    else
                    {
                        path = new List<string> { LOADSON_ROOT };
                    }
                    path.AddRange(file.Split('/'));
                    File.WriteAllBytes(Path.Combine(path.ToArray()), wc.DownloadData(API_ENDPOINT + "/files/" + file.Replace(" ", "%20")));
                    ++downloadProgress;
                }
                downloading = false;
                if(!updated_kernel)
                    Load();
            }).Start();
        }
    }
}
