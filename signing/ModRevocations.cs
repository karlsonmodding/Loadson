#if !LoadsonAPI
using System.Collections.Generic;
using System.IO;

namespace LoadsonPackages
{
    // Distributed inside the signed Launcher and Loadson DLLs and compiled into ModBuilder.
    internal static class ModRevocations
    {
        private static readonly HashSet<(string Role, long Serial)> Reviews = new HashSet<(string, long)>
        {
            // ("verified", 1), one per line.
        };

        internal static void CheckReview(string role, long serial)
        {
            if (Reviews.Contains((role, serial)))
                throw new InvalidDataException($"Revoked {role} certificate {serial}.");
        }

        private static readonly HashSet<long> Issuers = new HashSet<long>
        {
            // One revoked CA serial per line.
        };

        private static readonly HashSet<(long Issuer, long Serial)> Developers = new HashSet<(long, long)>
        {
            // One (CA serial, developer certificate serial) per line.
        };

        internal static void CheckIssuer(long issuer)
        {
            if (Issuers.Contains(issuer))
                throw new InvalidDataException($"Revoked mod CA {issuer}.");
        }

        internal static void CheckDeveloper(long issuer, long serial)
        {
            if (Developers.Contains((issuer, serial)))
                throw new InvalidDataException($"Revoked developer certificate {serial} from mod CA {issuer}.");
        }
    }
}
#endif
