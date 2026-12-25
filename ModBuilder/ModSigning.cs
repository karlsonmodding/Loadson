using LoadsonPackages;
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace ModBuilder
{
    internal static class ModSigning
    {
        static string AssemblyName(byte[] binary) => Assembly.ReflectionOnlyLoad(binary).GetName().Name;

        // Called by signing/review.sh. Only public data crosses the WSL/Windows boundary.
        internal static void PrepareReview(string[] args)
        {
            if (args.Length != 5)
                throw new ArgumentException("--prepare-review verified input.klm certificate.key staging-file");
            var certificate = File.ReadAllBytes(args[3]);
            var proof = File.ReadAllBytes(args[3] + ".sig");
            if (ModPackage.ReviewCertificate(certificate, proof, out _) != args[1])
                throw new InvalidDataException("Wrong certificate role.");

            using (var reader = new ModReader(args[2]))
            {
                string name = reader.ReadString(), author = reader.ReadString(), description = reader.ReadString();
                int format = reader.ReadInt32();
                long start = reader.BaseStream.Position + (format == ModPackage.Signed ? sizeof(int) : 0);
                var mod = ModPackage.ReadPayload(reader, format);
                long length = reader.BaseStream.Position - start;
                if (format == ModPackage.Signed)
                {
                    // Strip the entire previous chain, even if expired. No trust is inherited.
                    foreach (int limit in new[] { 2048, 384, 2048, 384, 1024 * 1024, 384 })
                        reader.ReadSection(limit);
                    Console.WriteLine("Replacing the previous signature without relying on its validity.");
                }
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new InvalidDataException("Trailing data in source mod.");
                var identity = Assembly.ReflectionOnlyLoad(mod.Binary).GetName();
                Console.WriteLine($"Reviewing {identity.Name} v{identity.Version} for {args[1]}");
                using (var output = new FileStream(args[4], FileMode.CreateNew, FileAccess.ReadWrite))
                using (var writer = new BinaryWriter(output))
                {
                    writer.Write(name);
                    writer.Write(author);
                    writer.Write(description);
                    writer.Write(ModPackage.Signed);
                    writer.Write(ModPackage.Marker);
                    reader.BaseStream.Position = start;
                    var buffer = new byte[65536];
                    while (length > 0)
                    {
                        int count = reader.BaseStream.Read(buffer, 0, (int)Math.Min(length, buffer.Length));
                        if (count == 0) throw new EndOfStreamException();
                        output.Write(buffer, 0, count);
                        length -= count;
                    }
                    var manifest = ModPackage.ReviewManifest(output, output.Position, certificate);
                    writer.Write(0);
                    writer.Write(0);
                    foreach (var section in new[] { certificate, proof, manifest })
                    {
                        writer.Write(section.Length);
                        writer.Write(section);
                    }
                    writer.Write(384); // review.sh appends the RSA-3072 signature and verifies the result
                    File.WriteAllBytes(args[4] + ".request", manifest);
                    File.WriteAllText(args[4] + ".version", identity.Version.ToString());
                }
            }
        }

        internal static void Run(string[] args)
        {
            bool signing = args.Length == 5 && args[0] == "--sign";
            if (!signing && !(args.Length == 2 && args[0] == "--verify"))
                throw new ArgumentException("Usage: --sign input.klm developer-N.key private.pem output.klm | --verify signed.klm");

            if (signing && (!args[4].EndsWith(".klm", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFullPath(args[1]), Path.GetFullPath(args[4]), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Choose a separate output .klm file.");

            using (var reader = new ModReader(args[1]))
            {
                string name = reader.ReadString();
                string author = reader.ReadString();
                string description = reader.ReadString();
                int format = reader.ReadInt32();
                if (format != (signing ? -1 : ModPackage.Signed))
                    throw new InvalidDataException(signing ? "Expected an unsigned -1 mod." : "Expected a signed -2 mod.");
                long payload = reader.BaseStream.Position;
                var mod = ModPackage.Read(reader, format, AssemblyName);
                if (signing)
                {
                    if (reader.BaseStream.Position != reader.BaseStream.Length)
                        throw new InvalidDataException("Trailing data in source mod.");
                    string caPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[2])), "mod-ca.key");
                    var ca = File.ReadAllBytes(caPath);
                    var caSignature = File.ReadAllBytes(caPath + ".sig");
                    var developer = File.ReadAllBytes(args[2]);
                    var certificateSignature = File.ReadAllBytes(args[2] + ".sig");
                    var manifest = mod.Manifest(developer);
                    if (manifest.Length > 1024 * 1024) throw new InvalidDataException("Mod manifest too large.");
                    var signature = Sign(manifest, args[3]);
                    Version version = null;
                    mod.Verify(ca, caSignature, developer, certificateSignature, manifest, signature, binary =>
                    {
                        var identity = Assembly.ReflectionOnlyLoad(binary).GetName();
                        version = identity.Version;
                        return identity.Name;
                    });

                    string temp = args[4] + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        using (var writer = new BinaryWriter(File.Open(temp, FileMode.CreateNew, FileAccess.Write)))
                        {
                            writer.Write(name);
                            writer.Write(author);
                            writer.Write(description);
                            writer.Write(ModPackage.Signed);
                            writer.Write(ModPackage.Marker);
                            reader.BaseStream.Position = payload;
                            reader.BaseStream.CopyTo(writer.BaseStream);
                            foreach (var section in new[] { ca, caSignature, developer, certificateSignature, manifest, signature })
                            {
                                writer.Write(section.Length);
                                writer.Write(section);
                            }
                        }
                        if (File.Exists(args[4])) File.Replace(temp, args[4], null);
                        else File.Move(temp, args[4]);
                        File.WriteAllText(args[4] + ".version", version.ToString());
                    }
                    finally { File.Delete(temp); }
                }
                Console.WriteLine($"Verified {mod.AssemblyId} signed by {mod.Signer}");
            }
        }

        static string FindOpenSsl()
        {
            foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                string directory = entry.Trim().Trim('"');
                if (!Path.IsPathRooted(directory)) continue;
                string executable = Path.Combine(directory, "openssl.exe");
                if (File.Exists(executable)) return executable;
            }

            string programFiles = Environment.GetEnvironmentVariable("ProgramW6432")
                ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string bundled = Path.Combine(programFiles, @"Git\usr\bin\openssl.exe");
            if (File.Exists(bundled)) return bundled;
            throw new FileNotFoundException("Cannot find openssl.exe. Run ModBuilder from Git Bash or add OpenSSL to PATH.");
        }

        static byte[] Sign(byte[] manifest, string privateKey)
        {
            if (privateKey == "--ci-key")
            {
                string secret = Environment.GetEnvironmentVariable("MOD_SIGNING_KEY");
                Environment.SetEnvironmentVariable("MOD_SIGNING_KEY", null);
                if (string.IsNullOrEmpty(secret)) throw new InvalidOperationException("Missing MOD_SIGNING_KEY.");
                byte[] der = Convert.FromBase64String(secret);
                try
                {
                    using (var key = CngKey.Import(der, CngKeyBlobFormat.Pkcs8PrivateBlob))
                    using (var rsa = new RSACng(key))
                        return rsa.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }
                finally { Array.Clear(der, 0, der.Length); }
            }

            if (!File.Exists(privateKey)) throw new FileNotFoundException("Private key not found: " + privateKey);
            string openssl = FindOpenSsl();
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, manifest);
                var info = new ProcessStartInfo(openssl, $"dgst -sha256 -sign \"{Path.GetFullPath(privateKey)}\" \"{path}\"")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true
                };
                using (var process = Process.Start(info))
                using (var output = new MemoryStream())
                {
                    process.StandardOutput.BaseStream.CopyTo(output);
                    process.WaitForExit();
                    if (process.ExitCode != 0) throw new InvalidDataException("OpenSSL signing failed.");
                    return output.ToArray();
                }
            }
            finally { File.Delete(path); }
        }
    }
}
