using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Diagnostics;

namespace Client.MirScenes.Dialogs
{
    public sealed class NoticeDialog : MirWindowFrame
    {
        public static Regex C = new Regex(@"{((.*?)\/(.*?))}");
        public static Regex L = new Regex(@"\(((.*?)\/(.*?))\)");

        public MirSkinButton CloseButton, UpButton, DownButton, PositionBar, OkButton;
        public List<MirRichTextLine> RichLines;
        public MirImageControl TitleLabel;
        public MirLabel NameLabel;

        public Notice Notice = new Notice();

        Font font = new Font(Settings.FontName, 9.5F);

        public List<string> CurrentLines = new List<string>();
        private int _index = 0;
        public int MaximumLines = 18;
        private int _sbX, _sbMinY, _sbMaxY, _textX, _textY, _textW;

        public NoticeDialog()
        {
            const int w = 420, h = 474;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("系统公告", "Notice");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 3);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;
            RichLines = new List<MirRichTextLine>();

            MouseWheel += LoginNoticeDialog_MouseWheel;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            NameLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 26, c.Height - 8),
                NotControl = true
            };

            _textX = c.X + 12;
            _textY = c.Y + 12;
            _textW = c.Width - 42;
            _sbX = c.Right - 18;
            _sbMinY = c.Y + 22;
            _sbMaxY = c.Bottom - 38;

            OkButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point((w - 110) / 2, f.Y + 1), Size = new Size(110, 22), Text = UiKit.L("我知道了", "OK") };
            OkButton.Click += (o, e) => Hide();

            UpButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(_sbX, c.Y + 4), Size = new Size(16, 16), Text = "▲", Visible = false };
            UpButton.Click += (o, e) =>
            {
                if (_index <= 0) return;
                _index--;
                NewText(CurrentLines, false);
                UpdatePositionBar();
            };

            DownButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(_sbX, c.Bottom - 20), Size = new Size(16, 16), Text = "▼", Visible = false };
            DownButton.Click += (o, e) =>
            {
                if (_index + MaximumLines >= CurrentLines.Count) return;
                _index++;
                NewText(CurrentLines, false);
                UpdatePositionBar();
            };

            PositionBar = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(_sbX, _sbMinY), Size = new Size(16, 18), Text = "", Movable = true, Sound = SoundList.None, Visible = false };
            PositionBar.OnMoving += PositionBar_OnMoving;
        }

        private void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int y = Math.Clamp(PositionBar.Location.Y, _sbMinY, _sbMaxY);
            if (CurrentLines.Count > MaximumLines)
            {
                int span = Math.Max(1, _sbMaxY - _sbMinY);
                int location = y - _sbMinY;
                int interval = Math.Max(1, span / (CurrentLines.Count - MaximumLines));
                _index = Math.Clamp((int)Math.Floor((double)location / interval), 0, CurrentLines.Count - MaximumLines);
                NewText(CurrentLines, false);
            }
            PositionBar.Location = new Point(_sbX, y);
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
            if (CurrentLines.Count <= MaximumLines)
            {
                PositionBar.Location = new Point(_sbX, _sbMinY);
                return;
            }

            int span = Math.Max(1, _sbMaxY - _sbMinY);
            int interval = Math.Max(1, span / (CurrentLines.Count - MaximumLines));
            int y = Math.Clamp(_sbMinY + (_index * interval), _sbMinY, _sbMaxY);
            PositionBar.Location = new Point(_sbX, y);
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
                MaximumLines = 18;
                bool needScroll = lines.Count > MaximumLines;
                UpButton.Visible = needScroll;
                DownButton.Visible = needScroll;
                PositionBar.Visible = needScroll;
            }

            for (int i = 0; i < RichLines.Count; i++)
                RichLines[i].Dispose();
            RichLines.Clear();

            if (!string.IsNullOrEmpty(Notice.Title))
            {
                Title = Notice.Title;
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
                    Size = new Size(_textW, 20),
                    Location = new Point(_textX, _textY + (i - _index) * 20),
                };
                lineControl.MouseWheel += LoginNoticeDialog_MouseWheel;
                lineControl.SetSpans(spans);
                RichLines.Add(lineControl);
            }
            OkButton.BringToFront();
        }
    }
}
