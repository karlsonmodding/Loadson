using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Updater
{
    public class DiscordAPI
    {
        public static volatile bool needToDownload = false;
        public static volatile bool downloading = false;
        public static bool hasDiscord = false;
        // Optional SDK downloads are outside the release package. Pin the deploy
        // artifacts from 64285123db125b07eea163a145e38ab90253dd79.
        static string install_path, download_path, digest;
        public static void Check()
        {
            // determine install path
            var managed_path = Application.dataPath;
            if (managed_path.EndsWith("Karlson_Data"))
            {
                if (Environment.Is64BitProcess)
                {
                    install_path = Path.Combine(managed_path, "Plugins", "x86_64", "discord_game_sdk.dll");
                    download_path = "/discordsdk/x86_64/discord_game_sdk.dll";
                    digest = "a6b6d7df00a58dc50248d91048578d0fe52182286b487ef89a961fd10467dbd1";
                }
                else
                {
                    install_path = Path.Combine(managed_path, "Plugins", "x86", "discord_game_sdk.dll");
                    download_path = "/discordsdk/x86/discord_game_sdk.dll";
                    digest = "e49ca81252852250a254f8c3f169859696542af2d0a81348f5984f0af880f43b";
                }
            }
            else if (managed_path.EndsWith("Karlson_linux_Data"))
            {
                install_path = Path.Combine(managed_path, "Plugins", "x86_64", "discord_game_sdk.so");
                download_path = "/discordsdk/x86_64/discord_game_sdk.so";
                digest = "ed22f6755eff063893f3a0fe3fad02b1ddf260fba1c3064d3fe3046b350c75d8";
            }
            // TODO: error for unknown platform
            // TODO: check what to do on macos
            if (install_path == null)
                return;
            if (!File.Exists(install_path))
                needToDownload = true;
            else
                hasDiscord = true;
        }

        static Task<byte[]> pending;
        static CancellationTokenSource cancellation;
        static float deadline;
        internal static bool Failed { get; private set; }

        public static void Download()
        {
            if (install_path == null || downloading) return;
            Failed = false;
            downloading = true;
            deadline = Time.realtimeSinceStartup + 60;
            cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            pending = Task.Run(() =>
            {
                var data = UpdaterBehaviour.Download(download_path, 16 * 1024 * 1024, token);
                if (SignedRelease.Hash(data) != digest)
                    throw new InvalidDataException("Discord SDK verification failed.");
                return data;
            });
        }

        // Only the active attempt can install files, even if a timed-out request finishes later.
        internal static void Skip()
        {
            if (pending != null)
            {
                var source = cancellation;
                var download = pending;
                // Abort may block on Mono. Keep the Unity thread free to continue startup.
                Task.Run(() =>
                {
                    source.Cancel();
                    download.ContinueWith(task =>
                    {
                        if (task.IsFaulted) task.Exception.Handle(error => true);
                        source.Dispose();
                    });
                });
            }
            cancellation = null;
            pending = null;
            downloading = false;
            needToDownload = false;
        }

        internal static void Poll(string root)
        {
            if (pending == null) return;
            try
            {
                if (!pending.IsCompleted)
                {
                    if (Time.realtimeSinceStartup < deadline) return;
                    Skip();
                    throw new TimeoutException("Discord SDK download exceeded 60 seconds.");
                }
                var bytes = pending.GetAwaiter().GetResult();
                Directory.CreateDirectory(Path.GetDirectoryName(install_path));
                string temp = install_path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllBytes(temp, bytes);
                    File.Move(temp, install_path);
                }
                finally { File.Delete(temp); }
                hasDiscord = true;
                needToDownload = false;
            }
            catch (Exception ex)
            {
                Failed = true;
                needToDownload = true;
                Debug.Log(ex.ToString());
                try { File.AppendAllText(Path.Combine(root, "log"), "Discord SDK: " + ex + Environment.NewLine); }
                catch (Exception logError) { Debug.Log(logError.ToString()); }
            }
            cancellation?.Dispose();
            cancellation = null;
            pending = null;
            downloading = false;
        }
    }
}
