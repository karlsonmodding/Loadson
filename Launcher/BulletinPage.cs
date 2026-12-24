using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Launcher
{
    // IMGUI has no underline tag. Measure styled words once, including their wrap positions.
    internal sealed class BulletinPage
    {
        public readonly Announcement Post;
        public readonly float Width;
        public float Height { get; private set; }

        readonly List<(Rect rect, GUIContent content, GUIStyle style, bool underline, Uri link)> items =
            new List<(Rect, GUIContent, GUIStyle, bool, Uri)>();

        public BulletinPage(Announcement post, float width, GUIStyle text, GUIStyle heading, GUIContent title, string meta)
        {
            Post = post;
            Width = width;
            AddBlock(title, heading);
            if (meta.Length != 0) AddBlock(new GUIContent(meta), text);
            Height += 6;
            float x = 0, line = 20;
            var styles = new Dictionary<(int, FontStyle, string), GUIStyle>();
            foreach (var run in NewsRun.Format(post.Body))
            {
                if (run.Text == "\n")
                {
                    Height += line;
                    x = 0;
                    line = 20;
                    continue;
                }

                int size = run.Header ? 17 : 14;
                bool bold = run.Bold || run.Header;
                var face = bold ? (run.Italic ? FontStyle.BoldAndItalic : FontStyle.Bold)
                    : (run.Italic ? FontStyle.Italic : FontStyle.Normal);
                var key = (size, face, run.Color);
                if (!styles.TryGetValue(key, out var style))
                {
                    style = new GUIStyle(text) {
                        fontSize = size, fontStyle = face, wordWrap = false, padding = new RectOffset(),
                        alignment = TextAnchor.UpperLeft
                    };
                    if (run.Color != null && ColorUtility.TryParseHtmlString(run.Color, out var color))
                        style.normal.textColor = color;
                    styles.Add(key, style);
                }
                foreach (Match match in Regex.Matches(run.Text, @"\S+|\s+"))
                {
                    var word = new GUIContent(match.Value);
                    var bounds = style.CalcSize(word);
                    if (x > 0 && x + bounds.x > width)
                    {
                        Height += line;
                        x = 0;
                        line = 20;
                    }
                    if (x == 0 && string.IsNullOrWhiteSpace(word.text)) continue;
                    if (bounds.x > width)
                    {
                        AddBlock(word, new GUIStyle(style) { wordWrap = true }, run.Underline);
                        continue;
                    }
                    line = Mathf.Max(line, bounds.y + 3);
                    items.Add((new Rect(x, Height, bounds.x + 1, bounds.y), word, style, run.Underline, null));
                    x += bounds.x;
                }
            }
            Height += line + 12;
            var button = new GUIStyle(GUI.skin.button) { richText = false, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            int index = 0;
            foreach (var link in post.Links)
            {
                var uri = link.Target;
                if (uri == null) continue;
                string label = string.IsNullOrWhiteSpace(link.Label) ? uri.Host : link.Label + " (" + uri.Host + ")";
                AddBlock(new GUIContent("[" + (++index) + "]  " + label, uri.AbsoluteUri), button, false, uri);
            }
        }

        void AddBlock(GUIContent content, GUIStyle style, bool underline = false, Uri link = null)
        {
            float height = Mathf.Max(link == null ? 0 : 30, style.CalcHeight(content, Width));
            items.Add((new Rect(0, Height, Width, height), content, style, underline, link));
            Height += height + 5;
        }

        public void Draw()
        {
            foreach (var item in items)
            {
                if (item.link != null)
                {
                    if (GUI.Button(item.rect, item.content, item.style)) Application.OpenURL(item.link.AbsoluteUri);
                    continue;
                }
                GUI.Label(item.rect, item.content, item.style);
                if (!item.underline) continue;
                var previous = GUI.color;
                GUI.color = item.style.normal.textColor;
                GUI.DrawTexture(new Rect(item.rect.x, item.rect.yMax, item.rect.width, 1), Texture2D.whiteTexture);
                GUI.color = previous;
            }
        }
    }
}
