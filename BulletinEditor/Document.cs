using Launcher;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace BulletinEditor
{
    internal sealed class Document
    {
        public readonly string Path;
        public Bulletin Feed { get; private set; }
        byte[] original;

        public Document(string path)
        {
            Path = System.IO.Path.GetFullPath(path);
            original = File.ReadAllBytes(Path);
            Feed = Bulletin.Read(original);
            if (Feed.Posts.Any(p => string.IsNullOrWhiteSpace(p.Id)) ||
                Feed.Posts.Select(p => p.Id).Distinct().Count() != Feed.Posts.Count)
                throw new InvalidDataException("Every announcement needs a unique ID.");
        }

        static byte[] Serialize(Bulletin feed)
        {
            var ns = new XmlSerializerNamespaces();
            ns.Add("", "");
            var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false), NewLineChars = "\n" };
            using (var buffer = new MemoryStream())
            {
                using (var xml = XmlWriter.Create(buffer, settings))
                    new XmlSerializer(typeof(Bulletin)).Serialize(xml, feed, ns);
                return buffer.ToArray();
            }
        }

        // A null replacement deletes the selected post. A null current post inserts a new one.
        public void Save(Announcement current, Announcement replacement)
        {
            var next = new Bulletin { Sequence = Feed.Sequence, Posts = Feed.Posts.ToList() };
            if (replacement == null) next.Posts.Remove(current);
            else
            {
                if (string.IsNullOrWhiteSpace(replacement.Title) || string.IsNullOrWhiteSpace(replacement.Body))
                    throw new InvalidDataException("Enter a title and body.");
                if (replacement.Date != null && !DateTime.TryParseExact(replacement.Date, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new InvalidDataException("Use YYYY-MM-DD or leave the date empty.");
                if (replacement.Links.Any(l => l.Target == null))
                    throw new InvalidDataException("Each footnote needs a valid HTTPS URL.");

                if (current == null) next.Posts.Insert(0, replacement);
                else
                {
                    replacement.Id = current.Id;
                    next.Posts[next.Posts.IndexOf(current)] = replacement;
                    if (Serialize(next).SequenceEqual(Serialize(Feed))) return;
                }
                do
                {
                    next.Sequence = checked(next.Sequence + 1);
                    replacement.Id = "news-" + next.Sequence.ToString(CultureInfo.InvariantCulture);
                } while (Feed.Posts.Any(p => p.Id == replacement.Id));
            }

            var bytes = Serialize(next);
            if (bytes.Length > Bulletin.Limit)
                throw new InvalidDataException("The feed exceeds the launcher's 64 KiB limit. Shorten it or remove older posts.");
            if (!File.ReadAllBytes(Path).SequenceEqual(original))
                throw new IOException("The file changed on disk. Reopen it before saving.");
            string temp = Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                File.Replace(temp, Path, null);
            }
            finally { File.Delete(temp); }
            original = bytes;
            Feed = next;
        }
    }
}
