#if !LoadsonAPI
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using UnityEngine;

namespace LoadsonPackages
{
    // Read metadata without resolving or executing the mod.
    internal sealed class ModDetails
    {
        internal readonly string Id;
        internal readonly System.Version Version;
        internal readonly string UpdateUrl;
        readonly string references, calls, native;
        Vector2 scroll;

        internal ModDetails(byte[] binary)
        {
            using (var stream = new MemoryStream(binary))
            using (var assembly = AssemblyDefinition.ReadAssembly(stream))
            {
                var module = assembly.MainModule;
                Id = assembly.Name.Name;
                Version = assembly.Name.Version;
                foreach (var attribute in assembly.CustomAttributes)
                {
                    if (attribute.AttributeType.FullName != "System.Reflection.AssemblyMetadataAttribute" ||
                        attribute.ConstructorArguments.Count != 2 ||
                        attribute.ConstructorArguments[0].Value as string != "Loadson.UpdateUrl") continue;
                    string value = attribute.ConstructorArguments[1].Value as string;
                    if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
                        uri.UserInfo == "" && uri.Fragment == "" && uri.Query == "")
                        UpdateUrl = uri.AbsoluteUri;
                }
                references = string.Join(", ", module.AssemblyReferences.Select(r => r.Name).OrderBy(n => n));
                var access = new SortedSet<string>();
                foreach (var reference in module.GetMemberReferences())
                {
                    string type = reference.DeclaringType?.FullName ?? "";
                    if (type.StartsWith("System.IO.")) access.Add("File or stream I/O");
                    if (type.StartsWith("System.Net.") ||
                        type.StartsWith("UnityEngine.Networking.")) access.Add("Networking");
                    if (type == "System.Diagnostics.Process") access.Add("Process management");
                    if (type.StartsWith("HarmonyLib.")) access.Add("Harmony patching");
                    if (type.StartsWith("System.Reflection.")) access.Add("Reflection");
                }
                calls = access.Count == 0 ? "None detected" : string.Join(", ", access);
                native = string.Join(", ", module.ModuleReferences.Select(r => r.Name));
            }
        }

        internal void Reset() => scroll = Vector2.zero;

        internal static Texture2D LoadIcon(byte[] data)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.LoadImage(data);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        internal void Draw(int id, string file, string signer, string name, string author,
            string description, string[] dependencies, Texture2D icon, bool legacy, bool bundle, Action onClose,
            string trust = null, bool speedrunApproved = false)
        {
            float width = Mathf.Min(620, Screen.width - 12);
            float height = Mathf.Min(570, Screen.height - 12);
            GUI.ModalWindow(id, new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height), _ =>
            {
                if (GUI.Button(new Rect(width - 110, height - 38, 100, 28), "Close"))
                {
                    onClose();
                    return;
                }
                var style = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                float textWidth = width - 52;
                string text = $"{Id}   v{Version}\n" +
                    (speedrunApproved ? "Speedrun approved by SHA-256\n" : $"Signer: {signer ?? "Unsigned"}\n") +
                    $"File: {Path.GetFileName(file)}\n" +
                    (trust == null || speedrunApproved ? "" : $"Status: {trust}\n") +
                    $"Format: {(legacy ? "Legacy" : speedrunApproved ? "KLM" : signer == null ? "Unsigned KLM" : "Signed KLM")}\n" +
                    $"Asset bundle: {(bundle ? "Included" : "None")}\n" +
                    $"Dependencies: {(dependencies.Length == 0 ? "None" : string.Join(", ", dependencies))}\n" +
                    ((speedrunApproved || signer != null) && UpdateUrl != null ? $"Update source: {UpdateUrl}\n" : "") +
                    $"\nStatic analysis of the main DLL\nAPI references: {calls}\nNative libraries: {(native == "" ? "None detected" : native)}\n" +
                    $"Assembly references: {references}\n\nDisplay name: {name}\nAuthor: {author}\n\n{description}";
                var content = new GUIContent(text);
                float body = style.CalcHeight(content, textWidth);
                float size = Mathf.Min(100, Mathf.Max(icon.width, icon.height));
                scroll = GUI.BeginScrollView(new Rect(10, 26, width - 20, height - 70), scroll,
                    new Rect(0, 0, textWidth + 4, body + size + 14));
                GUI.DrawTexture(new Rect(2, 2, size, size), icon, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(2, size + 8, textWidth, body + 4), content, style);
                GUI.EndScrollView();
            }, "Mod details");
        }
    }
}
#endif
