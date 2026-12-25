#if !LoadsonAPI
using System;
using System.Collections.Generic;

namespace LoadsonPackages
{
    internal static class SpeedrunApprovals
    {
        // SHA-256 of each complete, distributed .klm. This is an independent trust decision.
        // Add one quoted digest per line with a trailing comma and a mod/version comment.
        private static readonly HashSet<string> Hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "181691152af1e7f01b6dcb139e9ddc64d50a02a1ce0abf3d91890943f02d6c14", // EnemyCounter
            "acbc17ac2a072c27137730bd4eb15cb3809a6f9cc531801de44c18f3fa783f02", // BoomerMod
        };

        internal static bool Contains(string hash) => Hashes.Contains(hash);
    }
}
#endif
