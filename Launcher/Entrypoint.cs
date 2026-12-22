using LoadsonPackages;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.SymbolStore;
using System.IO;
using System.Linq;
using System.Management.Instrumentation;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Launcher
{
    public class Entrypoint
    {
        public static bool HasDiscordAPI;
        public static bool ShouldRestartGame = false;
        public static void Start(bool discord)
        {
            // check if we are on the patched Updater which prompts restart after kernel update
            if (AppDomain.CurrentDomain.GetAssemblies().First(x => x.GetName().Name == "Updater").GetType("Updater.Entrypoint").GetMethod("UpdaterPatched") == null)
                ShouldRestartGame = true;
            HasDiscordAPI = discord;
            new GameObject("Launcher").AddComponent<LauncherBehaviour>();
        }
    }

    class ModInfo
    {
        public string Signer;
        public string Hash;
        public ModDetails Details;
        public string GUID;
        public string Name;
        public string Author;
        public string Description;
        public Texture2D Image;
        public string[] Deps;
        public bool HasBundle;
        public int WorkshopID;
        public string FilePath;
        public bool Enabled;
        public bool isLegacy;

        string Inspect(byte[] binary)
        {
            Details = new ModDetails(binary);
            return Details.Id;
        }

        public ModInfo(string filePath, bool loadImage = true)
        {
            FilePath = filePath;
            Enabled = !Path.GetDirectoryName(filePath).EndsWith("Disabled");
            using (var br = new ModReader(FilePath))
            {
                Hash = ModPolicy.Hash(br.BaseStream);
                Name = br.ReadString();
                Author = br.ReadString();
                Description = br.ReadString();
                int x = br.ReadInt32();
                if (x >= 0)
                {
                    isLegacy = true;
                    List<string> ModDeps = new List<string>();
                    while (x-- > 0)
                        ModDeps.Add(br.ReadString());
                    Deps = ModDeps.ToArray();
                    WorkshopID = br.ReadInt32();
                }
                else if (x == ModPackage.Signed)
                {
                    var package = ModPackage.Read(br, x, Inspect);
                    Signer = package.Signer;
                    GUID = package.AssemblyId;
                    Deps = package.Dependencies.Select(dep => $"{dep.Name}({dep.Version})").ToArray();
                    HasBundle = package.Bundle.Length > 0;
                    if (!loadImage) return;
                    Image = ModDetails.LoadIcon(package.Icon);
                    return;
                }
                else if (x == -1)
                {
                    x = br.ReadSize();
                    var external = new List<string>();
                    while (x-- > 0)
                    {
                        string name = br.ReadString();
                        var version = System.Version.Parse(br.ReadString());
                        external.Add($"{name}({version})");
                        br.BaseStream.Seek(br.ReadSize(), SeekOrigin.Current);
                    }
                    Deps = external.ToArray();
                }
                else throw new InvalidDataException("Unknown mod format.");

                GUID = Inspect(br.ReadSection());
                byte[] icon = br.ReadSection();
                HasBundle = br.ReadSize() > 0;
                if (!loadImage) return;
                Image = ModDetails.LoadIcon(icon);
            }
        }
    }

    class ModComparer : IComparer<ModInfo>
    {
        public int Compare(ModInfo x, ModInfo y) => Path.GetFileName(x.FilePath).CompareTo(Path.GetFileName(y.FilePath));
    }

    public partial class LauncherBehaviour : MonoBehaviour
    {
        List<ModInfo> mods = new List<ModInfo>();
        string LOADSON_ROOT;
        Texture2D grayTx;
        bool has_kmp;
        readonly DependencyPrompt dependencies = new DependencyPrompt();
        public void Start()
        {
            LOADSON_ROOT = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Loadson");
            grayTx = new Texture2D(1, 1);
            grayTx.SetPixel(0, 0, new Color(35f / 255f, 31f / 255f, 32f / 255f));
            grayTx.Apply();
            ReloadMods();
            modManagerScroll = new Vector2(0, 0);
            has_kmp = File.Exists(Path.Combine(LOADSON_ROOT, "KarlsonMP", "Preloader.dll"));
            KeyBinds.Load();
        }
        void ReloadMods()
        {
            showInfoMod = null;
            foreach (var mod in mods) Destroy(mod.Image);
            mods.Clear();
            string folder = Path.Combine(LOADSON_ROOT, "Mods");
            foreach (string directory in new[] { folder, Path.Combine(folder, "Disabled") })
            {
                try
                {
                    foreach (string file in Directory.GetFiles(directory))
                    {
                        if (!file.EndsWith(".klm", StringComparison.OrdinalIgnoreCase)) continue;
                        try { mods.Add(new ModInfo(file)); }
                        catch (Exception ex) { UnityEngine.Debug.LogWarning($"Skipping {file}: {ex.Message}"); }
                    }
                }
                catch (IOException ex) { UnityEngine.Debug.LogWarning(ex.Message); }
                catch (UnauthorizedAccessException ex) { UnityEngine.Debug.LogWarning(ex.Message); }
            }
            mods.Sort(new ModComparer());
        }

        bool init = false, showConfiguration = false;
        GUIStyle backdrop, plainLabel;
        string backdropText;
        Vector2 modManagerScroll;
        ModInfo showInfoMod = null, deletePromptMod = null;
        int buttonGap, configurationTab = 0, oldConfigurationTab;
        string[] configurationTabs = { "Graphics", "Input", "Mods" };

        void Recalc(int width, int height)
        {
            var baseSize = backdrop.CalcSize(new GUIContent("<b>LOADSON</b>"));
            // scale baseSize to screen
            baseSize *= height / baseSize.y;
            if (baseSize.x > width)
                baseSize *= width / baseSize.x;
            backdropText = $"<size={Mathf.FloorToInt(baseSize.y / 2)}><color=#413d3eff><b>LOADSON</b></color></size>";
            var widthLeft = width - 300;
            buttonGap = (widthLeft - 400) / 5;
            ignore_mouse[0] = new Rect(width / 2 - 125 + 7, height / 2 - 45 + 63, 115, 20);
            ignore_mouse[1] = new Rect(width / 2 - 125 + 129, height / 2 - 45 + 63, 115, 20);
        }

        public void OnGUI()
        {
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), grayTx, new Rect(0, 0, 1, 1));
            if (Entrypoint.ShouldRestartGame)
            {
                GUI.Window(0, new Rect(Screen.width / 2 - 100, Screen.height / 2 - 75, 200, 150), _ =>
                {
                    GUI.Label(new Rect(5, 20, 190, 200), "Because the Kernel (_Loadson.dll) was updated, you need to restart the game.\n(Or you opted out of updating the Kernel, in which case you <b>MUST</b> update it)");
                    if (GUI.Button(new Rect(0, 120, 200, 30), "Quit Game")) Application.Quit();
                }, "Restart required");
                return;
            }
            if (!init)
            {
                init = true;
                plainLabel = new GUIStyle(GUI.skin.label) { richText = false };
                backdrop = new GUIStyle(GUI.skin.label);
                backdrop.alignment = TextAnchor.MiddleCenter;
                Recalc(Screen.width, Screen.height);
                FilePicker.init();
            }
            if (DrawKarlsonMP() || DrawModPrompt()) return;
            if (dependencies.Visible)
            {
                dependencies.Draw();
                return;
            }
            FilePicker._ongui();
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), backdropText, backdrop);
            if (GUI.Button(new Rect(300 + buttonGap, Screen.height - 30, 100, 30), "<size=14>Start Loadson</size>"))
            {
                StartMods();
            }
            if (GUI.Button(new Rect(400 + 2 * buttonGap, Screen.height - 30, 100, 30), "<size=14>Start Vanilla</size>")) SceneManager.LoadScene(0);
            if (GUI.Button(new Rect(500 + 3 * buttonGap, Screen.height - 30, 100, 30), "<size=14>Configuration</size>")) showConfiguration = !showConfiguration;
            if (GUI.Button(new Rect(600 + 4 * buttonGap, Screen.height - 30, 100, 30), "<size=14>Exit Game</size>")) Application.Quit();
            if (GUI.Button(new Rect(Screen.width - 170, 0, 170, 30), has_kmp ? "Open KarlsonMP" : "Install KarlsonMP"))
                BeginKarlsonMP();

            if (GUI.Button(new Rect(300, 0, 100, 30), "<size=14>Install Mod</size>"))
                FilePicker.PickFile("Select mod to install", Environment.GetFolderPath(Environment.SpecialFolder.Desktop), new List<(string, string)> { ("KLM file", "*.klm"), ("KLMI file", "*.klmi"), }, (file) =>
                {
                    if (!File.Exists(file)) return;
                    InstallMod(file);
                }, () => { });
            GUI.Window(0, new Rect(0, 0, 300, Screen.height), _ =>
            {
                if (GUI.Button(new Rect(200, 0, 100, 20), "Open Folder"))
                    Process.Start(Path.Combine(LOADSON_ROOT, "Mods"));
                if (GUI.Button(new Rect(0, 0, 100, 20), "Refresh"))
                    ReloadMods();
                modManagerScroll = GUI.BeginScrollView(new Rect(5, 20, 295, Screen.height - 20), modManagerScroll, new Rect(0, 0, 275, mods.Count * 75));
                for (int i = 0; i < mods.Count; i++)
                {
                    GUI.BeginGroup(new Rect(0, 75 * i, 275, 70));
                    GUI.Box(new Rect(0, 0, 275, 70), "");
                    if (mods[i].Enabled != GUI.Toggle(new Rect(0, 0, 20, 20), mods[i].Enabled, ""))
                    {
                        var file = Path.GetFileName(mods[i].FilePath);
                        string newFile;
                        if (!mods[i].Enabled)
                            newFile = Path.Combine(LOADSON_ROOT, "Mods", file);
                        else
                            newFile = Path.Combine(LOADSON_ROOT, "Mods", "Disabled", file);
                        try
                        {
                            File.Move(mods[i].FilePath, newFile);
                            mods[i].Enabled = !mods[i].Enabled;
                            mods[i].FilePath = newFile;
                        }
                        catch (Exception ex) { Ask(ex.Message, "Close", null, ok => { }); }
                    }
                    GUI.DrawTexture(new Rect(25, 5, 60, 60), mods[i].Image, ScaleMode.ScaleToFit);
                    string displayName = (mods[i].isLegacy ? "[L] " : "") + mods[i].Name;
                    GUI.Label(new Rect(90, 0, 165, 25), displayName, plainLabel);
                    string trust = mods[i].Signer != null ? "Signed by " + mods[i].Signer :
                        ModPolicy.Mode == TrustMode.Strict ? "Unsigned (blocked)" :
                        ModPolicy.Approved(mods[i].Hash) ? "Unsigned (approved)" : "Unsigned";
                    GUI.Label(new Rect(90, 25, 165, 25), trust);
                    if (GUI.Button(new Rect(90, 50, 50, 20), "Info"))
                    {
                        showInfoMod = mods[i];
                        showInfoMod.Details.Reset();
                    }
                    if (GUI.Button(new Rect(145, 50, 50, 20), "Delete"))
                        deletePromptMod = mods[i];
                    GUI.EndGroup();
                }
                GUI.EndScrollView();
            }, "Mod Manager");

            if (showInfoMod != null)
                showInfoMod.Details.Draw(1, showInfoMod.FilePath, showInfoMod.Signer,
                    showInfoMod.Name, showInfoMod.Author, showInfoMod.Description, showInfoMod.Deps, showInfoMod.Image,
                    showInfoMod.isLegacy, showInfoMod.HasBundle, () => showInfoMod = null);

            if (deletePromptMod != null)
                GUI.ModalWindow(2, new Rect(Screen.width / 2 - 200, Screen.height / 2 - 43, 400, 87), _ =>
                {
                    GUI.Label(new Rect(5, 20, 400, 22), "Are you sure you want to delete " + deletePromptMod.Name + "?");
                    GUI.Label(new Rect(5, 40, 400, 22), "You won't be able to get it back unless you re-install it.");
                    if (GUI.Button(new Rect(5, 62, 192, 20), "Confirm delete"))
                    {
                        File.Delete(deletePromptMod.FilePath);
                        ReloadMods();
                        deletePromptMod = null;
                    }
                    if (GUI.Button(new Rect(203, 62, 192, 20), "Cancel"))
                    {
                        deletePromptMod = null;
                    }
                }, "Delete " + deletePromptMod.Name + "?");
            if (setBind != null)
                GUI.ModalWindow(4, new Rect(Screen.width / 2 - 125, Screen.height / 2 - 45, 250, 90), _ =>
                {
                    GUI.Label(new Rect(5, 20, 250, 100), "Press the new key you want to bind.");
                    if (GUI.Button(new Rect(7, 63, 115, 20), "Unbind"))
                    {
                        keybinds_changed = true;
                        setBind(KeyCode.None);
                        setBind = null;
                    }
                    if (GUI.Button(new Rect(129, 63, 115, 20), "Cancel"))
                        setBind = null;
                }, "Change Keybind");
            else if (showConfiguration)
                GUI.ModalWindow(3, new Rect(Screen.width / 2 - 200, Screen.height / 2 - 200, 400, 400), _ =>
                {
                    if (!need_restart)
                    {
                        if (GUI.Button(new Rect(5, 375, 390, 20), "Done"))
                        {
                            if (keybinds_changed) KeyBinds.Save();
                            showConfiguration = false;
                        }
                    }
                    else
                    {
                        if (GUI.Button(new Rect(5, 375, 390, 20), "Apply and <color=yellow>Quit Game</color>"))
                        {
                            if (keybinds_changed) KeyBinds.Save();
                            Application.Quit();
                        }
                    }
                    oldConfigurationTab = configurationTab;
                    configurationTab = GUI.Toolbar(new Rect(5, 20, 390, 20), configurationTab, configurationTabs);
                    if(configurationTab != oldConfigurationTab)
                        Recalc(Screen.width, Screen.height);
                    if (configurationTab == 0)
                    { // Graphics tab
                        GUI.Label(new Rect(5, 50, 200, 20), "Screen resolution");
                        cfg_graph_scroll_resolution = GUI.BeginScrollView(new Rect(130, 50, 150, 100), cfg_graph_scroll_resolution, new Rect(0, 0, 130, 20 * cfg_graph_scroll_count));
                        int i = 0;
                        var seen = new HashSet<(int, int)>();
                        foreach (var res in Screen.resolutions)
                        {
                            if (!seen.Add((res.width, res.height)))
                                continue;
                            bool current = Screen.width == res.width && Screen.height == res.height;
                            if (GUI.Button(new Rect(0, 20 * i++, 130, 20), $"{(current ? "<color=green>" : "")}{res.width}x{res.height}{(current ? "</color>" : "")}"))
                            {
                                Screen.SetResolution(res.width, res.height, !windowed, res.refreshRate);
                                Recalc(res.width, res.height);
                            }
                        }
                        cfg_graph_scroll_count = i;
                        GUI.EndScrollView();
                        GUI.Label(new Rect(5, 160, 200, 20), "Graphics Quality");
                        cfg_graph_scroll_quality = GUI.BeginScrollView(new Rect(130, 160, 150, 100), cfg_graph_scroll_quality, new Rect(0, 0, 130, 20 * QualitySettings.names.Length));
                        i = 0;
                        foreach (var name in QualitySettings.names)
                        {
                            bool current = QualitySettings.GetQualityLevel() == i;
                            if (GUI.Button(new Rect(0, 20 * i, 130, 20), $"{(current ? "<color=green>" : "")}{name}{(current ? "</color>" : "")}"))
                                QualitySettings.SetQualityLevel(i, true);
                            i++;
                        }
                        GUI.EndScrollView();
                        GUI.Label(new Rect(5, 270, 200, 50), "Select Monitor\n<color=yellow>(Requires game restart)</color>");
                        cfg_graph_scroll_screen = GUI.BeginScrollView(new Rect(130, 270, 150, 100), cfg_graph_scroll_screen, new Rect(0, 0, 130, 20 * Display.displays.Length));
                        for (i = 0; i < Display.displays.Length; ++i)
                        {
                            bool current = PlayerPrefs.GetInt("UnitySelectMonitor") == i;
                            if (GUI.Button(new Rect(0, 20 * i, 130, 20), $"{(current ? "<color=green>" : "")}Display {i + 1}{(current ? "</color>" : "")}"))
                            {
                                PlayerPrefs.SetInt("UnitySelectMonitor", i);
                                need_restart = true;
                            }
                        }
                        GUI.EndScrollView();
                        bool old_windowed = windowed;
                        windowed = GUI.Toggle(new Rect(300, 50, 150, 20), windowed, "Windowed");
                        if (old_windowed != windowed)
                        {
                            Screen.SetResolution(Screen.width, Screen.height, !windowed);
                            Recalc(Screen.width, Screen.height);
                        }
                    }
                    else if (configurationTab == 2)
                        DrawPolicy();
                    else
                    { // Input tab
                        GUI.Label(new Rect(50, 40, 100, 25), "Control");
                        GUI.Label(new Rect(180, 40, 100, 25), "Primary");
                        GUI.Label(new Rect(305, 40, 100, 25), "Secondary");
                        RenderControl(1, "Horizontal (Right)", KeyBinds.Horizontal_Right);
                        RenderControl(2, "Horizontal (Left)", KeyBinds.Horizontal_Left);
                        RenderControl(3, "Vertical (Forward)", KeyBinds.Vertical_Forward);
                        RenderControl(4, "Vertical (Back)", KeyBinds.Vertical_Back);
                        RenderControl(5, "Fire", KeyBinds.Fire1);
                        RenderControl(6, "Crouch", KeyBinds.Crouch);
                        RenderControl(7, "Jump", KeyBinds.Jump);
                        RenderControl(8, "Cancel (pause)", KeyBinds.Cancel);
                        RenderControl(9, "Pickup", KeyBinds.Pickup);
                        RenderControl(10, "Drop", KeyBinds.Drop);
                    }
                }, "Karlson Configuration");
        }
        void RenderControl(int offset, string name, KeyCode[] binds)
        {
            GUI.Label(new Rect(5, 35 + 27 * offset, 130, 25), name);
            if (GUI.Button(new Rect(140, 35 + 27 * offset, 120, 25), binds[0].ToString()))
                setBind = bind => binds[0] = bind;
            if (GUI.Button(new Rect(270, 35 + 27 * offset, 120, 25), binds[1].ToString()))
                setBind = bind => binds[1] = bind;
        }
        static readonly KeyCode[] allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
        public void Update()
        {
            if (PollKarlsonMP() || PollMods()) return;
            if (dependencies.ReadyToLaunch())
            {
                StartUpdates();
                return;
            }
            if (setBind == null)
                return;
            if (!Input.anyKeyDown)
                return;
            KeyCode key = KeyCode.None;
            for (int i = 0; i < allKeys.Length; ++i)
            {
                if (Input.GetKeyDown(allKeys[i]))
                {
                    key = allKeys[i];
                    break;
                }
            }
            if (key == KeyCode.None)
                return;
            if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse0 && IgnoreMouse())
                return;
            setBind(key);
            setBind = null;
            keybinds_changed = true;
        }
        bool IgnoreMouse()
        {
            var p = Input.mousePosition;
            p.y = Screen.height - p.y;
            return ignore_mouse[0].Contains(p) || ignore_mouse[1].Contains(p);
        }
        int cfg_graph_scroll_count = 0;
        Vector2 cfg_graph_scroll_resolution = new Vector2(0, 0), cfg_graph_scroll_quality = new Vector2(0, 0), cfg_graph_scroll_screen = new Vector2(0, 0), cfg_input_scroll = new Vector2(0, 0);
        Action<KeyCode> setBind = null;
        Rect[] ignore_mouse = new Rect[2];
        bool windowed = !Screen.fullScreen;
        bool need_restart = false;
        bool keybinds_changed = false;

        static bool loaded = false;
        void Load()
        {
            if (loaded)
                return;
            loaded = true;
            var asm = Assembly.LoadFrom(Path.Combine(LOADSON_ROOT, "Internal", "Loadson.dll"));
            asm.GetType("LoadsonInternal.Loader").GetMethod("Start").Invoke(null, new object[] { Entrypoint.HasDiscordAPI });
            Destroy(gameObject);
        }
    }
}
