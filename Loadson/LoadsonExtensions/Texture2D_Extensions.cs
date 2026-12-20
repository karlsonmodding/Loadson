using System.IO;
using System.Reflection;
using UnityEngine;

namespace LoadsonExtensions
{
    public static class Texture2D_Extensions
    {
        /// <summary>
        /// Load an image from Embedded Resources into this texture.
        /// </summary>
        /// <param name="texture2D">Texture (syntactic sugar)</param>
        /// <param name="resource">Resource name (best way to find it is with dnSpy)</param>
        public static void LoadFromResources(this Texture2D texture2D, string resource)
        {
#if !LoadsonAPI
            using (var stream = Assembly.GetCallingAssembly().GetManifestResourceStream(resource))
            using (var ms = new MemoryStream())
            {
                stream.CopyTo(ms); // some clanker sayed CopyTo is better than Read.
                texture2D.LoadImage(ms.ToArray());
            }
#endif
        }
    }
}
