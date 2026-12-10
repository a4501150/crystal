using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Diagnostics;

namespace Client.MirScenes.Dialogs
{
    public sealed class NoticeDialog : MirImageControl
    {
        public static Regex C = new Regex(@"{((.*?)\/(.*?))}");
        public static Regex L = new Regex(@"\(((.*?)\/(.*?))\)");

        public MirButton CloseButton, UpButton, DownButton, PositionBar, OkButton;
        public List<MirRichTextLine> RichLines;
        public MirImageControl TitleLabel;
        public MirLabel NameLabel;

        public Notice Notice = new Notice();

        Font font = new Font(Settings.FontName, 10F);

        public List<string> CurrentLines = new List<string>();
        private int _index = 0;
        public int MaximumLines = 19;

        public NoticeDialog()
        {
            Index = 961;
            Library = Libraries.Prguse;
            Location = new Point((Settings.ScreenWidth - Size.Width) / 2, (Settings.ScreenHeight - Size.Height) / 3);
            RichLines = new List<MirRichTextLine>();

            MouseWheel += LoginNoticeDialog_MouseWheel;

            Sort = true;

            NameLabel = new MirLabel
            {
                Text = "",
                Parent = this,
                Font = new Font(Settings.FontName, 10F, FontStyle.Bold),
                ForeColour = Color.BurlyWood,
                Location = new Point(30, 6),
                AutoSize = true
            };

            CloseButton = new MirButton
            {
                Index = 360,
                HoverIndex = 361,
                PressedIndex = 362,
                Library = Libraries.Prguse2,
                Parent = this,
                Location = new Point(289, 3),
                Sound = SoundList.ButtonA,
            };
            CloseButton.Click += (o, e) => Hide();

            OkButton = new MirButton
            {
                Enabled = true,
                HoverIndex = 194,
                Index = 193,
                Library = Libraries.Title,
                Location = new Point(120, 436),
                Parent = this,
                PressedIndex = 195,
            };
            OkButton.Click += (o, e) => Hide();

            UpButton = new MirButton
            {
                Index = 470,
                HoverIndex = 471,
                PressedIndex = 472,
                Library = Libraries.Prguse2,
                Parent = this,
                Size = new Size(16, 14),
                Location = new Point(293, 33),
                Sound = SoundList.ButtonA,
                Visible = false
            };
            UpButton.Click += (o, e) =>
            {
                if (_index <= 0) return;

                _index--;

                NewText(CurrentLines, false);
                UpdatePositionBar();
            };

            DownButton = new MirButton
            {
                Index = 473,
                HoverIndex = 474,
                Library = Libraries.Prguse2,
                PressedIndex = 475,
                Parent = this,
                Size = new Size(16, 14),
                Location = new Point(293, 418),
                Sound = SoundList.ButtonA,
                Visible = true
            };
            DownButton.Click += (o, e) =>
            {
                if (_index + MaximumLines >= CurrentLines.Count) return;

                _index++;

                NewText(CurrentLines, false);
                UpdatePositionBar();
            };

            PositionBar = new MirButton
            {
                Index = 205,
                HoverIndex = 206,
                PressedIndex = 206,
                Library = Libraries.Prguse2,
                Location = new Point(293, 46),
                Parent = this,
                Movable = true,
                Sound = SoundList.None,
                Visible = true
            };
            PositionBar.OnMoving += PositionBar_OnMoving;
        }

        private void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int x = 293;
            int y = PositionBar.Location.Y;

            if (y >= 399) y = 399;
            if (y <= 46) y = 46;

            int location = y - 46;
            int interval = 400 / (CurrentLines.Count - MaximumLines);

            double yPoint = location / interval;

            _index = Convert.ToInt16(Math.Floor(yPoint));

            NewText(CurrentLines, false);

            PositionBar.Location = new Point(x, y);
        }

        private void LoginNoticeDialog_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (_index == 0 && count >= 0) return;
            if (_index == CurrentLines.Count - 1 && count <= 0) return;
            if (CurrentLines.Count <= MaximumLines) return;

            _index -= count;

            if (_index < 0) _index = 0;
            if (_index + MaximumLines > CurrentLines.Count - 1) _index = CurrentLines.Count - MaximumLines;

            NewText(CurrentLines, false);

