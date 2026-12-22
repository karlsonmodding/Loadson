using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Launcher
{
    internal sealed class DependencyPrompt
    {
        private Task<LinuxDependencies> check;
        private bool copied;
        private bool continueOffline;
        internal bool Offline { get; private set; }
        internal bool Visible => check != null;

        internal void Start()
        {
            copied = false;
            check = Task.Run(LinuxDependencies.Check);
        }

        // Called from LauncherBehaviour.Update so Unity work stays on the main thread.
        internal bool ReadyToLaunch()
        {
            if (continueOffline)
            {
                continueOffline = false;
                Offline = true;
                try { LinuxDependencies.SetOffline(); }
                catch (Exception ex) { UnityEngine.Debug.LogWarning("Loadson.Net unavailable: " + ex.Message); }
            }
            else if (!Visible || !check.IsCompleted || check.IsFaulted || check.Result != null)
                return false;

            check = null;
            return true;
        }

        internal void Draw()
        {
            const int width = 500, height = 254;
            GUI.ModalWindow(5, new Rect((Screen.width - width) / 2, (Screen.height - height) / 2,
                width, height), DrawWindow, "Loadson networking");
        }

        private void DrawWindow(int id)
        {
            bool checking = !check.IsCompleted;
            var failure = checking || check.IsFaulted ? null : check.Result;
            string message = checking ? "Checking libcurl and verifying the HTTPS connection to GitHub..."
                : check.IsFaulted ? "Could not check the networking dependencies."
                : failure?.Message ?? "Secure connection verified.";
            GUI.Label(new Rect(12, 26, 476, 54), message);
            if (failure?.Command != null)
            {
                GUI.Label(new Rect(12, 80, 476, 22), "Run in a terminal, then retry (" + (failure.Distribution ?? "Linux") + ")");
                GUI.Label(new Rect(12, 103, 365, 42), failure.Command, GUI.skin.box);
                if (GUI.Button(new Rect(382, 108, 106, 30), copied ? "Copied" : "Copy command"))
                {
                    GUIUtility.systemCopyBuffer = failure.Command;
                    copied = true;
                }
            }
            else if (failure?.SuggestPackages == true)
                GUI.Label(new Rect(12, 80, 476, 60), "Use your distribution's package manager to install libcurl.so.4 and ca-certificates, then retry.");

            GUI.Label(new Rect(12, 150, 476, 54),
                "Continue offline to start your enabled mods with Loadson.Net disabled for this session. Other networking is unaffected.");
            if (!checking && GUI.Button(new Rect(12, 212, 90, 30), "Retry")) Start();
            if (GUI.Button(new Rect(107, 212, 166, 30), "Continue offline")) continueOffline = true;
            if (GUI.Button(new Rect(278, 212, 90, 30), "Back")) check = null;
            if (GUI.Button(new Rect(373, 212, 115, 30), "Quit game")) Application.Quit();
        }
    }
}
