using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Updater
{
    // Each attempt owns its results. Abandoned Mono requests can finish after a retry.
    internal sealed class UpdateOperation
    {
        readonly string root, kernel;
        readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        readonly Stopwatch elapsed = Stopwatch.StartNew();
        readonly Func<string, int, CancellationToken, byte[]> fetch;
        const int Running = 0, Cancelled = 1, Committing = 2;
        int state;

        internal readonly bool Installing;
        internal readonly Task Worker;
        internal SignedRelease Release { get; private set; }
        internal string[] Changes { get; private set; }
        internal volatile int Progress;
        internal volatile bool CanLaunch;
        internal volatile string Warning;
        internal bool CanCancel => Volatile.Read(ref state) == Running;
        internal bool TimedOut => elapsed.Elapsed.TotalSeconds >= (Installing ? 180 : 60);
        string StatePath => Path.Combine(root, "Internal", "release.state");
        string CachePath => Path.Combine(root, "Internal", "installed.manifest");

        internal UpdateOperation(string root, string kernel, Func<string, int, CancellationToken, byte[]> fetch,
            UpdateOperation offer = null)
        {
            this.root = root;
            this.kernel = kernel;
            this.fetch = fetch;
            Installing = offer != null;
            if (Installing)
            {
                Release = offer.Release;
                Changes = offer.Changes;
                Warning = offer.Warning;
                CanLaunch = offer.CanLaunch;
            }
            Worker = Task.Run(() =>
            {
                if (Installing) Install();
                else Check();
            });
        }

        string Destination(string file) => file == SignedRelease.Kernel
            ? kernel : Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar));

        string[] Differences(SignedRelease release) =>
            SignedRelease.Targets.Where(file => !release.Matches(file, Destination(file))).ToArray();

        void Check()
        {
            Directory.CreateDirectory(Path.Combine(root, "Internal", "Loadson deps"));
            Directory.CreateDirectory(Path.Combine(root, "Internal", "Common deps"));
            Directory.CreateDirectory(Path.Combine(root, "Mods", "Disabled"));
            bool installed = SignedRelease.Targets.All(file => file == SignedRelease.Kernel || File.Exists(Destination(file)));
            if (File.Exists(CachePath))
            {
                try
                {
                    var changed = Differences(SignedRelease.ReadInstalled(CachePath));
                    if (changed.Length > 0)
                        Warning = "Files differ from the last verified installation:\n" + string.Join("\n", changed);
                }
                catch (Exception ex) { Warning = "Cannot verify the cached installation: " + ex.Message; }
            }
            else if (installed) Warning = "No saved manifest yet. The installed version could not be checked offline.";
            CanLaunch = installed;
            if (kernel == null)
                throw new InvalidDataException("Doorstop target must be an existing _Loadson.dll.");

            var token = cancellation.Token;
            Release = new SignedRelease(fetch("/release.key", 2048, token), fetch("/release.key.sig", 384, token),
                fetch("/manifest", 4096, token), fetch("/manifest.sig", 384, token));
            Changes = Differences(Release);
            BeginCommit();
            Release.Remember(StatePath);
            if (Changes.Length == 0) CacheInstalled();
        }

        void Install()
        {
            Release.Install(Changes, Destination, file =>
            {
                var bytes = fetch("/files/" + file.Replace(" ", "%20"), 64 * 1024 * 1024, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                ++Progress;
                return bytes;
            }, () =>
            {
                BeginCommit();
                CanLaunch = false;
                Release.Remember(StatePath);
            });
            if (Differences(Release).Length != 0)
                throw new InvalidDataException("Installed files do not match the signed release.");
            CacheInstalled();
        }

        void CacheInstalled()
        {
            Warning = null;
            try { Release.SaveInstalled(CachePath); }
            catch (Exception ex) { Warning = "Could not save the installed manifest: " + ex.Message; }
        }

        // Once replacement starts, let the transaction finish or roll back as a unit.
        void BeginCommit()
        {
            if (TimedOut) throw new TimeoutException("Loadson update timed out.");
            if (Interlocked.CompareExchange(ref state, Committing, Running) != Running)
                throw new OperationCanceledException();
        }

        internal bool Cancel()
        {
            if (Interlocked.CompareExchange(ref state, Cancelled, Running) != Running) return false;
            // Mono's request.Abort callback can block. Never run it on the Unity thread.
            Task.Run(() => cancellation.Cancel()).ContinueWith(task =>
            {
                if (task.IsFaulted) task.Exception.Handle(_ => true);
                ObserveCompletion();
            });
            return true;
        }

        internal void Abandon()
        {
            if (!Cancel()) ObserveCompletion();
        }

        void ObserveCompletion()
        {
            Worker.ContinueWith(task =>
            {
                if (task.IsFaulted) task.Exception.Handle(_ => true);
                cancellation.Dispose();
            });
        }

        internal void Complete()
        {
            try { Worker.GetAwaiter().GetResult(); }
            finally { cancellation.Dispose(); }
        }
    }
}