            UpdatePositionBar();
        }

        private void UpdatePositionBar()
        {
            if (CurrentLines.Count <= MaximumLines) return;

            int interval = 400 / (CurrentLines.Count - MaximumLines);

            int x = 293;
            int y = 46 + (_index * interval);

            if (y >= 399) y = 399;
            if (y <= 46) y = 46;

            PositionBar.Location = new Point(x, y);
        }

        public void Update(Notice notice)
        {
            this.Notice = notice;

            List<string> temp = new List<string>();

            if (string.IsNullOrWhiteSpace(notice.Message))
            {
                return;
            }

            string[] lines = notice.Message.Split(new string[] { "\r\n" }, StringSplitOptions.None);

            foreach (string line in lines)
            {
                temp.Add(line);
            }

            NewText(temp);
            Visible = true;
        }

        public void NewText(List<string> lines, bool resetIndex = true)
        {
            if (resetIndex)
            {
                _index = 0;
                CurrentLines = lines;
                UpdatePositionBar();
            }

            if (resetIndex)
            {
                if (Index != -1)
                {
                    MaximumLines = 19;
                    if (lines.Count > MaximumLines)
                    {
                        UpButton.Visible = true;
                        DownButton.Visible = true;
                        PositionBar.Visible = true;
                    }
                    else
                    {
                        UpButton.Visible = false;
                        DownButton.Visible = false;
                        PositionBar.Visible = false;
                    }
                }
                else
                {
                    MaximumLines = 19;
                    UpButton.Visible = false;
                    DownButton.Visible = false;
                    PositionBar.Visible = false;
                }
            }

            for (int i = 0; i < RichLines.Count; i++)
                RichLines[i].Dispose();
            RichLines.Clear();

            if (!string.IsNullOrEmpty(Notice.Title))
            {
                NameLabel.Text = Notice.Title;
            }

            int lastLine = lines.Count > MaximumLines ? ((MaximumLines + _index) > lines.Count ? lines.Count : (MaximumLines + _index)) : lines.Count;

            for (int i = _index; i < lastLine; i++)
            {
                if (i >= lines.Count || string.IsNullOrEmpty(lines[i]))
                    continue;

                string currentLine = lines[i];

                var matchList = new List<Match>();
                matchList.AddRange(C.Matches(currentLine).Cast<Match>());
                matchList.AddRange(L.Matches(currentLine).Cast<Match>());

                var spans = new List<RichTextSpan>();
                int cursor = 0;

                foreach (Match match in matchList.OrderBy(o => o.Index))
                {
                    if (match.Index < cursor)
                        continue;

                    if (match.Index > cursor)
                        spans.Add(new RichTextSpan { Text = currentLine.Substring(cursor, match.Index - cursor), Color = Color.White });

                    string txt = match.Groups[2].Captures[0].Value;
                    string action = match.Groups[3].Captures[0].Value;

                    if (L.IsMatch(match.Value))
                    {
                        string capturedUrl = action;
                        spans.Add(new RichTextSpan
                        {
                            Text = txt,
                            Color = Color.Yellow,
                            HoverColor = Color.Red,
                            PressedColor = Color.Orange,
                            Sound = SoundList.ButtonC,
                            LinkTag = capturedUrl,
                            OnClick = () =>
                            {
                                if (capturedUrl.StartsWith("http://", true, CultureInfo.InvariantCulture) ||
                                    capturedUrl.StartsWith("https://", true, CultureInfo.InvariantCulture))
                                {
                                    Process.Start(new ProcessStartInfo { FileName = capturedUrl, UseShellExecute = true });
                                }
                            },
                        });
                    }
                    else if (C.IsMatch(match.Value))
                    {
                        spans.Add(new RichTextSpan { Text = txt, Color = ColorCompat.FromName(action) });
                    }

                    cursor = match.Index + match.Length;
                }

                if (cursor < currentLine.Length)
                    spans.Add(new RichTextSpan { Text = currentLine.Substring(cursor), Color = Color.White });

                var lineControl = new MirRichTextLine
                {
                    Font = font,
                    OutLine = true,
                    Visible = true,
                    Parent = this,
                    Size = new Size(420, 20),
                    Location = new Point(25, 50 + (i - _index) * 20),
                };
                lineControl.MouseWheel += LoginNoticeDialog_MouseWheel;
                lineControl.SetSpans(spans);
                RichLines.Add(lineControl);
            }
            OkButton.BringToFront();
        }
    }
}
