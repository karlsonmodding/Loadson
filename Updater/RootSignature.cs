using System;
using System.Security.Cryptography;

namespace Updater
{
    // The offline root authenticates authority documents. Ordinary releases use a delegated key.
    internal static class RootSignature
    {
        // SHA-256 of the DER SubjectPublicKeyInfo from root-public.pem:
        // bb974033d19e42c6f0f4de1f1fd728f2299d7401185a8bb13feac12ad533dff2
        private const string Modulus =
            "vSv5f4elNQUI4oAXXFaLieE6n0953G7LWSmzfplFd2kqQkJnZDWE0NpgpJsflNrO" +
            "80sEB86Sr79E+owvL2PmNFG34T0MuOLIinwDlmki6wW4BkWLBsEVXvTP6LlgeMPP" +
            "i9lfJIda+lEO1NLvN45tL4MkWP8WJVNqc7BJuaZtSKx39unYBHwWY+Napky7J/rK" +
            "daWFygHvD/PQm/rTOu2v4it1qFdUiu1pOHaX0zh55sRPfuhAY9Fv5YimQcEqapAb" +
            "BHb8Ri2nvzQ5o/THh98NvxsDurykp1qYS5HL8jT3elqI4AzgtBOji85QGxlz0rlh" +
            "RoBGa4vzveeW9jdZpT+0iU4b6lj7P1zGB+I1C2JdTMMvxGTrFt6T9l0iJCcYWkaq" +
            "J23OEJPijDQmghPjMoAeKci/boDXAg8TxX+XxGjyp0sbfjka26CYrgBebhYZLuZF" +
            "6jSRowUYxrD4pxVYA5y4uHlOkjeahm8QUeNcpbryDPp9jJFRMY8unXj63J5mBW7z";
        private const string Exponent = "AQAB";

        // Verify the exact bytes before decoding or parsing the signed document.
        internal static bool Verify(byte[] document, byte[] signature)
        {
            if (document == null || document.Length == 0 || signature == null || signature.Length != 384)
                return false;

            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(new RSAParameters
                {
                    Modulus = Convert.FromBase64String(Modulus),
                    Exponent = Convert.FromBase64String(Exponent)
                });
                return rsa.VerifyData(document, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
        }
    }
}
