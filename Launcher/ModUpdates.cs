using LoadsonPackages;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Launcher
{
    public partial class LauncherBehaviour
    {
        const string CheckUpdates = "Loadson.CheckModUpdates";
        readonly Queue<ModInfo> waiting = new Queue<ModInfo>();
        string message, accept, decline;
        Action<bool> answer;
        Vector2 promptScroll;
        Task<byte[]> transfer;
        CancellationTokenSource cancellation;
        ModInfo current;
        Version offered;

        void DrawPolicy()
        {
            GUI.Label(new Rect(12, 49, 376, 25), "Mod loading policy");
            var mode = (TrustMode)GUI.Toolbar(new Rect(12, 76, 376, 28), (int)ModPolicy.Mode,
                new[] { "Permissive", "Standard", "Strict" });
            if (mode != ModPolicy.Mode) ModPolicy.Mode = mode;
            string description = mode == TrustMode.Strict ? "Only verified signed mods can be installed and loaded."
                : mode == TrustMode.Standard ? "Ask before running unsigned mods. Approval applies only to the exact file you reviewed."
                : "Allow unsigned mods without asking.";
            GUI.Label(new Rect(12, 112, 376, 65), description);
            bool check = PlayerPrefs.GetInt(CheckUpdates, 1) == 1;
            if (check != GUI.Toggle(new Rect(12, 182, 376, 28), check, "Check signed mods for updates at launch"))
            {
                PlayerPrefs.SetInt(CheckUpdates, check ? 0 : 1);
                PlayerPrefs.Save();
            }
            GUI.Label(new Rect(12, 216, 376, 110),
                "Enabled mods can contact their publisher's HTTPS update source. Loadson asks before installing an update. Invalid signatures are rejected in every mode.");
        }

        void Ask(string text, string yes, string no, Action<bool> callback)
        {
            message = text;
            accept = yes;
            decline = no;
            answer = callback;
            promptScroll = Vector2.zero;
        }

        bool DrawModPrompt()
        {
            if (answer == null && transfer == null) return false;
            float w = Mathf.Min(Screen.width - 12, 520), h = Mathf.Min(Screen.height - 12, 244);
            GUI.ModalWindow(6, new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), _ =>
            {
                var style = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                var content = new GUIContent(message);
                float body = style.CalcHeight(content, w - 52) + 6;
                promptScroll = GUI.BeginScrollView(new Rect(12, 28, w - 24, h - 78), promptScroll,
                    new Rect(0, 0, w - 52, body));
                GUI.Label(new Rect(0, 0, w - 52, body), content, style);
                GUI.EndScrollView();
                if (transfer != null)
                {
                    if (GUI.Button(new Rect(12, h - 40, w - 24, 30), "Skip updates and launch"))
                    {
                        cancellation.Cancel();
                        var source = cancellation;
                        transfer.ContinueWith(task =>
                        {
                            if (task.IsFaulted) task.Exception.Handle(error => true);
                            source.Dispose();
                        }, TaskScheduler.Default);
                        transfer = null;
                        waiting.Clear();
                        Load();
                    }
                    return;
                }
                float half = (w - 30) / 2;
                bool yes = GUI.Button(new Rect(12, h - 40, decline == null ? w - 24 : half, 30), accept);
                if (yes || (decline != null && GUI.Button(new Rect(18 + half, h - 40, half, 30), decline)))
                {
                    var callback = answer;
                    answer = null;
                    callback(yes);
                }
            }, "Loadson mods");
            return true;
        }

        void InstallMod(string file, string confirmed = null)
        {
            try
            {
                ModInstaller.Install(LOADSON_ROOT, file, (preview, wrapperHash) =>
                {
                    string hash = wrapperHash ?? preview.Hash;
                    if (confirmed != null && hash != confirmed)
                        throw new InvalidDataException("File changed during approval. Select it again.");
                    if (preview.Signer != null || ModPolicy.Mode == TrustMode.Permissive) return true;
                    if (ModPolicy.Mode == TrustMode.Strict)
                        throw new InvalidDataException("Strict mode blocks unsigned mods.");
                    bool downgrade = mods.Any(mod => mod.Signer != null && (mod.GUID == preview.GUID ||
                        string.Equals(Path.GetFileNameWithoutExtension(mod.FilePath), Path.GetFileNameWithoutExtension(file),
                            StringComparison.OrdinalIgnoreCase)));
                    if (confirmed == null && (downgrade || !ModPolicy.Approved(hash)))
                    {
                        Ask($"Install unsigned mod {preview.GUID}?\n{Path.GetFileName(file)}\n" +
                            (downgrade ? "A signed copy is already installed.\n" : "") +
                            (wrapperHash == null ? "" : "This legacy installer may replace shared DLLs.\n") +
                            $"Mods run with your user permissions.\nSHA-256: {hash}",
                            "Approve and install", "Cancel", ok => { if (ok) InstallMod(file, hash); });
                        return false;
                    }
                    ModPolicy.Approve(hash);
                    if (wrapperHash != null) ModPolicy.Approve(preview.Hash);
                    return true;
                });
                ReloadMods();
            }
            catch (Exception ex) { Ask("Installation failed.\n" + ex.Message, "Close", null, ok => { }); }
        }

        void StartMods()
        {
            ReloadMods();
            waiting.Clear();
            if (ModPolicy.Mode == TrustMode.Standard)
                foreach (var mod in mods.Where(m => m.Enabled && m.Signer == null && !ModPolicy.Approved(m.Hash)))
                    waiting.Enqueue(mod);
            NextApproval();
        }

        void NextApproval()
        {
            if (waiting.Count == 0)
            {
                if (Application.platform == RuntimePlatform.LinuxPlayer) dependencies.Start();
                else StartUpdates();
                return;
            }
            var mod = waiting.Dequeue();
            Ask($"Allow unsigned mod {mod.GUID}?\n{Path.GetFileName(mod.FilePath)}\n" +
                $"Mods run with your user permissions. Approval lasts until this file changes.\nSHA-256: {mod.Hash}",
                "Approve and remember", "Skip this launch", ok =>
                {
                    if (ok) ModPolicy.Approve(mod.Hash);
                    NextApproval();
                });
        }

        void StartUpdates()
        {
            if (!dependencies.Offline && PlayerPrefs.GetInt(CheckUpdates, 1) == 1)
                foreach (var mod in mods.Where(m => m.Enabled && m.Signer != null && m.Details.UpdateUrl != null))
                    waiting.Enqueue(mod);
            NextUpdate();
        }

        void NextUpdate()
        {
            if (waiting.Count == 0) { Load(); return; }
            current = waiting.Dequeue();
            offered = null;
            Fetch(current.Details.UpdateUrl + ".version", 128);
        }

        void Fetch(string url, int limit)
        {
            message = (offered == null ? "Checking for updates to " : "Downloading ") + current.GUID + "...";
            promptScroll = Vector2.zero;
            int timeout = offered == null ? 10000 : 120000;
            cancellation = new CancellationTokenSource(timeout);
            var token = cancellation.Token;
            transfer = Task.Run(() =>
            {
                using (var client = new LoadsonAPI.HttpClient { Timeout = timeout })
                {
                    var response = client.Send("GET", url, progress: bytes =>
                    {
                        if (bytes > limit) throw new InvalidDataException("Update response too large.");
                    }, cancellationToken: token);
                    if (response.StatusCode != 200) throw new IOException("HTTP " + response.StatusCode);
                    return response.Data;
                }
            }, token);
        }

        bool PollMods()
        {
            if (answer != null) return true;
            if (transfer == null) return false;
            if (!transfer.IsCompleted) return true;
            var completed = transfer;
            transfer = null;
            cancellation.Dispose();
            try
            {
                var bytes = completed.GetAwaiter().GetResult();
                if (offered == null)
                {
                    offered = Version.Parse(Encoding.ASCII.GetString(bytes).Trim());
                    if (offered > current.Details.Version)
                    {
                        Ask($"Update {current.GUID} by {current.Signer}?\n" +
                            $"{current.Details.Version} to {offered}\n{current.Details.UpdateUrl}",
                            "Download and install", "Skip", ok =>
                            {
                                if (ok) Fetch(current.Details.UpdateUrl, 128 * 1024 * 1024);
                                else NextUpdate();
                            });
                        return true;
                    }
                }
                else ReplaceMod(current, offered, bytes);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"Update for {current.GUID} failed: {ex}");
                if (offered != null)
                {
                    Ask($"Could not update {current.GUID}.\n{ex.Message}", "Continue", null, ok => NextUpdate());
                    return true;
                }
            }
            NextUpdate();
            return true;
        }

        internal static void ReplaceMod(ModInfo installed, Version version, byte[] bytes)
        {
            string temp = installed.FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                var candidate = new ModInfo(temp, false);
                if (installed.Signer == null || candidate.Signer != installed.Signer || candidate.GUID != installed.GUID ||
                    candidate.Details.Version != version || version <= installed.Details.Version)
                    throw new InvalidDataException("Unexpected publisher, mod ID or version.");
                if (ModPolicy.Hash(installed.FilePath) != installed.Hash)
                    throw new IOException("The installed mod changed during the update.");
                File.Replace(temp, installed.FilePath, null);
            }
            finally { File.Delete(temp); }
        }
    }
}
