using System;
using System.IO;
using System.Linq;

namespace Updater
{
    /// <summary>Verifies KarlsonMP releases against the root embedded in the running kernel.</summary>
    public sealed class KarlsonMPRelease
    {
        private static readonly string[] Files =
        {
            "Preloader.dll", "KarlsonMP.dll", "Google.Protobuf.dll", "KarlsonMapEditor.LevelLoader.dll",
            "RiptideNetworking.dll", "System.Memory.dll", "System.Runtime.CompilerServices.Unsafe.dll",
            "karlsonmp.bundle"
        };

        private readonly SignedRelease release;
        private readonly string directory;

        private KarlsonMPRelease(Func<string, int, byte[]> download)
        {
            directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Loadson", "KarlsonMP");
            release = new SignedRelease(Download(download, "kmp.key", 2048), Download(download, "kmp.key.sig", 384),
                Download(download, "manifest", 4096), Download(download, "manifest.sig", 384), "karlsonmp", Files);
        }

        private static byte[] Download(Func<string, int, byte[]> fetch, string path, int limit)
        {
            byte[] data = fetch(path, limit);
            if (data == null || data.Length > limit) throw new InvalidDataException("Invalid download: " + path);
            return data;
        }

        /// <summary>Run on a worker thread. Supply a downloader taking a relative path and byte limit.
        /// Returns a reader for files authenticated by this exact release.</summary>
        public static Func<string, byte[]> Install(Func<string, int, byte[]> download, Action<int, int> progress)
        {
            var package = new KarlsonMPRelease(download);
            Directory.CreateDirectory(package.directory);
            using (File.Open(package.PathFor("update.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                package.release.Remember(package.PathFor("release.state"));
                var changes = Files.Where(file => !package.release.Matches(file, package.PathFor(file))).ToArray();
                int completed = 0;
                progress?.Invoke(0, changes.Length);
                package.release.Install(changes, package.PathFor, file =>
                {
                    var bytes = Download(download, "files/" + file, 64 * 1024 * 1024);
                    progress?.Invoke(++completed, changes.Length);
                    return bytes;
                });
                foreach (string file in Files)
                    package.ReadVerified(file);
            }
            return package.ReadVerified;
        }

        private string PathFor(string file) => Path.Combine(directory, file);

        // Only the fixed list above can select a local file, even for assembly resolution.
        private byte[] ReadVerified(string file)
        {
            if (!Files.Contains(file)) return null;
            return release.VerifyFile(file, File.ReadAllBytes(PathFor(file)));
        }
    }
}
