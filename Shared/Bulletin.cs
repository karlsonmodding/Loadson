using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Serialization;

namespace Launcher
{
    [XmlRoot("Announcements")]
    public class Bulletin
    {
        public const int Limit = 65536;
        [XmlAttribute("sequence")] public long Sequence;
        [XmlElement("Announcement")] public List<Announcement> Posts = new List<Announcement>();

        public static Bulletin Read(byte[] bytes)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using (var stream = new MemoryStream(bytes))
            using (var reader = XmlReader.Create(stream, settings))
            {
                var feed = (Bulletin)new XmlSerializer(typeof(Bulletin)).Deserialize(reader);
                foreach (var post in feed.Posts)
                {
                    post.Body = (post.Body ?? "").Trim();
                    if (!string.IsNullOrWhiteSpace(post.Link))
                        post.Links.Insert(0, new Footnote { Url = post.Link });
                    post.Link = null;
                }
                return feed;
            }
        }

        internal static Announcement[] Parse(byte[] bytes)
        {
            var ids = new HashSet<string>();
            return Read(bytes).Posts.Where(p => !string.IsNullOrWhiteSpace(p.Id) && p.Id.Length <= 80 &&
                !string.IsNullOrWhiteSpace(p.Title) && p.Body.Length > 0 && ids.Add(p.Id))
                .OrderByDescending(p => p.Pinned).ToArray();
        }
    }

    public class Footnote
    {
        [XmlAttribute("label")] public string Label;
        [XmlAttribute("url")] public string Url;

        internal Uri Target => Uri.TryCreate(Url, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 ? uri : null;
    }

    public class Announcement
    {
        [XmlAttribute("id")] public string Id;
        [XmlAttribute("category")] public string Category;
        [XmlAttribute("title")] public string Title;
        [XmlAttribute("date")] public string Date;
        [XmlAttribute("pinned")] public bool Pinned;
        [XmlAttribute("link")] public string Link;
        [XmlText] public string Body;
        [XmlElement("Link")] public List<Footnote> Links = new List<Footnote>();
        internal bool Unread { get; set; }
        public override string ToString() => (Pinned ? "★  " : "") + Title;
    }

    internal class NewsRun
    {
        public string Text, Color;
        public bool Bold, Italic, Underline, Header;

        static readonly Regex Tokens = new Regex(@"(\[/?(?:b|i|u|color)\]|\[color=#[0-9A-Fa-f]{6}\]|\n)");

        public static IEnumerable<NewsRun> Format(string body)
        {
            var state = new NewsRun();
            var colors = new Stack<string>();
            bool start = true;
            foreach (string token in Tokens.Split(body.Replace("\r", "")))
            {
                if (token.Length == 0) continue;
                switch (token)
                {
                    case "[b]": state.Bold = true; continue;
                    case "[/b]": state.Bold = false; continue;
                    case "[i]": state.Italic = true; continue;
                    case "[/i]": state.Italic = false; continue;
                    case "[u]": state.Underline = true; continue;
                    case "[/u]": state.Underline = false; continue;
                    case "[/color]": state.Color = colors.Count > 0 ? colors.Pop() : null; continue;
                    case "\n":
                        yield return new NewsRun { Text = "\n" };
                        state.Header = false;
                        start = true;
                        continue;
                }
                if (token.StartsWith("[color=#") && Tokens.IsMatch(token))
                {
                    colors.Push(state.Color);
                    state.Color = token.Substring(7, 7);
                    continue;
                }
                string text = token;
                if (start && text.StartsWith("# ")) { state.Header = true; text = text.Substring(2); }
                else if (start && text.StartsWith("- ")) text = "• " + text.Substring(2);
                start = false;
                state.Text = text;
                yield return (NewsRun)state.MemberwiseClone();
            }
        }
    }
}
