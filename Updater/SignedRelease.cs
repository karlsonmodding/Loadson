using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Updater
{
    internal sealed class SignedRelease
    {
        // Loadson itself always requires this exact list in this order.
        internal const string Kernel = "_Loadson.dll";
        internal static readonly string[] Targets =
        {
            "Internal/Launcher.dll",
            "Internal/Loadson.dll",
            "Internal/Loadson deps/0Harmony.dll",
            Kernel
        };

        private readonly Dictionary<string, string> hashes = new Dictionary<string, string>();
        internal IEnumerable<string> Files => hashes.Keys;
        private readonly long serial, revision, expires;
        private readonly string manifestHash;
        private readonly byte[][] proof;

        internal SignedRelease(byte[] key, byte[] keySignature, byte[] manifest, byte[] signature)
            : this(key, keySignature, manifest, signature, "loadson", files =>
            {
                if (!System.Linq.Enumerable.SequenceEqual(files, Targets))
                    throw new InvalidDataException("Unexpected Loadson release files.");
            })
        {
            proof = new[] { key, keySignature, manifest, signature };
        }

        // The installed release can differ from the newest offer recorded in release.state.
        internal void SaveInstalled(string path)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                using (var writer = new BinaryWriter(File.Create(temp)))
                    foreach (var part in proof)
                    {
                        writer.Write(part.Length);
                        writer.Write(part);
                    }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { File.Delete(temp); }
        }

        internal static SignedRelease ReadInstalled(string path)
        {
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                byte[] ReadPart(int max)
                {
                    int size = reader.ReadInt32();
                    if (size <= 0 || size > max) throw new InvalidDataException("Invalid cached release length.");
                    var data = reader.ReadBytes(size);
                    if (data.Length != size) throw new EndOfStreamException();
                    return data;
                }
                var release = new SignedRelease(ReadPart(2048), ReadPart(384), ReadPart(4096), ReadPart(384));
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new InvalidDataException("Unexpected cached release data.");
                return release;
            }
        }

        internal SignedRelease(byte[] key, byte[] keySignature, byte[] manifest, byte[] signature,
            string product, Action<string[]> validateFiles)
        {
            if (!RootSignature.Verify(key, keySignature))
                throw new InvalidDataException("Invalid release authorization signature.");

            string[] auth = Lines(key, product + "-release-v1", 5);
            serial = Number(auth[1]);
            expires = Number(auth[3]);
            if (Number(auth[2]) > DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                throw new InvalidDataException("Release authorization is not yet valid.");
            CheckExpiry();

            byte[] modulus = Convert.FromBase64String(auth[4]);
            if (modulus.Length != 384 || modulus[0] < 128 || signature.Length != 384)
                throw new InvalidDataException("Expected RSA-3072.");
            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = new byte[] { 1, 0, 1 } });
                if (!rsa.VerifyData(manifest, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new InvalidDataException("Invalid release signature.");
            }

            string[] lines = Lines(manifest, product + "-manifest-v1");
            if (lines.Length < 5 || lines.Length > 68)
                throw new InvalidDataException("Expected 1 to 64 release files.");
            if (Number(lines[1]) != serial)
                throw new InvalidDataException("Release key serial mismatch.");
            revision = Number(lines[2]);
            manifestHash = Hash(manifest);
            var files = new string[lines.Length - 4];
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; ++i)
            {
                string line = lines[i + 3];
                if (line.Length <= 66 || line[64] != ' ' || line[65] != ' ')
                    throw new InvalidDataException("Unexpected release file.");
                string file = files[i] = line.Substring(66);
                if (!names.Add(file)) throw new InvalidDataException("Duplicate release file.");
                string digest = line.Substring(0, 64);
                foreach (char c in digest)
                    if (!Uri.IsHexDigit(c)) throw new InvalidDataException("Invalid SHA-256 digest.");
                hashes.Add(file, digest);
            }
            validateFiles(files);
        }

        private static string[] Lines(byte[] bytes, string header, int? count = null)
        {
            var lines = Encoding.ASCII.GetString(bytes).Split('\n');
            if ((count.HasValue && lines.Length != count.Value + 1) || lines[lines.Length - 1] != "" || lines[0] != header)
                throw new InvalidDataException("Invalid " + header + " document.");
            return lines;
        }

        private static long Number(string value)
        {
            if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long n) || n <= 0)
                throw new InvalidDataException("Invalid release number or timestamp.");
            return n;
        }

        private void CheckExpiry()
        {
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= expires)
                throw new InvalidDataException("Release authorization expired.");
        }

        // Remember the newest authenticated offer, including declined updates. A new
        // root-authorized serial can recover from a compromised key's high revision.
        internal void Remember(string path)
        {
            CheckExpiry();
            if (File.Exists(path))
            {
                var old = File.ReadAllLines(path);
                if (old.Length != 3) throw new InvalidDataException("Invalid local release state.");
                long previousSerial = Number(old[0]);
                long previousRevision = Number(old[1]);
                if (serial < previousSerial || (serial == previousSerial && revision < previousRevision))
                    throw new InvalidDataException("Older release rejected.");
                if (serial == previousSerial && revision == previousRevision)
                {
                    if (old[2] != manifestHash) throw new InvalidDataException("Conflicting release rejected.");
                    return;
                }
            }

            string temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllLines(temp, new[] { serial.ToString(CultureInfo.InvariantCulture),
                    revision.ToString(CultureInfo.InvariantCulture), manifestHash });
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { File.Delete(temp); }
        }

        internal static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal byte[] VerifyFile(string target, byte[] bytes)
        {
            if (!hashes.TryGetValue(target, out string expected) || Hash(bytes) != expected)
                throw new InvalidDataException("SHA-256 mismatch for " + target);
            return bytes;
        }

        internal bool Matches(string target, string path) =>
            File.Exists(path) && Hash(File.ReadAllBytes(path)) == hashes[target];

        // Verify every download before replacing anything. Keep backups on the same
        // volume as each destination so a failed replacement can be rolled back.
        internal void Install(IEnumerable<string> changes, Func<string, string> destination,
            Func<string, byte[]> download, Action beforeCommit = null)
        {
            var staged = new List<string>();
            var committed = new Stack<string>();
            string suffix = "." + Guid.NewGuid().ToString("N");
            try
            {
                foreach (string target in changes)
                {
                    string path = destination(target);
                    byte[] bytes = VerifyFile(target, download(target));
                    staged.Add(path);
                    File.WriteAllBytes(path + suffix, bytes);
                }
                CheckExpiry();
                beforeCommit?.Invoke();
                foreach (string path in staged)
                {
                    if (File.Exists(path)) File.Replace(path + suffix, path, path + suffix + ".bak");
                    else File.Move(path + suffix, path);
                    committed.Push(path);
                }
            }
            catch
            {
                foreach (string path in committed)
                {
                    string backup = path + suffix + ".bak";
                    if (File.Exists(backup)) File.Replace(backup, path, null);
                    else File.Delete(path);
                }
                throw;
            }
            finally
            {
                foreach (string path in staged) File.Delete(path + suffix);
            }
            foreach (string path in committed) File.Delete(path + suffix + ".bak");
        }
    }
}
