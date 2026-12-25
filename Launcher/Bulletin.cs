using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Launcher
{
    public partial class LauncherBehaviour
    {
        const string ReadPostsKey = "LoadsonReadNews";
        Task<Announcement[]> bulletin;
        Announcement[] posts;
        Announcement selectedPost;
        BulletinPage page;
        bool bulletinOpen;
        float notifyUntil;
        Vector2 listScroll, pageScroll;

        static Announcement[] ReadBulletin()
        {
            const string url = "https://raw.githubusercontent.com/karlsonmodding/Loadson/refs/heads/bulletin/bulletin.xml";
            try { return Bulletin.Parse(LoadsonInternal.Https.Download(url, Bulletin.Limit, default, 5000)); }
            catch (Exception) { return null; }
        }

        void PollBulletin()
        {
            if (bulletin == null || !bulletin.IsCompleted) return;
            posts = bulletin.Result;
            bulletin = null;
            if (posts == null) return;
            var saved = PlayerPrefs.GetString(ReadPostsKey, "");
            var read = new HashSet<string>(saved.Split(',').Select(Uri.UnescapeDataString));
            foreach (var post in posts)
                post.Unread = !read.Contains(post.Id);
            if (saved != ReadPostIds()) SaveReadPosts();
            notifyUntil = Time.realtimeSinceStartup + 8;
            if (bulletinOpen) SelectFirstPost();
        }

        string ReadPostIds() => string.Join(",", posts.Where(p => !p.Unread).Select(p => Uri.EscapeDataString(p.Id)));

        void SaveReadPosts()
        {
            PlayerPrefs.SetString(ReadPostsKey, ReadPostIds());
            PlayerPrefs.Save();
        }

        void SelectFirstPost()
        {
            selectedPost = posts.FirstOrDefault(p => p.Unread) ?? posts.FirstOrDefault();
            listScroll = pageScroll = Vector2.zero;
        }

        void DrawBulletinButton()
        {
            bool unread = posts != null && posts.Any(p => p.Unread);
            if (GUI.Button(new Rect(300, 30, 130, 30), unread ? "Announcements *" : "Announcements") ||
                (unread && Time.realtimeSinceStartup < notifyUntil &&
                 GUI.Button(new Rect(300, 60, 130, 30), "Unread news")))
            {
                bulletinOpen = true;
                if (posts != null) SelectFirstPost();
                else if (bulletin == null) bulletin = Task.Run(ReadBulletin);
            }
        }

        static GUIContent ListTitle(Announcement post, GUIStyle style, float width)
        {
            string title = (post.Unread ? "(Unread) " : "") + (post.Pinned ? "[PINNED] " : "") +
                post.Title.Replace('\r', ' ').Replace('\n', ' ');
            var label = new GUIContent(title);
            if (style.CalcSize(label).x <= width) return label;

            var offsets = StringInfo.ParseCombiningCharacters(title);
            int low = 0, high = offsets.Length - 1;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                label.text = title.Substring(0, offsets[mid]) + "…";
                if (style.CalcSize(label).x <= width) low = mid;
                else high = mid - 1;
            }
            label.text = title.Substring(0, offsets[low]).TrimEnd() + "…";
            return label;
        }

        void DrawBulletin()
        {
            float w = Mathf.Min(Screen.width - 16, 760), h = Mathf.Min(Screen.height - 16, 450);
            GUI.ModalWindow(8, new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), _ =>
            {
                if (GUI.Button(new Rect(w - 90, 0, 90, 20), "Close")) bulletinOpen = false;
                if (selectedPost == null)
                {
                    GUI.Label(new Rect(14, 30, w - 28, 40), bulletin != null ? "Loading..." :
                        posts == null ? "News unavailable. Reopen to retry." : "No announcements yet.");
                    return;
                }

                float left = Mathf.Floor(w * 0.35f), height = h - 40;
                var item = new GUIStyle(GUI.skin.button) {
                    richText = false, wordWrap = false, clipping = TextClipping.Clip,
                    alignment = TextAnchor.MiddleLeft, fontSize = 13
                };
                var pinned = new GUIStyle(item) { fontStyle = FontStyle.Bold };
                const int stride = 30;
                listScroll = GUI.BeginScrollView(new Rect(10, 30, left, height), listScroll, new Rect(0, 0, left - 22, posts.Length * stride));
                for (int i = 0; i < posts.Length; i++)
                {
                    var post = posts[i];
                    var style = post.Pinned ? pinned : item;
                    var rect = new Rect(0, i * stride, left - 22, stride - 2);
                    if (GUI.Toggle(rect, post == selectedPost, ListTitle(post, style, rect.width), style) && post != selectedPost)
                    {
                        selectedPost = post;
                        pageScroll = Vector2.zero;
                    }
                }
                GUI.EndScrollView();
                DrawPage(new Rect(left + 18, 30, w - left - 28, height));
            }, "Announcements");
        }

        void DrawPage(Rect area)
        {
            var post = selectedPost;
            var text = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = true, fontSize = 14 };
            var heading = new GUIStyle(text) { fontSize = 19, fontStyle = FontStyle.Bold };
            var title = new GUIContent(post.Title);
            float width = area.width - 22;
            if (page == null || page.Post != post || page.Width != width)
                page = new BulletinPage(post, width, text, heading, title);
            pageScroll = GUI.BeginScrollView(area, pageScroll, new Rect(0, 0, width, page.Height));
            page.Draw();
            GUI.EndScrollView();
            if (post.Unread && Event.current.type == EventType.Repaint)
            {
                post.Unread = false;
                SaveReadPosts();
            }
        }
    }
}
