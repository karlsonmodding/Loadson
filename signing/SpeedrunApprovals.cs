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
            "9f817bf0401f91f2e8c60e13cd2a16eb3e94a4c5c70b039696dcd12a3172120f", // EnemyCounter
            "5f4888d6d59396fadf48e2763ee78d74f7f54f153608a812ec593b3a8b02a4c8", // BoomerMod
        };

        internal static bool Contains(string hash) => Hashes.Contains(hash);
    }
}
#endif
