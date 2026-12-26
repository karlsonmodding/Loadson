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
            var launcher = new GameObject("Launcher");
            try
            {
                // Report startup errors to the updater before it closes its recovery UI.
                launcher.AddComponent<LauncherBehaviour>().Initialize();
            }
            catch
            {
                launcher.SetActive(false);
                UnityEngine.Object.Destroy(launcher);
                throw;
            }
        }
    }

    class ModInfo
    {
        public string Signer;
        public bool SpeedrunApproved => SpeedrunApprovals.Contains(Hash);
        public bool Trusted => SpeedrunApproved || Signer != null;
        public string SignatureError;
        public string TrustStatus => SignatureError != null ? "Invalid signature — blocked. See Info for details." :
            SpeedrunApproved ? "Approved for speedruns by Loadson (SHA-256)" :
            Signer == ModPackage.VerifiedSigner ? "Verified by Loadson maintainers" :
            Signer != null ? "Signed by " + Signer :
            (ModPolicy.Approved(Hash) ? "Unsigned — locally approved" : "Unsigned mod") +
            (ModPolicy.Mode == TrustMode.Strict ? "\nBlocked by Strict mode" : "");
        public string Hash;
        public ModDetails Details;
        public string GUID;
        public string Name;
        public string Author;
        public string Description;
        public Texture2D Image;
        public string[] Deps;
        public bool HasBundle;
        public string FilePath;
        public bool Enabled;
        public bool isLegacy;

        string Inspect(byte[] binary)
        {
            Details = new ModDetails(binary);
            return Details.Id;
        }

        public ModInfo(string filePath, bool loadImage = true, bool showInvalid = false)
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
                    br.ReadLegacyHeader(x);
                    Deps = Array.Empty<string>();
                }
                else if (x == ModPackage.Signed)
                {
                    ModPackage package = null;
                    try
                    {
                        package = SpeedrunApproved ? ModPackage.ReadPayload(br, x) :
                            ModPackage.Read(br, x, Inspect, contents => package = contents);
                    }
                    catch (Exception ex) when (showInvalid)
                    {
                        SignatureError = ex.Message;
                        if (package == null) return;
                        try { GUID = Inspect(package.Binary); }
                        catch (Exception) { Details = null; }
                        if (loadImage) Image = ModDetails.LoadIcon(package.Icon);
                        return;
                    }
                    Signer = package.Signer;
                    GUID = package.AssemblyId ?? Inspect(package.Binary);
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
        Texture2D grayTx, unsignedBadge, localBadge, signedBadge, invalidBadge, approvedBadge, speedrunBadge;

        static Texture2D LoadBadge(string name)
        {
            var texture = new Texture2D(2, 2);
            using (var stream = typeof(LauncherBehaviour).Assembly.GetManifestResourceStream("Launcher.Assets.Badge" + name + ".png"))
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                texture.LoadImage(buffer.ToArray());
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        void OnDestroy()
        {
            foreach (var mod in mods) Destroy(mod.Image);
            Destroy(grayTx);
            Destroy(unsignedBadge);
            Destroy(localBadge);
            Destroy(signedBadge);
            Destroy(invalidBadge);
            Destroy(approvedBadge);
            Destroy(speedrunBadge);
        }

        bool has_kmp, legacy_input;
        internal void Initialize()
        {
            LOADSON_ROOT = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Loadson");
            legacy_input = File.Exists(Path.Combine(LOADSON_ROOT, "legacy-input.flag"));
            grayTx = new Texture2D(1, 1);
            grayTx.SetPixel(0, 0, new Color(35f / 255f, 31f / 255f, 32f / 255f));
            grayTx.Apply();
            unsignedBadge = LoadBadge("Unsigned");
            localBadge = LoadBadge("Local");
            signedBadge = LoadBadge("Signed");
            invalidBadge = LoadBadge("Invalid");
            approvedBadge = LoadBadge("Approved");
            speedrunBadge = LoadBadge("Speedrun");
            ReloadMods();
            modManagerScroll = new Vector2(0, 0);
            has_kmp = File.Exists(Path.Combine(LOADSON_ROOT, "KarlsonMP", "KarlsonMP.dll"));
            KeyBinds.Load();
            if (!Entrypoint.ShouldRestartGame) bulletin = Task.Run(ReadBulletin);
        }
        void ToggleMod(ModInfo mod)
        {
            if (!mod.Enabled)
            {
                if (mod.SignatureError != null)
                    throw new InvalidDataException("Cannot enable a mod with an invalid signature.");
                var existing = mods.FirstOrDefault(other => other.Enabled && other.SignatureError == null &&
                    string.Equals(other.GUID, mod.GUID, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                    throw new InvalidDataException($"{mod.GUID} is already enabled as {Path.GetFileName(existing.FilePath)}. Disable that copy first.");
            }

            string directory = Path.Combine(LOADSON_ROOT, "Mods");
            if (mod.Enabled) directory = Path.Combine(directory, "Disabled");
            Directory.CreateDirectory(directory);
            string destination = Path.Combine(directory, Path.GetFileName(mod.FilePath));
            string stem = Path.GetFileNameWithoutExtension(mod.FilePath);
            for (int copy = 2; File.Exists(destination) || Directory.Exists(destination); copy++)
                destination = Path.Combine(directory, $"{stem} ({copy}).klm");

            File.Move(mod.FilePath, destination);
            mod.FilePath = destination;
            mod.Enabled = !mod.Enabled;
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
                    Directory.CreateDirectory(directory);
                    foreach (string file in Directory.GetFiles(directory))
                    {
                        if (!file.EndsWith(".klm", StringComparison.OrdinalIgnoreCase)) continue;
                        try { mods.Add(new ModInfo(file, showInvalid: true)); }
                        catch (Exception ex) { UnityEngine.Debug.LogWarning($"Skipping {file}: {ex.Message}"); }
                    }
                }
                catch (IOException ex) { UnityEngine.Debug.LogWarning(ex.Message); }
                catch (UnauthorizedAccessException ex) { UnityEngine.Debug.LogWarning(ex.Message); }
            }
            mods.Sort(new ModComparer());
        }

        bool init = false, showConfiguration = false;
        GUIStyle backdrop, inputHeader, sidebarName, sidebarMeta, badgeTooltip;
        string backdropText, versionText;
        Vector2 versionOffset, versionSize;
        Vector2 modManagerScroll;
        ModInfo showInfoMod = null, deletePromptMod = null;
        int buttonGap, configurationTab = 0, oldConfigurationTab;
        string[] configurationTabs = { "Graphics", "Input", "Loadson" };
        bool buttonsTwoRows = false;

        void Recalc(int width, int height)
        {
            var baseSize = backdrop.CalcSize(new GUIContent("<b>LOADSON</b>"));
            // scale baseSize to screen
            baseSize *= height / baseSize.y;
            if (baseSize.x > width)
                baseSize *= width / baseSize.x;
            int titleFontSize = Mathf.FloorToInt(baseSize.y / 2);
            backdropText = $"<size={titleFontSize}><color=#413d3eff><b>LOADSON</b></color></size>";
            int versionFontSize = Mathf.Clamp(Mathf.RoundToInt(baseSize.y / 13), 13, 29);
            versionText = $"<size={versionFontSize}>v{LoadsonBuild.Version}</size>";
            var titleSize = backdrop.CalcSize(new GUIContent(backdropText));
            versionSize = backdrop.CalcSize(new GUIContent(versionText));
            // CalcSize includes the line spacing and the blank space after the last glyph.
            var titleEnd = EndGlyph('N', titleFontSize, FontStyle.Bold);
            var digit = EndGlyph(LoadsonBuild.Version[LoadsonBuild.Version.Length - 1], versionFontSize, FontStyle.Normal);
            float gap = Mathf.Round(versionFontSize * 0.25f);
            versionOffset = new Vector2(
                titleSize.x / 2f - titleEnd.rightBearing - versionSize.x + digit.rightBearing,
                (titleEnd.height + digit.height - versionSize.y) / 2f + gap);
            var widthLeft = width - 300;
            buttonGap = (widthLeft - 400) / 5;
            if (buttonGap > 0) buttonsTwoRows = false;
            else { buttonsTwoRows = true; buttonGap = (widthLeft - 200) / 3; }
            ignore_mouse[0] = new Rect(width / 2 - 125 + 7, height / 2 - 45 + 63, 115, 20);
            ignore_mouse[1] = new Rect(width / 2 - 125 + 129, height / 2 - 45 + 63, 115, 20);
        }

        Rect BottomButton(int index)
        {
            if(buttonsTwoRows)
            {
                switch (index)
                {
                    case 0: return new Rect(300 + buttonGap, Screen.height - 80, 100, 30);
                    case 1: return new Rect(400 + 2 * buttonGap, Screen.height - 80, 100, 30);
                    case 2: return new Rect(300 + buttonGap, Screen.height - 30, 100, 30);
                    case 3: return new Rect(400 + 2 * buttonGap, Screen.height - 30, 100, 30);
                }
                return Rect.zero;
            }
            switch (index)
            {
                case 0: return new Rect(300 + buttonGap, Screen.height - 30, 100, 30);
                case 1: return new Rect(400 + 2 * buttonGap, Screen.height - 30, 100, 30);
                case 2: return new Rect(500 + 3 * buttonGap, Screen.height - 30, 100, 30);
                case 3: return new Rect(600 + 4 * buttonGap, Screen.height - 30, 100, 30);
            }
            return Rect.zero;
        }

        (float rightBearing, float height) EndGlyph(char character, int size, FontStyle style)
        {
            var font = backdrop.font ?? GUI.skin.font;
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            font.RequestCharactersInTexture(character.ToString(), size, style);
            if (font.GetCharacterInfo(character, out var glyph, size, style))
                return (glyph.advance - glyph.maxX, glyph.maxY - glyph.minY);
            return (size * 0.08f, size * 0.72f);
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
                sidebarMeta = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13, richText = false, wordWrap = false, clipping = TextClipping.Clip,
                    alignment = TextAnchor.MiddleLeft, padding = new RectOffset(2, 2, 0, 0)
                };
                sidebarName = new GUIStyle(sidebarMeta) { fontSize = 14, fontStyle = FontStyle.Bold };
                badgeTooltip = new GUIStyle(sidebarMeta)
                {
                    wordWrap = true, padding = new RectOffset(9, 9, 6, 6)
                };
                badgeTooltip.normal.background = grayTx;
                badgeTooltip.normal.textColor = Color.white;
                inputHeader = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
                backdrop = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter
                };
                Recalc(Screen.width, Screen.height);
            }
            if (DrawKarlsonMP() || DrawModPrompt()) return;
            PollBulletin();
            if (bulletinOpen) DrawBulletin();
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), backdropText, backdrop);
            var versionPosition = new Vector2(Screen.width / 2f, Screen.height / 2f) + versionOffset;
            GUI.Label(new Rect(Mathf.Round(versionPosition.x), Mathf.Round(versionPosition.y),
                versionSize.x, versionSize.y), versionText, backdrop);

            if (GUI.Button(BottomButton(0), "<size=14>Start Vanilla</size>")) LoadVanilla();
            if (GUI.Button(BottomButton(1), "<size=14>Start Loadson</size>")) StartMods();
            if (GUI.Button(BottomButton(2), "<size=14>Configuration</size>")) showConfiguration = !showConfiguration;
            if (GUI.Button(BottomButton(3), "<size=14>Exit Game</size>")) Application.Quit();

            if (GUI.Button(new Rect(Screen.width - 170, 0, 170, 30), has_kmp ? "Open KarlsonMP" : "Install KarlsonMP")) BeginKarlsonMP();

            DrawBulletinButton();
            GUI.Window(0, new Rect(0, 0, 300, Screen.height), _ =>
            {
                if (GUI.Button(new Rect(200, 0, 100, 20), "Open Folder"))
                    Process.Start(Path.Combine(LOADSON_ROOT, "Mods"));
                if (GUI.Button(new Rect(0, 0, 100, 20), "Refresh"))
                    ReloadMods();
                const int rowHeight = 84;
                ModInfo hoveredBadge = null;
                modManagerScroll = GUI.BeginScrollView(new Rect(5, 20, 295, Screen.height - 20), modManagerScroll, new Rect(0, 0, 275, mods.Count * rowHeight));
                for (int i = 0; i < mods.Count; i++)
                {
                    var mod = mods[i];
                    GUI.BeginGroup(new Rect(0, rowHeight * i, 275, rowHeight - 4));
                    GUI.Box(new Rect(0, 0, 275, rowHeight - 4), "");
                    if (mod.Enabled != GUI.Toggle(new Rect(0, 0, 20, 20), mod.Enabled, ""))
                    {
                        try { ToggleMod(mod); }
                        catch (Exception ex) { Ask(ex.Message, "Close", null, ok => { }); }
                    }
                    if (mod.Image != null)
                        GUI.DrawTexture(new Rect(25, 10, 60, 60), mod.Image, ScaleMode.ScaleToFit);
                    var badge = mod.SignatureError != null ? invalidBadge :
                        mod.SpeedrunApproved ? speedrunBadge :
                        mod.Signer == ModPackage.VerifiedSigner ? approvedBadge :
                        mod.Signer != null ? signedBadge :
                        ModPolicy.Approved(mod.Hash) ? localBadge : unsignedBadge;
                    var badgeRect = new Rect(70, 55, 20, 20);
                    GUI.DrawTexture(badgeRect, badge);
                    if (badgeRect.Contains(Event.current.mousePosition)) hoveredBadge = mod;
                    GUI.Label(new Rect(92, 1, 180, 19), mod.Name, sidebarName);
                    GUI.Label(new Rect(92, 19, 180, 18), mod.Details == null ? "Version unavailable" : "v" + mod.Details.Version, sidebarMeta);
                    GUI.Label(new Rect(92, 36, 180, 18), mod.Author, sidebarMeta);
                    if (GUI.Button(new Rect(92, 56, 50, 20), "Info"))
                    {
                        if (mod.SignatureError != null)
                            Ask($"Invalid signature — blocked\n{Path.GetFileName(mod.FilePath)}\n{mod.SignatureError}", "Close", null, ok => { });
                        else
                        {
                            showInfoMod = mod;
                            mod.Details.Reset();
                        }
                    }
                    if (GUI.Button(new Rect(147, 56, 50, 20), "Delete"))
                        deletePromptMod = mod;
                    GUI.EndGroup();
                }
                GUI.EndScrollView();
                // Draw outside the scroll view so the tooltip can extend past its row.
                var mouse = Event.current.mousePosition;
                if (hoveredBadge != null && mouse.y >= 20 && showInfoMod == null && deletePromptMod == null && !showConfiguration)
                {
                    var text = new GUIContent(hoveredBadge.TrustStatus);
                    float width = Mathf.Min(280, badgeTooltip.CalcSize(text).x + 2);
                    float height = badgeTooltip.CalcHeight(text, width);
                    float x = Mathf.Min(mouse.x + 12, 290 - width);
                    float y = mouse.y + 16 + height < Screen.height ? mouse.y + 16 : mouse.y - height - 12;
                    GUI.Label(new Rect(x, y, width, height), text, badgeTooltip);
                }
            }, "Mod Manager");

            if (showInfoMod != null)
                showInfoMod.Details.Draw(1, showInfoMod.FilePath, showInfoMod.Signer,
                    showInfoMod.Name, showInfoMod.Author, showInfoMod.Description, showInfoMod.Deps, showInfoMod.Image,
                    showInfoMod.isLegacy, showInfoMod.HasBundle, () => showInfoMod = null,
                    showInfoMod.TrustStatus, showInfoMod.SpeedrunApproved);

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
                        GUI.Label(new Rect(5, 270, 200, 75), "Select Monitor\n<color=yellow>Requires\ngame restart</color>");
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
                    else if (configurationTab == 1)
                    { // Input tab
                        GUI.Label(ControlColumn(40, 22), "Control", inputHeader);
                        GUI.Label(PrimaryColumn(40, 22), "Primary", inputHeader);
                        GUI.Label(SecondaryColumn(40, 22), "Secondary", inputHeader);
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

                        GUI.Label(new Rect(5, 335, 390, 110), "These inputs are only relevant if you launch with <b>Loadson</b>. Vanilla keybinds can only be modified from the game's configuration.");
                    }
                    else
                    {
                        DrawPolicy();
                    }
                }, "Karlson Configuration");
        }
        static Rect ControlColumn(int y, int height) => new Rect(5, y, 130, height);
        static Rect PrimaryColumn(int y, int height) => new Rect(140, y, 120, height);
        static Rect SecondaryColumn(int y, int height) => new Rect(270, y, 120, height);

        void RenderControl(int offset, string name, KeyCode[] binds)
        {
            int y = 35 + 27 * offset;
            GUI.Label(ControlColumn(y, 25), name);
            if (GUI.Button(PrimaryColumn(y, 25), binds[0].ToString()))
                setBind = bind => binds[0] = bind;
            if (GUI.Button(SecondaryColumn(y, 25), binds[1].ToString()))
                setBind = bind => binds[1] = bind;
        }
        static readonly KeyCode[] allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
        public void Update()
        {
            if (PollKarlsonMP() || PollMods()) return;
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

        void LoadVanilla()
        {
            Destroy(gameObject);
            SceneManager.LoadScene(0);
        }

        static bool loaded = false;
        void Load()
        {
            if (loaded)
                return;
            loaded = true;
            ForcedCultureInfo.Install();
            var asm = Assembly.LoadFrom(Path.Combine(LOADSON_ROOT, "Internal", "Loadson.dll"));
            asm.GetType("LoadsonInternal.Loader").GetMethod("Start").Invoke(null, new object[] { Entrypoint.HasDiscordAPI });
            Destroy(gameObject);
        }
    }
}
