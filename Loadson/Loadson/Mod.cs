#if !LoadsonAPI
using LoadsonInternal;
using System.Collections.Generic;

#endif
using System.IO;
using System.Reflection;

namespace Loadson
{
    public abstract class Mod
    {
#if !LoadsonAPI
        public ModEntry entry;
#endif
        // Loader activity
        public virtual void OnEnable() { }
        public virtual void OnDisable() { }

        // MonoBehaviour
        public virtual void OnGUI() { }
        public virtual void Update(float deltaTime) { }
        public virtual void FixedUpdate(float fixedDeltaTime) { }

        // Mod-specific API
        /// <summary>
        /// Load an asset by its name from your asset bundle. The same as <see cref="UnityEngine.AssetBundle.LoadAsset{T}(string)"/>
        /// </summary>
        /// <typeparam name="T">Asset type</typeparam>
        /// <param name="name">Asset name</param>
        /// <returns>The loaded asset</returns>
        protected T LoadAsset<T>(string name) where T : UnityEngine.Object
        {
#if !LoadsonAPI
            if (entry.enabled)
            {
                LoadsonInternal.Console.Log("<color=red>[" + entry.ModGUID + "] Tried loading asset outside of OnEnable</color>");
                LoadsonInternal.Console.OpenConsole();
                return default;
            }
            return entry.AssetBundle.LoadAsset<T>(name);
#else
            return default;
#endif
        }

        /// <summary>
        /// Get User Files directory where you can store any files.
        /// </summary>
        /// <returns>The directory. Please don't escape with '/..'</returns>
        protected string GetUserFilesFolder()
        {
#if !LoadsonAPI
            if (!Directory.Exists(Path.Combine(Loader.LOADSON_ROOT, "UserFiles")))
                Directory.CreateDirectory(Path.Combine(Loader.LOADSON_ROOT, "UserFiles"));
            string dir = Path.Combine(Loader.LOADSON_ROOT, "UserFiles", entry.ModGUID);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            return dir;
#else
            return "";
#endif
        }

        protected Dictionary<string, string> GetPreferences()
        {
#if !LoadsonAPI
            return Preferences._get(entry.ModGUID);
#else
            return null;
#endif
        }
    }
}
