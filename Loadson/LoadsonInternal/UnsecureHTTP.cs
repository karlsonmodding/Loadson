#if !LoadsonAPI
using HarmonyLib;
using System;
using System.Linq;
using System.Net;
using System.Reflection;
using UnityEngine.Networking;

namespace LoadsonInternal
{
    internal static class UnsecureHTTP
    {
        public static void RunPatches(Harmony harmony)
        {
            // WebClient and WebRequest also support file:// and FTP.
            Patch(harmony, typeof(WebClient), nameof(CheckAddress), "GetWebRequest");
            Patch(harmony, typeof(WebRequest), nameof(CheckAddress), "Create", "CreateDefault", "CreateHttp");

            // Cover requests created before startup and uploads that send headers before
            // GetResponse. Some runtimes inherit the Task methods from WebRequest.
            Patch(harmony, typeof(HttpWebRequest), nameof(CheckRequest),
                "GetResponse", "BeginGetResponse", "GetResponseAsync",
                "GetRequestStream", "BeginGetRequestStream", "GetRequestStreamAsync");

            // Unity's legacy WWW and Send() both call this managed wrapper.
            Patch(harmony, typeof(UnityWebRequest), nameof(CheckUnityRequest), "SendWebRequest");
            Patch(harmony, typeof(System.Net.Http.HttpClient), nameof(Block), "SendAsync");
        }

        private static void Patch(Harmony harmony, Type type, string prefix, params string[] names)
        {
            var guard = new HarmonyMethod(typeof(UnsecureHTTP), prefix);
            var flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
            if (type == typeof(WebClient)) flags |= BindingFlags.NonPublic;

            foreach (var method in type.GetMethods(flags).Where(m => names.Contains(m.Name)))
            {
                try
                {
                    if (method.GetMethodBody() == null) continue;
                    harmony.Patch(AccessTools.GetDeclaredMember(method), prefix: guard);
                }
                catch (Exception ex)
                {
                    // A runtime-specific overload must not prevent the remaining patches.
                    Console.Log($"[Loadson] Failed to guard {type.FullName}.{method}: {ex}");
                    Console.OpenConsole();
                }
            }
        }

        private static void CheckAddress(object __0, MethodBase __originalMethod)
        {
            Uri uri = __0 as Uri;
            if (uri == null && __0 is string url)
                Uri.TryCreate(url, UriKind.Absolute, out uri);
            if (uri != null && uri.IsAbsoluteUri &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                Block(__originalMethod);
        }

        private static void CheckRequest(WebRequest __instance, MethodBase __originalMethod)
        {
            if (__instance is HttpWebRequest) Block(__originalMethod);
        }

        private static void CheckUnityRequest(UnityWebRequest __instance, MethodBase __originalMethod)
        {
            CheckAddress(__instance.url, __originalMethod);
        }

        private static void Block(MethodBase __originalMethod)
        {
            throw new NotSupportedException(
                $"[Loadson] {__originalMethod.DeclaringType.FullName}.{__originalMethod.Name} is disabled for HTTP(S). " +
                "Use LoadsonAPI.HttpClient from Loadson.Net instead.");
        }
    }
}
#endif
