using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Launcher
{
    public partial class LauncherBehaviour
    {
        const string KmpUrl = "https://raw.githubusercontent.com/karlsonmodding/KarlsonMP/refs/heads/deploy/";
        Task<Func<string, byte[]>> kmpUpdate;
        CancellationTokenSource kmpCancellation;
        volatile string kmpStatus;
        static Func<string, byte[]> readKmp;

        void BeginKarlsonMP()
        {
            kmpStatus = "Checking the KarlsonMP release...";
            kmpCancellation = new CancellationTokenSource();
            var token = kmpCancellation.Token;
            kmpUpdate = Task.Run(() => InstallKarlsonMP(token), token);
        }

        Func<string, byte[]> InstallKarlsonMP(CancellationToken token)
        {
            return Updater.KarlsonMPRelease.Install(
                (path, limit) => LoadsonInternal.Https.Download(KmpUrl + path, limit, token),
                (done, total) => kmpStatus = $"Verifying KarlsonMP files ({done}/{total})");
        }

        bool DrawKarlsonMP()
        {
            if (kmpUpdate == null) return false;
            GUI.ModalWindow(7, new Rect((Screen.width - 360) / 2, (Screen.height - 110) / 2, 360, 110), _ =>
            {
                GUI.Label(new Rect(12, 28, 336, 34), kmpStatus);
                if (GUI.Button(new Rect(12, 68, 336, 28), "Cancel")) kmpCancellation.Cancel();
            }, "KarlsonMP");
            return true;
        }

        bool PollKarlsonMP()
        {
            if (kmpUpdate == null) return false;
            if (!kmpUpdate.IsCompleted) return true;
            var completed = kmpUpdate;
            kmpUpdate = null;
            bool cancelled = kmpCancellation.IsCancellationRequested;
            kmpCancellation.Dispose();
            try
            {
                var files = completed.GetAwaiter().GetResult();
                if (cancelled) return true;
                if (!has_kmp)
                {
                    has_kmp = true;
                    Ask("KarlsonMP installed and verified.", "Open KarlsonMP", "Back", open =>
                    {
                        if (open) OpenKarlsonMP(files);
                    });
                }
                else OpenKarlsonMP(files);
            }
            catch (Exception ex)
            {
                if (!cancelled)
                    Ask("KarlsonMP verification failed.\n" + ex.GetBaseException().Message, "Retry", "Back",
                        retry => { if (retry) BeginKarlsonMP(); });
            }
            return true;
        }

        void OpenKarlsonMP(Func<string, byte[]> files)
        {
            readKmp = files;
            AppDomain.CurrentDomain.AssemblyResolve += ResolveKarlsonMP;
            try
            {
                var bundle = files("karlsonmp.bundle");
                var client = Assembly.Load(files("KarlsonMP.dll"));
                var prepare = client.GetType("KarlsonMP.Loader", true).GetMethod("PrepareVerified", new[] { typeof(byte[]) });
                if (prepare == null) throw new MissingMethodException("Update KarlsonMP to a client with Loader.PrepareVerified(byte[]).");
                ForcedCultureInfo.Install();
                prepare.Invoke(null, new object[] { bundle });
                SceneManager.LoadScene(0);
            }
            catch (Exception ex)
            {
                AppDomain.CurrentDomain.AssemblyResolve -= ResolveKarlsonMP;
                readKmp = null;
                Ask("KarlsonMP could not start.\n" + ex.GetBaseException().Message, "Back", null, ok => { });
            }
        }

        static Assembly ResolveKarlsonMP(object sender, ResolveEventArgs args)
        {
            var bytes = readKmp(new AssemblyName(args.Name).Name + ".dll");
            return bytes == null ? null : Assembly.Load(bytes);
        }
    }
}
