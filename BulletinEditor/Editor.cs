using Launcher;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BulletinEditor
{
    internal sealed class Editor : Form
    {
        readonly Document document;
        readonly ListBox posts = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
        readonly TextBox title = new TextBox { Dock = DockStyle.Fill };
        readonly TextBox category = new TextBox { Width = 150 };
        readonly TextBox date = new TextBox { Width = 110 };
        readonly CheckBox pinned = new CheckBox { Text = "Pinned", AutoSize = true };
        readonly RichTextBox body = new RichTextBox { Dock = DockStyle.Fill, DetectUrls = false, Font = new Font("Consolas", 11) };
        readonly RichTextBox preview = new RichTextBox {
            Dock = DockStyle.Fill, ReadOnly = true, DetectUrls = false, BackColor = Color.FromArgb(35, 31, 32),
            ForeColor = Color.White, Visible = false
        };
        readonly DataGridView links = new DataGridView {
            Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToResizeRows = false, RowHeadersWidth = 35, BackgroundColor = SystemColors.Window
        };
        readonly Label status = new Label { AutoSize = true };
        readonly Button delete = ButtonFor("Delete");
        readonly FlowLayoutPanel tools = Row();
        Announcement current;
        bool loading;

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                string path = args.FirstOrDefault();
                if (path == null)
                {
                    foreach (var root in new[] { Environment.CurrentDirectory, AppDomain.CurrentDomain.BaseDirectory })
                    {
                        for (var dir = new DirectoryInfo(root); dir != null; dir = dir.Parent)
                        {
                            var file = Path.Combine(dir.FullName, "bulletin.xml");
                            if (File.Exists(file)) { path = file; break; }
                        }
                        if (path != null) break;
                    }
                }
                if (path == null)
                {
                    using (var dialog = new OpenFileDialog { Filter = "Announcement feed|*.xml" })
                    {
                        if (dialog.ShowDialog() != DialogResult.OK) return;
                        path = dialog.FileName;
                    }
                }
                Application.Run(new Editor(new Document(path)));
            }
            catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "Bulletin editor"); }
        }

        static Button ButtonFor(string caption, Action click = null)
        {
            var button = new Button { Text = caption, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 1, 6, 1) };
            if (click != null) button.Click += (s, e) => click();
            return button;
        }

        static FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            row.Controls.AddRange(controls);
            return row;
        }

        static Label Caption(string text) => new Label { Text = text, AutoSize = true, Margin = new Padding(3, 7, 3, 0) };

        internal Editor(Document file)
        {
            document = file;
            Text = "Loadson announcements  —  " + file.Path;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(960, 650);
            ClientSize = new Size(1080, 740);
            Padding = new Padding(12);
            KeyPreview = true;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(layout);
            var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(side, 0, 0);
            side.Controls.Add(Row(ButtonFor("+ New", () => { if (Discard()) SelectPost(null); }), delete));
            side.Controls.Add(posts);

            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8 };
            layout.Controls.Add(panel, 1, 0);
            for (int i = 0; i < 8; i++)
                panel.RowStyles.Add(i == 4 ? new RowStyle(SizeType.Percent, 100) :
                    i == 6 ? new RowStyle(SizeType.Absolute, 135) : new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(Caption("Announcement title"));
            panel.Controls.Add(title);
            panel.Controls.Add(Row(Caption("Category"), category, Caption("Date (YYYY-MM-DD)"), date, pinned));
            tools.Controls.AddRange(new Control[] {
                ButtonFor("Header", () => Prefix("# ")), ButtonFor("List", () => Prefix("- ")),
                ButtonFor("Bold", () => Wrap("b")), ButtonFor("Italic", () => Wrap("i")),
                ButtonFor("Underline", () => Wrap("u")), ButtonFor("Color", ChooseColor),
                ButtonFor("Preview", TogglePreview)
            });
            panel.Controls.Add(tools);
            var content = new Panel { Dock = DockStyle.Fill };
            content.Controls.AddRange(new Control[] { body, preview });
            panel.Controls.Add(content);
            panel.Controls.Add(Row(Caption("Footnotes  •  Use [1], [2] in the text, in row order."), ButtonFor("Remove link", () =>
            {
                if (links.CurrentRow != null && !links.CurrentRow.IsNewRow) links.Rows.Remove(links.CurrentRow);
            })));
            links.Columns.Add("label", "Label");
            links.Columns.Add("url", "HTTPS URL");
            links.Columns[1].FillWeight = 220;
            foreach (DataGridViewColumn column in links.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
            panel.Controls.Add(links);
            status.Margin = new Padding(8, 9, 0, 0);
            panel.Controls.Add(Row(ButtonFor("Save  (Ctrl+S)", SavePost), status));

            posts.SelectedIndexChanged += (s, e) =>
            {
                if (loading) return;
                var target = posts.SelectedItem as Announcement;
                if (Discard()) SelectPost(target);
                else { loading = true; posts.SelectedItem = current; loading = false; }
            };
            delete.Click += (s, e) =>
            {
                if (current != null && MessageBox.Show(this, "Delete “" + current.Title + "” from the file?",
                    "Delete announcement", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                    Write(null);
            };
            FormClosing += (s, e) => e.Cancel = !Discard();
            KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.S) { e.SuppressKeyPress = true; SavePost(); } };
            ReloadList(null);
        }

        void ReloadList(string id)
        {
            loading = true;
            posts.Items.Clear();
            foreach (var post in document.Feed.Posts.OrderByDescending(p => p.Pinned)) posts.Items.Add(post);
            SelectPost(document.Feed.Posts.Find(p => p.Id == id) ?? posts.Items.Cast<Announcement>().FirstOrDefault());
        }

        void SelectPost(Announcement post)
        {
            loading = true;
            if (preview.Visible) TogglePreview();
            current = post;
            posts.SelectedItem = post;
            delete.Enabled = post != null;
            title.Text = post?.Title ?? "";
            category.Text = post?.Category ?? "";
            date.Text = post == null ? DateTime.Today.ToString("yyyy-MM-dd") : post.Date ?? "";
            pinned.Checked = post?.Pinned ?? false;
            body.Text = post?.Body ?? "";
            links.Rows.Clear();
            if (post != null)
                foreach (var link in post.Links) links.Rows.Add(link.Label, link.Url);
            status.Text = post == null ? "New announcement" : "ID  " + post.Id + "    •    Saving changes assigns a new ID.";
            loading = false;
        }

        static string Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        Announcement Draft()
        {
            links.EndEdit();
            var post = new Announcement {
                Title = title.Text.Trim(), Category = Optional(category.Text), Date = Optional(date.Text),
                Pinned = pinned.Checked, Body = body.Text.Replace("\r", "").Trim()
            };
            foreach (DataGridViewRow row in links.Rows)
            {
                if (row.IsNewRow) continue;
                var label = Optional(Convert.ToString(row.Cells[0].Value));
                var url = Optional(Convert.ToString(row.Cells[1].Value));
                if (label != null || url != null) post.Links.Add(new Footnote { Label = label, Url = url });
            }
            return post;
        }

        bool Discard()
        {
            var draft = Draft();
            bool changed = current == null ? draft.Title != "" || draft.Body != "" || draft.Category != null || draft.Links.Count != 0 :
                draft.Title != current.Title || draft.Body != current.Body || draft.Category != current.Category ||
                draft.Date != current.Date || draft.Pinned != current.Pinned ||
                !draft.Links.Select(l => (l.Label, l.Url)).SequenceEqual(current.Links.Select(l => (l.Label, l.Url)));
            return !changed || MessageBox.Show(this, "Discard unsaved changes?", "Announcements",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        void SavePost() => Write(Draft());

        void Write(Announcement replacement)
        {
            try
            {
                document.Save(current, replacement);
                ReloadList(replacement?.Id);
                status.Text = replacement == null ? "Deleted." : "Saved    •    ID  " + replacement.Id;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, "Could not save"); }
        }

        void Wrap(string tag)
        {
            int start = body.SelectionStart;
            string selected = body.SelectedText;
            body.SelectedText = "[" + tag + "]" + selected + "[/" + tag.Split('=')[0] + "]";
            body.Select(start + tag.Length + 2, selected.Length);
            body.Focus();
        }

        void Prefix(string prefix)
        {
            int start = body.Text.LastIndexOf('\n', Math.Max(0, body.SelectionStart - 1)) + 1;
            if (body.SelectionStart == 0) start = 0;
            body.Select(start, body.SelectionStart + body.SelectionLength - start);
            body.SelectedText = prefix + body.SelectedText.Replace("\n", "\n" + prefix);
            body.Focus();
        }

        void ChooseColor()
        {
            using (var picker = new ColorDialog { FullOpen = true })
                if (picker.ShowDialog(this) == DialogResult.OK)
                    Wrap("color=#" + (picker.Color.ToArgb() & 0xffffff).ToString("X6"));
        }

        void TogglePreview()
        {
            bool show = !preview.Visible;
            preview.Visible = show;
            body.Visible = !show;
            foreach (Control control in tools.Controls) control.Enabled = !show;
            var toggle = tools.Controls[tools.Controls.Count - 1];
            toggle.Enabled = true;
            toggle.Text = show ? "Edit" : "Preview";
            if (!show) return;
            preview.Clear();
            foreach (var run in NewsRun.Format(body.Text))
            {
                var style = (run.Bold || run.Header ? FontStyle.Bold : FontStyle.Regular) |
                    (run.Italic ? FontStyle.Italic : 0) | (run.Underline ? FontStyle.Underline : 0);
                using (var font = new Font(Font.FontFamily, run.Header ? 14 : 11, style))
                {
                    preview.SelectionFont = font;
                    preview.SelectionColor = run.Color == null ? Color.White : ColorTranslator.FromHtml(run.Color);
                    preview.AppendText(run.Text);
                }
            }
            preview.Select(0, 0);
            preview.ScrollToCaret();
        }
    }
}
