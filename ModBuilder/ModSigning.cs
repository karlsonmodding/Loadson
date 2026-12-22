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

            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, manifest);
                var info = new ProcessStartInfo("openssl", $"dgst -sha256 -sign \"{Path.GetFullPath(privateKey)}\" \"{path}\"")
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
