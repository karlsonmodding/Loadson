#if !LoadsonAPI
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LoadsonPackages
{
    internal sealed class ModPackage
    {
        internal const int Signed = -2;
        internal readonly List<(string Name, System.Version Version, byte[] Data)> Dependencies =
            new List<(string, System.Version, byte[])>();
        internal byte[] Binary, Icon, Bundle;
        internal string Signer;
        internal string AssemblyId;

        // The negative marker also prevents a changed format byte from looking like a -1 count.
        internal const int Marker = unchecked((int)0xB24D4C4B); // KLM + high-bit version marker

        internal static ModPackage Read(ModReader reader, int format, Func<byte[], string> assemblyName)
        {
            if (format != -1 && format != Signed) throw new InvalidDataException("Unknown mod format.");
            if (format == Signed && reader.ReadInt32() != Marker) throw new InvalidDataException("Invalid signed mod header.");
            var package = new ModPackage();
            int count = reader.ReadSize();
            for (int i = 0; i < count; i++)
            {
                string name = reader.ReadString();
                string versionText = reader.ReadString();
                var version = System.Version.Parse(versionText);
                if (format == Signed && version.ToString() != versionText)
                    throw new InvalidDataException("Non-canonical signed dependency version.");
                package.Dependencies.Add((name, version, reader.ReadSection()));
            }
            package.Binary = reader.ReadSection();
            package.Icon = reader.ReadSection();
            package.Bundle = reader.ReadSection();
            if (format == Signed)
            {
                var ca = reader.ReadSection(2048);
                var caSignature = reader.ReadSection(384);
                var developer = reader.ReadSection(2048);
                var certificateSignature = reader.ReadSection(384);
                var manifest = reader.ReadSection(1024 * 1024);
                var signature = reader.ReadSection(384);
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new InvalidDataException("Trailing data in signed mod.");
                package.Verify(ca, caSignature, developer, certificateSignature, manifest, signature, assemblyName);
            }
            return package;
        }

        // BinaryWriter uses little-endian Int32 counts and length-prefixed UTF-8 strings.
        internal byte[] Manifest(byte[] developer)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            using (var sha = SHA256.Create())
            {
                writer.Write("loadson-mod-v1");
                writer.Write(sha.ComputeHash(developer));
                writer.Write(sha.ComputeHash(Binary));
                writer.Write(Dependencies.Count);
                foreach (var dep in Dependencies)
                {
                    writer.Write(dep.Name);
                    writer.Write(dep.Version.ToString());
                    writer.Write(sha.ComputeHash(dep.Data));
                }
                writer.Write(sha.ComputeHash(Bundle));
                return stream.ToArray();
            }
        }

        internal void Verify(byte[] ca, byte[] caSignature, byte[] developer, byte[] certificateSignature,
            byte[] manifest, byte[] signature, Func<byte[], string> assemblyName)
        {
            if (!Updater.RootSignature.Verify(ca, caSignature))
                throw new InvalidDataException("Untrusted mod CA.");
            var issuer = Certificate(ca, "loadson-mod-ca-v1", 5);
            ModRevocations.CheckIssuer(Number(issuer[1]));
            VerifySignature(issuer[4], developer, certificateSignature);
            var cert = Certificate(developer, "loadson-developer-v1", 8);
            if (cert[5] != issuer[1] || Number(cert[2]) < Number(issuer[2]) || Number(cert[3]) > Number(issuer[3]) ||
                !Regex.IsMatch(cert[6], @"\A[a-z0-9][a-z0-9_-]{0,63}\z") ||
                !Regex.IsMatch(cert[7], @"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,127}\z"))
                throw new InvalidDataException("Invalid developer certificate scope.");
            ModRevocations.CheckDeveloper(Number(issuer[1]), Number(cert[1]));
            VerifySignature(cert[4], manifest, signature);
            if (!Manifest(developer).SequenceEqual(manifest))
                throw new InvalidDataException("Signed mod contents differ from the manifest.");
            if (assemblyName(Binary) != cert[7])
                throw new InvalidDataException("Developer certificate is for a different mod.");
            AssemblyId = cert[7];
            Signer = cert[6];
        }

        static long Number(string text) => long.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);

        static string[] Certificate(byte[] bytes, string role, int count)
        {
            var fields = Encoding.ASCII.GetString(bytes).Split('\n');
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (fields.Length != count + 1 || fields[count] != "" || fields[0] != role ||
                Number(fields[1]) <= 0 || Number(fields[2]) > now || Number(fields[3]) <= now)
                throw new InvalidDataException("Invalid or expired " + role + " certificate.");
            return fields;
        }

        static void VerifySignature(string publicKey, byte[] document, byte[] signature)
        {
            byte[] modulus = Convert.FromBase64String(publicKey);
            if (modulus.Length != 384 || modulus[0] < 128 || signature.Length != 384)
                throw new InvalidDataException("Expected RSA-3072 mod signature.");
            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = new byte[] { 1, 0, 1 } });
                if (!rsa.VerifyData(document, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new InvalidDataException("Invalid mod or developer signature.");
            }
        }
    }
}
#endif
