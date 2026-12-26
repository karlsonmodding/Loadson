#if !LoadsonAPI
using LoadsonAPI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LoadsonInternal
{
    // ngl clanker wrote this one
    static class RichTextParser
    {
        struct OpenTag
        {
            public string Name;
            public string Full;
        }

        public static string WrapTagsPerLine(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('\n') < 0)
                return text;

            var result = new StringBuilder(text.Length + 64);
            var stack = new List<OpenTag>();
            var line = new StringBuilder();
            var plain = new StringBuilder();
            string prefix = "";

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '\n')
                {
                    FlushLine(result, prefix, line, plain, stack);
                    result.Append('\n');
                    prefix = BuildPrefix(stack);
                    continue;
                }

                if (c == '<' && TryReadTag(text, i, out int end, out string name, out bool closing, out bool selfContained))
                {
                    string full = text.Substring(i, end - i + 1);

                    if (selfContained)
                    {
                        line.Append(full);
                        plain.Append('\u25A0');
                    }
                    else if (closing)
                    {
                        for (int s = stack.Count - 1; s >= 0; s--)
                        {
                            if (string.Equals(stack[s].Name, name, StringComparison.OrdinalIgnoreCase))
                            {
                                stack.RemoveAt(s);
                                line.Append(full);
                                break;
                            }
                        }
                    }
                    else
                    {
                        stack.Add(new OpenTag { Name = name, Full = full });
                        line.Append(full);
                    }

                    i = end;
                    continue;
                }

                line.Append(c);
                plain.Append(c);
            }

            FlushLine(result, prefix, line, plain, stack);
            return result.ToString();
        }

        static void FlushLine(StringBuilder result, string prefix, StringBuilder line,
                              StringBuilder plain, List<OpenTag> stack)
        {
            // Keep a trailing '\r' (Windows line endings) outside the tags.
            bool cr = line.Length > 0 && line[line.Length - 1] == '\r';
            if (cr) { line.Length--; plain.Length--; }

            bool hasVisible = false;
            for (int i = 0; i < plain.Length; i++)
                if (!char.IsWhiteSpace(plain[i])) { hasVisible = true; break; }

            if (hasVisible)
            {
                result.Append(prefix).Append(line);
                for (int s = stack.Count - 1; s >= 0; s--)
                    result.Append("</").Append(stack[s].Name).Append('>');
            }
            else
            {
                // Empty or whitespace-only line: no point wrapping it in tags.
                result.Append(plain);
            }

            if (cr) result.Append('\r');
            line.Length = 0;
            plain.Length = 0;
        }

        static string BuildPrefix(List<OpenTag> stack)
        {
            if (stack.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var t in stack) sb.Append(t.Full);
            return sb.ToString();
        }

        // Parses a tag starting at text[start] == '<'. Returns false if it isn't a tag
        // (e.g. a literal "a < b"), in which case the '<' is treated as normal text.
        static bool TryReadTag(string text, int start, out int end, out string name,
                               out bool closing, out bool selfContained)
        {
            end = -1; name = null; closing = false; selfContained = false;

            int gt = text.IndexOf('>', start + 1);
            if (gt < 0) return false;

            int p = start + 1;
            if (p < gt && text[p] == '/') { closing = true; p++; }

            int nameStart = p;
            while (p < gt && char.IsLetter(text[p])) p++;
            if (p == nameStart) return false;

            name = text.Substring(nameStart, p - nameStart);
            end = gt;

            // "<quad ... />" style tags
            if (!closing && (text[gt - 1] == '/' || name.Equals("quad", StringComparison.OrdinalIgnoreCase)))
                selfContained = true;

            return true;
        }
    }

    public class Console
    {
        private static string content = "Loadson\n  made by devilExE\n  licensed under MIT license\n\n";

        public static void Log(string s)
        {
            if (Preferences.instance.fileLog) File.AppendAllText(Path.Combine(Loader.LOADSON_ROOT, "log"), s + "\n");
            content += RichTextParser.WrapTagsPerLine(s) + '\n';
            while (content.Split('\n').Length > 500) content = content.Substring(content.IndexOf("\n") + 1);
        }

        public static void Init()
        {
            windowId = ImGUI_WID.GetWindowId();
            blackTx.SetPixel(0, 0, new Color(35f / 255f, 31f / 255f, 32f / 255f));
            blackTx.Apply();
            if (Preferences.instance.fileLog) File.AppendAllText(Path.Combine(Loader.LOADSON_ROOT, "log"), $"\n\n[{DateTime.Now}]\n");
            consoleWindow.height = Mathf.Min(800, Screen.height - 40);
            consoleWindow.width = Mathf.Min(1000, Screen.width - 40);
            consoleScrollView.width = consoleWindow.width - 5;
            consoleScrollView.height = consoleWindow.height - 20;
        }
        private static int windowId = -1;

        private static bool consoleOpen = false;
        public static void OpenConsole() { consoleOpen = true; }

        private static Texture2D blackTx = new Texture2D(1, 1);

        private static Rect consoleWindow = new Rect(50, 50, 1000, 800);
        private static Rect consoleScrollView = new Rect(5, 20, 995, 780);
        private static Vector2 consoleScroll = new Vector2(0, 0);

        //public static string startLog = "Loadson\n  made by devilExE\n  licensed under MIT license\n\n";
        static bool bottom = true;
        static float oldY;
        public static void _ongui()
        {
            if (consoleOpen)
            {
                consoleWindow = GUI.Window(windowId, consoleWindow, (_) =>
                {
                    GUI.DragWindow(new Rect(0, 0, 1000, 20));
                    Vector2 size = GUI.skin.label.CalcSize(new GUIContent(content));
                    if (bottom && size.y > oldY)
                        consoleScroll.y = size.y - consoleScrollView.height;
                    bottom = consoleScroll.y >= size.y - consoleScrollView.height;
                    oldY = size.y;
                    consoleScroll = GUI.BeginScrollView(consoleScrollView, consoleScroll, new Rect(0, 0, size.x, size.y));
                    GUI.Label(new Rect(0, 0, size.x + 50, size.y + 50), content);
                    GUI.EndScrollView();
                }, "Loadson console");
            }
            if (!Hook_Managers_Start.done)
            {
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, Screen.width, Screen.height), blackTx, new Rect(0, 0, 1, 1));
                Vector2 size = GUI.skin.label.CalcSize(new GUIContent(content));
                consoleScroll = GUI.BeginScrollView(new Rect(0, 0, Screen.width, Screen.height), consoleScroll, new Rect(0, 0, size.x + 50, size.y + 50));
                GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "[Loadson]\n" + content);
                GUI.EndScrollView();
            }
        }

        public static void _update()
        {
            if (Input.GetKeyDown(KeyCode.Backslash)) consoleOpen = !consoleOpen;
        }
    }
}
#endif