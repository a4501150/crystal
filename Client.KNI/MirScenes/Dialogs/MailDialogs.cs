using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirNetwork;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public class MailListDialog : MirImageControl
    {
        MirImageControl TitleLabel;
        MirButton HelpButton, CloseButton;
        MirLabel TitleTypeLabel, TitleSenderLabel, TitleMessageLabel;

        MirLabel PageLabel;
        MirButton PreviousButton, NextButton;
        MirButton SendButton, ReplyButton, ReadButton, DeleteButton, BlockListButton, BugReportButton, CollectAllButton, DeleteReadButton;

        public MailItemRow[] Rows = new MailItemRow[3];

        public ClientMail SelectedMail;
        public int SelectedIndex;

        private MirSkinTabBar _tabBar;
        private MirInsetBox _inboxBox;
        private MirSkinScrollBar _scrollBar;
        private MirSectionHeader _readerHeader;
        private MirLabel _readerBodyLabel;
        private MirStatBadge _attachGoldBadge;
        private MirItemSlot[] _attachSlots = new MirItemSlot[5];
        private UserItem[] _attachItems = new UserItem[5];
        private MirButton _collectOneButton;

        private int _filterTab; // 0 = Inbox, 2 = Parcels/Auctions
        private int StartIndex = 0;
        private List<ClientMail> _filteredMails = new List<ClientMail>();
        private const int VisibleRows = 3;

        public MailListDialog()
        {
            const int w = 486, h = 520;
            Movable = true;
            Sort = true;
            Location = new Point((Settings.ScreenWidth - w) / 2, 36);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("玛法驿站 · 邮件与包裹", "Mailbox & Parcels"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            var c = layout.Content;
            var f = layout.Footer;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            TitleTypeLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TitleSenderLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            TitleMessageLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            PageLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            PreviousButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            NextButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            SendButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            ReadButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            BlockListButton = new MirButton { Parent = this, Visible = false, Enabled = false };
            BugReportButton = new MirButton { Parent = this, Visible = false, Enabled = false };

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);
            HelpButton = UiKitSkin.CreateButton(this, new Point(w - 54, 7), new Size(22, 20), "?", MirButtonVariant.Slim, () => GameScene.Scene.HelpDialog.DisplayPage(""));

            // Top MirSkinTabBar (exact BuildMailDialogBlueprint parity)
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKitSkin.L("收件箱 (0 未读)", "Inbox (0 Unread)"),
                UiKitSkin.L("发送邮件 / 寄件", "Compose Mail"),
                UiKitSkin.L("附件与回款", "Parcels & Gold"));
            _tabBar.SelectedChanged += (o, idx) =>
            {
                if (idx == 1)
                {
                    _tabBar.SelectedIndex = _filterTab;
                    MirInputBox inputBox = new MirInputBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EnterMailToName));
                    inputBox.OKButton.Click += (o1, e1) =>
                    {
                        GameScene.Scene.MailComposeLetterDialog.ComposeMail(inputBox.InputTextBox.Text);
                        inputBox.Dispose();
                    };
                    inputBox.Show();
                    return;
                }
                _filterTab = idx;
                StartIndex = 0;
                UpdateInterface();
            };

            // Top Inbox list (3 highlight rows + scrollbar)
            int listY = c.Y + 33;
            int listH = 148;
            _inboxBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, listY),
                Size = new Size(c.Width - 22, listH),
                NotControl = true,
            };
            _scrollBar = new MirSkinScrollBar
            {
                Parent = this,
                Location = new Point(c.Right - 16, listY),
                Size = new Size(12, listH),
                Maximum = 0,
                Value = 0,
            };
            _scrollBar.ValueChanged += (o, val) =>
            {
                if (StartIndex == val) return;
                StartIndex = val;
                UpdateInterface();
            };
            MouseWheel += (o, e) =>
            {
                int delta = e.Delta < 0 ? 1 : -1;
                _scrollBar.Value = Math.Clamp(_scrollBar.Value + delta, 0, _scrollBar.Maximum);
            };

            // Middle inline Mail Reader
            int ry = listY + listH + 8;
            _readerHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, ry),
                Size = new Size(c.Width - 8, 22),
                Text = UiKitSkin.L("邮件正文", "Mail Content"),
            };
            var reader = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, ry + 26),
                Size = new Size(c.Width - 8, 100),
                NotControl = true,
            };
            _readerBodyLabel = new MirLabel
            {
                Parent = reader, AutoSize = false, Location = new Point(10, 8), Size = new Size(reader.Size.Width - 20, 84),
                DrawFormat = TextFormatFlags.WordBreak, Font = new Font(Settings.FontName, 8F), ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true, NotControl = true,
                Text = UiKitSkin.L("收件箱为空，或点击上方邮件查看正文与附件。", "Select a mail above to read its message and collect attachments."),
            };

            // Bottom Attachment & Gold strip (exact BuildMailDialogBlueprint layout)
            int ay = ry + 134;
            var attach = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, ay),
                Size = new Size(c.Width - 8, 94),
                NotControl = true,
            };
            _ = new MirLabel
            {
                Parent = attach, AutoSize = false, Location = new Point(10, 6), Size = new Size(200, 18),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold), ForeColour = Color.FromArgb(242, 220, 152),
                OutLine = true, NotControl = true,
                Text = UiKitSkin.L("附件包裹与随附金币：", "Attached Parcel & Gold:"),
            };
            _attachGoldBadge = new MirStatBadge
            {
                Parent = attach,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(attach.Size.Width - 154, 5),
                Size = new Size(144, 20),
                PrimaryColour = UiKitSkin.GoldValueColour,
                Bold = true,
                Text = "0",
            };

            for (int i = 0; i < 5; i++)
            {
                int slotIdx = i;
                var slot = new MirItemSlot
                {
                    Parent = attach,
                    Location = new Point(12 + i * 48, 36),
                    ItemImageIndex = -1,
                };
                slot.MouseEnter += (o, e) =>
                {
                    if (_attachItems[slotIdx] != null)
                        GameScene.Scene?.CreateItemLabel(_attachItems[slotIdx]);
                };
                slot.MouseLeave += (o, e) =>
                {
                    GameScene.Scene?.DisposeItemLabel();
                    GameScene.HoverItem = null;
                };
                _attachSlots[i] = slot;
            }

            _collectOneButton = UiKitSkin.CreateButton(attach, new Point(attach.Size.Width - 122, 42), new Size(110, 24),
                UiKitSkin.L("提取全部附件", "Collect Parcel"), MirButtonVariant.Accent, () =>
                {
                    if (SelectedMail == null) return;
                    if (SelectedMail.Gold > 0 || SelectedMail.Items.Count > 0)
                        Network.Enqueue(new C.CollectParcel { MailID = SelectedMail.MailID });
                });

            // Footer buttons
            CollectAllButton = UiKitSkin.CreateButton(this, new Point(f.X + 4, f.Y + 1), new Size(106, 22),
                UiKitSkin.L("一键收取全部", "Collect All"), MirButtonVariant.Standard, () => Network.Enqueue(new C.CollectAllMail()));

            DeleteReadButton = UiKitSkin.CreateButton(this, new Point(f.X + 116, f.Y + 1), new Size(84, 22),
                UiKitSkin.L("删除已读", "Del Read"), MirButtonVariant.Standard, () => Network.Enqueue(new C.DeleteReadMail()));

            ReplyButton = UiKitSkin.CreateButton(this, new Point(f.X + 206, f.Y + 1), new Size(68, 22),
                UiKitSkin.L("回 复", "Reply"), MirButtonVariant.Slim, () =>
                {
                    if (SelectedMail == null) return;
                    GameScene.Scene.MailComposeLetterDialog.ComposeMail(SelectedMail.SenderName);
                });

            DeleteButton = UiKitSkin.CreateButton(this, new Point(f.X + 280, f.Y + 1), new Size(68, 22),
                UiKitSkin.L("删 除", "Delete"), MirButtonVariant.Slim, () =>
                {
                    if (SelectedMail == null || SelectedMail.Locked) return;
                    if (SelectedMail.Items.Count > 0 || SelectedMail.Gold > 0)
                    {
                        MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ParcelContainsItemsOrGoldDeleteConfirm), MirMessageBoxButtons.YesNo);
                        messageBox.YesButton.Click += (o1, e1) =>
                        {
                            Network.Enqueue(new C.DeleteMail { MailID = SelectedMail.MailID });
                            SelectedMail = null;
                        };
                        messageBox.Show();
                    }
                    else
                    {
                        Network.Enqueue(new C.DeleteMail { MailID = SelectedMail.MailID });
                        SelectedMail = null;
                    }
                });

            _ = UiKitSkin.CreateButton(this, new Point(f.Right - 86, f.Y + 1), new Size(82, 22),
                UiKitSkin.L("关 闭", "Close"), MirButtonVariant.Standard, Hide);
        }

        public void Reset()
        {
            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i] != null) Rows[i].Dispose();
                Rows[i] = null;
            }
        }

        public void UpdateInterface()
        {
            Reset();
            if (GameScene.User == null) return;

            var all = GameScene.User.Mail ?? new List<ClientMail>();
            int unread = all.Count(m => !m.Opened);
            _tabBar?.SetTabText(0, UiKitSkin.L($"收件箱 ({unread} 未读)", $"Inbox ({unread} Unread)"));

            _filteredMails = _filterTab == 2
                ? all.Where(m => m.Gold > 0 || (m.Items != null && m.Items.Count > 0)).ToList()
                : all.ToList();

            int maxScroll = Math.Max(0, _filteredMails.Count - VisibleRows);
            StartIndex = Math.Clamp(StartIndex, 0, maxScroll);
            if (_scrollBar != null)
            {
                _scrollBar.Maximum = maxScroll;
                _scrollBar.Value = StartIndex;
            }

            if (SelectedMail == null || !_filteredMails.Any(m => m.MailID == SelectedMail.MailID))
                SelectedMail = _filteredMails.Count > 0 ? _filteredMails[0] : null;
            else
                SelectedMail = _filteredMails.First(m => m.MailID == SelectedMail.MailID);

            for (int i = 0; i < VisibleRows; i++)
            {
                if (i + StartIndex >= _filteredMails.Count) break;

                Rows[i] = new MailItemRow
                {
                    Mail = _filteredMails[i + StartIndex],
                    Location = new Point(_inboxBox.Location.X + 6, _inboxBox.Location.Y + 6 + i * 44),
                    Size = new Size(_inboxBox.Size.Width - 12, 40),
                    Parent = this,
                };

                Rows[i].Click += (o, e) =>
                {
                    MailItemRow row = (MailItemRow)o;
                    if (row.Mail == null) return;
                    if (row.Mail != SelectedMail)
                    {
                        SelectedMail = row.Mail;
                        SelectedIndex = FindSelectedIndex();
                        if (!SelectedMail.Opened)
                            Network.Enqueue(new C.ReadMail { MailID = SelectedMail.MailID });
                        UpdateRows();
                    }
                    else
                    {
                        if (SelectedMail.Gold > 0 || SelectedMail.Items.Count > 0)
                            GameScene.Scene.MailReadParcelDialog.ReadMail(SelectedMail);
                        else
                            GameScene.Scene.MailReadLetterDialog.ReadMail(SelectedMail);
                    }
                };
            }

            UpdateRows();
        }

        public int FindSelectedIndex()
        {
            if (SelectedMail != null)
            {
                for (int i = 0; i < Rows.Length; i++)
                    if (Rows[i] != null && Rows[i].Mail == SelectedMail) return i;
            }
            return 0;
        }

        public void UpdateRows()
        {
            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i] == null) continue;
                Rows[i].Selected = Rows[i].Mail == SelectedMail;
                Rows[i].UpdateInterface();
            }

            if (SelectedMail != null)
            {
                _readerHeader.Text = UiKitSkin.L($"邮件正文 · 发件人：{SelectedMail.SenderName}", $"Message · From: {SelectedMail.SenderName}");
                _readerBodyLabel.Text = string.IsNullOrWhiteSpace(SelectedMail.Message)
                    ? UiKitSkin.L("(无正文内容)", "(No message text)")
                    : SelectedMail.Message;
                _attachGoldBadge.Text = SelectedMail.Gold.ToString("###,###,##0");

                bool hasItems = SelectedMail.Items != null && SelectedMail.Items.Count > 0;
                for (int i = 0; i < 5; i++)
                {
                    if (hasItems && i < SelectedMail.Items.Count && SelectedMail.Items[i] != null)
                    {
                        GameScene.Bind(SelectedMail.Items[i]);
                        _attachItems[i] = SelectedMail.Items[i];
                        _attachSlots[i].ItemImageIndex = SelectedMail.Items[i].Image;
                        _attachSlots[i].Count = SelectedMail.Items[i].Count;
                        _attachSlots[i].Selected = (i == 0);
                    }
                    else
                    {
                        _attachItems[i] = null;
                        _attachSlots[i].ItemImageIndex = -1;
                        _attachSlots[i].Count = 0;
                        _attachSlots[i].Selected = false;
                    }
                }

                _collectOneButton.Enabled = !SelectedMail.Collected && (SelectedMail.Gold > 0 || hasItems);
                ReplyButton.Enabled = SelectedMail.CanReply;
                DeleteButton.Enabled = !SelectedMail.Locked;
            }
            else
            {
                _readerHeader.Text = UiKitSkin.L("邮件正文", "Mail Content");
                _readerBodyLabel.Text = UiKitSkin.L("当前收件箱暂无邮件。", "Your mailbox is currently empty.");
                _attachGoldBadge.Text = "0";
                for (int i = 0; i < 5; i++)
                {
                    _attachItems[i] = null;
                    _attachSlots[i].ItemImageIndex = -1;
                    _attachSlots[i].Count = 0;
                    _attachSlots[i].Selected = false;
                }
                _collectOneButton.Enabled = false;
                ReplyButton.Enabled = false;
                DeleteButton.Enabled = false;
            }
        }

        public override void Show()
        {
            if (Visible) return;
            Visible = true;
            UpdateInterface();
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;
            SelectedMail = null;
            SelectedIndex = -1;
        }

        public void Toggle()
        {
            if (!Visible) Show();
            else Hide();
        }
    }

    public class MailItemRow : MirControl
    {
        public ClientMail Mail = null;

        public MirLabel SenderLabel, MessageLabel, DateLabel;
        public MirImageControl IconImage, UnreadImage, ParcelImage, LockedImage, SelectedImage;

        public bool Selected = false;

        public MailItemRow()
        {
            Sound = SoundList.ButtonA;
            Size = new Size(422, 40);
            BackColour = Color.Transparent;
            DrawControlTexture = false;

            BeforeDraw += (o, e) => UpdateInterface();

            // Hidden legacy sprite proxies so public fields stay non-null
            IconImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            UnreadImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            LockedImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            ParcelImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            SelectedImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            MessageLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(8, 4),
                Size = new Size(310, 17),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                Parent = this,
                NotControl = true,
            };

            SenderLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(16, 22),
                Size = new Size(220, 15),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.2F),
                ForeColour = Color.FromArgb(170, 176, 188),
                OutLine = true,
                Parent = this,
                NotControl = true,
            };

            DateLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(Size.Width - 96, 11),
                Size = new Size(88, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.2F),
                ForeColour = Color.FromArgb(154, 160, 174),
                OutLine = true,
                Parent = this,
                NotControl = true,
            };
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (DateLabel != null) DateLabel.Location = new Point(Math.Max(140, Size.Width - 96), 11);
            if (MessageLabel != null) MessageLabel.Size = new Size(Math.Max(100, Size.Width - 108), 17);
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X, y = DisplayLocation.Y;
            bool hovered = MouseControl == this;
            UiKit.DrawNineSlice(UiKit.DefaultTheme, Selected ? "input_focus" : "inset", x, y, Size.Width, Size.Height);
            if (Selected)
                DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(62, 168, 124, 46));
            else if (hovered)
                DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(34, 152, 118, 56));
            base.DrawControl();
        }

        public void UpdateInterface()
        {
            if (Mail == null) return;

            string snippet = (Mail.Message ?? string.Empty).Replace("\r\n", " ").Replace("\n", " ").Trim();
            if (string.IsNullOrEmpty(snippet)) snippet = UiKitSkin.L("（包裹附件邮件）", "(Parcel Mail)");
            if (snippet.Length > 26) snippet = snippet.Substring(0, 26) + "…";

            string prefix = !Mail.Opened ? "● " : (Mail.Locked ? "★ " : "  ");
            MessageLabel.Text = prefix + snippet;
            MessageLabel.ForeColour = Selected ? Color.FromArgb(255, 228, 134) : (!Mail.Opened ? Color.FromArgb(248, 242, 220) : Color.FromArgb(212, 214, 220));

            SenderLabel.Text = UiKitSkin.L($"发件人：{Mail.SenderName}", $"From: {Mail.SenderName}");

            bool hasAttach = !Mail.Collected && (Mail.Gold > 0 || (Mail.Items != null && Mail.Items.Count > 0));
            if (hasAttach)
            {
                DateLabel.Text = UiKitSkin.L("[含附件]", "[Parcel]");
                DateLabel.ForeColour = UiKitSkin.GoldValueColour;
            }
            else
            {
                DateLabel.Text = Mail.DateSent != DateTime.MinValue ? Mail.DateSent.ToString("MM-dd HH:mm") : UiKitSkin.L("已读", "Read");
                DateLabel.ForeColour = Color.FromArgb(154, 160, 174);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Mail = null;
            SenderLabel = null;
            MessageLabel = null;
            DateLabel = null;
            SelectedImage = null;
            IconImage = null;
            Selected = false;
        }

        protected override void OnMouseEnter()
        {
            base.OnMouseEnter();
            GameScene.Scene.CreateMailLabel(Mail);
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            GameScene.Scene.DisposeMailLabel();
        }
    }

    public class MailComposeLetterDialog : MirImageControl
    {
        MirLabel RecipientNameLabel;
        MirTextBox MessageTextBox;
        MirButton SendButton, CancelButton, CloseButton;

        public MailComposeLetterDialog()
        {
            const int w = 288, h = 336;
            Movable = true;
            Sort = true;
            Location = new Point(120, 100);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("撰写书信", "Compose Letter"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            var c = layout.Content;
            var f = layout.Footer;
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 6), Size = new Size(56, 18), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("收件人：", "To:") };
            RecipientNameLabel = new MirLabel
            {
                Text = "",
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Location = new Point(c.X + 66, c.Y + 6),
                Size = new Size(c.Width - 74, 18),
                NotControl = true,
            };

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 30), Size = new Size(c.Width - 12, c.Height - 36), NotControl = true };
            MessageTextBox = new MirTextBox
            {
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F),
                Location = new Point(c.X + 12, c.Y + 36),
                Size = new Size(c.Width - 24, c.Height - 48),
            };
            MessageTextBox.MultiLine();

            SendButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 102, f.Y + 1), new Size(96, 22), UiKitSkin.L("发 送", "Send"), MirButtonVariant.Accent, () =>
            {
                Network.Enqueue(new C.SendMail { Name = RecipientNameLabel.Text, Message = MessageTextBox.Text });
                Hide();
            });

            CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 6, f.Y + 1), new Size(96, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Hide);
        }

        public void ComposeMail(string recipientName, string message = "")
        {
            if (string.IsNullOrEmpty(recipientName)) return;

            RecipientNameLabel.Text = recipientName;
            MessageTextBox.Text = message;

            MessageTextBox.SetFocus();

            Visible = true;
        }
    }
    public class MailComposeParcelDialog : MirImageControl
    {
        public MirLabel RecipientNameLabel, ParcelCostLabel, GoldSendLabel;
        MirTextBox MessageTextBox;
        MirButton StampButton, SendButton, CancelButton, CloseButton;
        MirImageControl ItemCover;

        private const uint _cellCount = 5;

        public MirItemCell[] Cells = new MirItemCell[_cellCount];

        public static UserItem[] Items = new UserItem[_cellCount];
        public static ulong[] ItemsIdx = new ulong[_cellCount];

        public uint GiftGoldAmount = 0;
        public bool Stamped = false;

        public MailComposeParcelDialog()
        {
            const int w = 296, h = 428;
            Movable = true;
            Sort = true;
            Location = new Point(Math.Min(Settings.ScreenWidth - w - 12, 480), 40);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("寄送包裹附件", "Send Parcel"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            var c = layout.Content;
            var f = layout.Footer;
            CloseButton = UiKitSkin.CreateCloseButton(this, w, () => { ResetLockedCells(); Hide(); });

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 6), Size = new Size(56, 18), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("收件人：", "To:") };
            RecipientNameLabel = new MirLabel
            {
                Text = "",
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Location = new Point(c.X + 66, c.Y + 6),
                Size = new Size(134, 18),
                NotControl = true,
            };

            StampButton = UiKitSkin.CreateButton(this, new Point(c.Right - 72, c.Y + 4), new Size(66, 20), UiKitSkin.L("贴邮票", "Stamp"), MirButtonVariant.Slim, StampParcel);

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 30), Size = new Size(c.Width - 12, 168), NotControl = true };
            MessageTextBox = new MirTextBox
            {
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F),
                Location = new Point(c.X + 12, c.Y + 36),
                Size = new Size(c.Width - 24, 156),
            };
            MessageTextBox.MultiLine();

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 206), Size = new Size(66, 18), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("邮费：", "Postage:") };
            ParcelCostLabel = new MirLabel
            {
                DrawFormat = TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                Location = new Point(c.X + 76, c.Y + 206),
                Parent = this,
                Size = new Size(180, 18),
                NotControl = true,
            };

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 228), Size = new Size(66, 18), ForeColour = UiKitSkin.GoldTitleColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("附赠金币：", "Gold:") };
            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 74, c.Y + 226), Size = new Size(c.Width - 80, 22), NotControl = true };
            GoldSendLabel = new MirLabel
            {
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                Location = new Point(c.X + 80, c.Y + 227),
                Parent = this,
                Size = new Size(c.Width - 92, 20),
                Sound = SoundList.Gold,
                Hint = UiKitSkin.L("点击输入附赠金币金额", "Click to enter gold amount"),
            };
            GoldSendLabel.Click += (o, e) =>
            {
                if (GameScene.SelectedCell == null && GameScene.Gold > 0)
                {
                    MirAmountBox amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SendAmount), 116, GameScene.Gold);
                    amountBox.OKButton.Click += (c2, a) =>
                    {
                        if (amountBox.Amount > 0)
                        {
                            GiftGoldAmount += amountBox.Amount;
                            GameScene.Gold -= amountBox.Amount;
                        }
                        GoldSendLabel.Text = GiftGoldAmount.ToString("###,###,##0");
                        CalculatePostage();
                    };
                    amountBox.Show();
                    GameScene.PickedUpGold = false;
                }
            };

            var slotBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 258), Size = new Size(c.Width - 12, 54), NotControl = true };
            int startX = slotBox.Location.X + (slotBox.Size.Width - 5 * 44) / 2 + 2;
            for (int i = 0; i < Cells.Length; i++)
            {
                Cells[i] = new MirItemCell
                {
                    BorderColour = Color.Lime,
                    Size = new Size(40, 34),
                    GridType = MirGridType.Mail,
                    Library = Libraries.Items,
                    Parent = this,
                    Location = new Point(startX + (i * 44), slotBox.Location.Y + 10),
                    ItemSlot = i
                };
            }

            ItemCover = new MirImageControl
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                Location = new Point(startX + 44, slotBox.Location.Y + 10),
                Size = new Size(4 * 44 - 4, 34),
                NotControl = true,
            };
            ItemCover.BeforeDraw += (o, e) =>
            {
                if (!ItemCover.Visible) return;
                DXManager.FillRect(new Rectangle(ItemCover.DisplayLocation, ItemCover.Size), Color.FromArgb(165, 16, 14, 12));
            };

            SendButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 104, f.Y + 1), new Size(98, 22), UiKitSkin.L("寄出包裹", "Send"), MirButtonVariant.Accent,
                () => Network.Enqueue(new C.SendMail { Name = RecipientNameLabel.Text, Message = MessageTextBox.Text, Gold = GiftGoldAmount, ItemsIdx = ItemsIdx, Stamped = Stamped }));

            CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 6, f.Y + 1), new Size(98, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard,
                () => { ResetLockedCells(); Hide(); });
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;

            Reset();
        }

        public void Reset()
        {
            GameScene.Gold += GiftGoldAmount;
            GiftGoldAmount = 0;
            Stamped = false;

            ResetLockedCells();
        }

        public void ResetLockedCells()
        {
            for (int i = 0; i < _cellCount; i++)
            {
                MirItemCell cell = Cells[i];

                if (cell.Item != null)
                {
                    Network.Enqueue(new C.MailLockedItem { UniqueID = cell.Item.UniqueID, Locked = false });
                    cell.Item = null;
                }

                ItemsIdx[i] = 0;
            }
        }

        private void StampParcel()
        {
            if(!Stamped)
            {
                for (int i = 0; i < GameScene.User.Inventory.Length; i++)
                {
                    UserItem item = GameScene.User.Inventory[i];
                    if (item == null || item.Info.Type != ItemType.Nothing || item.Info.Shape != 1) continue;

                    Stamped = true;
                    break;
                }
            }
            else
                Stamped = false;

            CalculatePostage();
            UpdateParcel();
            ResetLockedCells();
        }

        private void UpdateParcel()
        {
            if (Stamped)
            {
                StampButton.Index = 204;
                StampButton.HoverIndex = 204;
                StampButton.PressedIndex = 204;

                for (int i = 1; i < Cells.Length; i++)
                {
                    Cells[i].Enabled = true;
                }

                ItemCover.Visible = false;
            }
            else
            {
                StampButton.Index = 203;
                StampButton.HoverIndex = 203;
                StampButton.PressedIndex = 203;

                for (int i = 1; i < Cells.Length; i++)
                {
                    Cells[i].Enabled = false;
                }

                ItemCover.Visible = true;
            }
        }


        public void CalculatePostage()
        {
            Network.Enqueue(new C.MailCost { Gold = GiftGoldAmount, ItemsIdx = ItemsIdx, Stamped = Stamped });
        }

        public void ComposeMail(string recipientName)
        {
            if (string.IsNullOrEmpty(recipientName)) return;

            RecipientNameLabel.Text = recipientName;
            MessageTextBox.Text = string.Empty;
            MessageTextBox.SetFocus();

            UpdateParcel();

            //Disable last 4 item slots
            for (int i = 1; i < Cells.Length; i++)
            {
                Cells[i].Enabled = false;
            }

            ParcelCostLabel.Text = "0";
            GoldSendLabel.Text = "0";

            ResetLockedCells();

            Visible = true;
        }
    }

    public class MailReadLetterDialog : MirImageControl
    {
        MirLabel SenderNameLabel, DateSentLabel, MessageLabel;

        MirButton DeleteButton, LockButton, CancelButton, CloseButton;

        public ClientMail Mail;

        public MailReadLetterDialog()
        {
            const int w = 288, h = 336;
            Movable = true;
            Sort = true;
            Location = new Point(120, 100);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("阅读邮件", "Read Letter"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            var c = layout.Content;
            var f = layout.Footer;
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 4), Size = new Size(56, 17), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("发件人：", "From:") };
            SenderNameLabel = new MirLabel
            {
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Location = new Point(c.X + 66, c.Y + 4),
                Size = new Size(c.Width - 74, 17),
                NotControl = true,
            };

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 23), Size = new Size(56, 17), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("时  间：", "Date:") };
            DateSentLabel = new MirLabel
            {
                Parent = this,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                Location = new Point(c.X + 66, c.Y + 23),
                Size = new Size(c.Width - 74, 17),
                NotControl = true,
            };

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 44), Size = new Size(c.Width - 12, c.Height - 50), NotControl = true };
            MessageLabel = new MirLabel
            {
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.WordBreak,
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F),
                Location = new Point(c.X + 12, c.Y + 50),
                Size = new Size(c.Width - 24, c.Height - 62),
                NotControl = true,
            };

            int bw = (f.Width - 16) / 3;
            DeleteButton = UiKitSkin.CreateButton(this, new Point(f.X + 4, f.Y + 1), new Size(bw, 22), UiKitSkin.L("删 除", "Delete"), MirButtonVariant.Standard, () =>
            {
                if (Mail == null || Mail.Locked) return;
                Network.Enqueue(new C.DeleteMail { MailID = Mail.MailID });
                Mail = null;
                Hide();
            });

            LockButton = UiKitSkin.CreateButton(this, new Point(f.X + 8 + bw, f.Y + 1), new Size(bw, 22), UiKitSkin.L("锁 定", "Lock"), MirButtonVariant.Standard, () =>
            {
                if (Mail == null) return;
                Mail.Locked = !Mail.Locked;
                LockButton.UiKitActive = Mail.Locked;
                Network.Enqueue(new C.LockMail { MailID = Mail.MailID, Lock = Mail.Locked });
            });

            CancelButton = UiKitSkin.CreateButton(this, new Point(f.X + 12 + bw * 2, f.Y + 1), new Size(f.Width - 16 - bw * 2, 22), UiKitSkin.L("关 闭", "Close"), MirButtonVariant.Standard, Hide);
        }

        public void ReadMail(ClientMail mail)
        {
            if (mail == null) return;

            Mail = mail;

            if (!Mail.Opened)
            {
                Network.Enqueue(new C.ReadMail { MailID = Mail.MailID });
            }

            SenderNameLabel.Text = Mail.SenderName;
            DateSentLabel.Text = Mail.DateSent.ToString("dd/MM/yy H:mm:ss");
            MessageLabel.Text = Mail.Message.Replace("\\r\\n", "\r\n");

            Visible = true;
        }
    }
    public class MailReadParcelDialog : MirImageControl
    {
        MirLabel SenderNameLabel, DateSentLabel, MessageLabel, GoldSendLabel;

        MirButton CollectButton, CancelButton, CloseButton;

        public MirItemCell[] Cells = new MirItemCell[5];

        public ClientMail Mail;

        private int _parcelSlotsStartX, _parcelSlotsY;

        public MailReadParcelDialog()
        {
            const int w = 296, h = 416;
            Movable = true;
            Sort = true;
            Location = new Point(120, 100);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("包裹与附件详情", "Read Parcel"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            var c = layout.Content;
            var f = layout.Footer;
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 4), Size = new Size(56, 17), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("发件人：", "From:") };
            SenderNameLabel = new MirLabel
            {
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Location = new Point(c.X + 66, c.Y + 4),
                Size = new Size(c.Width - 74, 17),
                NotControl = true,
            };

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 23), Size = new Size(56, 17), ForeColour = UiKitSkin.MutedLabelColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("时  间：", "Date:") };
            DateSentLabel = new MirLabel
            {
                Parent = this,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                Location = new Point(c.X + 66, c.Y + 23),
                Size = new Size(c.Width - 74, 17),
                NotControl = true,
            };

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 44), Size = new Size(c.Width - 12, 166), NotControl = true };
            MessageLabel = new MirLabel
            {
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.WordBreak,
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F),
                Location = new Point(c.X + 12, c.Y + 50),
                Size = new Size(c.Width - 24, 154),
                NotControl = true,
            };

            _ = new MirLabel { Parent = this, AutoSize = false, Location = new Point(c.X + 8, c.Y + 218), Size = new Size(66, 20), ForeColour = UiKitSkin.GoldTitleColour, OutLine = true, NotControl = true, Text = UiKitSkin.L("附赠金币：", "Gold:") };
            GoldSendLabel = new MirLabel
            {
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                Location = new Point(c.X + 76, c.Y + 218),
                Parent = this,
                Size = new Size(180, 20),
                NotControl = true,
            };

            var slotBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, c.Y + 244), Size = new Size(c.Width - 12, 54), NotControl = true };
            _parcelSlotsStartX = slotBox.Location.X + (slotBox.Size.Width - 5 * 44) / 2 + 2;
            _parcelSlotsY = slotBox.Location.Y + 10;

            CollectButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 104, f.Y + 1), new Size(98, 22), UiKitSkin.L("收取附件", "Collect"), MirButtonVariant.Accent,
                () => Network.Enqueue(new C.CollectParcel { MailID = Mail.MailID }));

            CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 6, f.Y + 1), new Size(98, 22), UiKitSkin.L("关 闭", "Close"), MirButtonVariant.Standard, Hide);
        }

        public void ReadMail(ClientMail mail)
        {
            if (mail == null) return;

            Mail = mail;

            if (!Mail.Opened)
            {
                Network.Enqueue(new C.ReadMail { MailID = Mail.MailID });
            }

            ResetCells();

            SenderNameLabel.Text = Mail.SenderName;
            DateSentLabel.Text = Mail.DateSent.ToString("dd/MM/yy H:mm:ss");
            MessageLabel.Text = Mail.Message.Replace("\\r\\n", "\r\n");
            GoldSendLabel.Text = Mail.Gold.ToString("###,###,##0");

            if (Mail.Items.Count > 0)
            {
                for (int i = 0; i < Cells.Length; i++)
                {
                    if (i >= Mail.Items.Count) break;

                    Cells[i] = new MirItemCell
                    {
                        BorderColour = Color.Lime,
                        Size = new Size(40, 34),
                        GridType = MirGridType.Mail,
                        Library = Libraries.Items,
                        Parent = this,
                        Location = new Point(_parcelSlotsStartX + (i * 44), _parcelSlotsY),
                        ItemSlot = i,
                        Item = Mail.Items[i]
                    };
                }
            }

            if (!Mail.Collected)
            {
                CollectButton.Index = 683;
                CollectButton.HoverIndex = 684;
                CollectButton.PressedIndex = 685;
                CollectButton.Enabled = false;
            }
            else
            {
                CollectButton.Index = 680;
                CollectButton.HoverIndex = 681;
                CollectButton.PressedIndex = 682;
                CollectButton.Enabled = true;
            }

            Visible = true;
        }

        public void ResetCells()
        {
            foreach (var item in Cells)
            {
                if (item == null) continue;

                if (item.Item != null)
                {
                    item.Item = null;
                }
            }
        }
    }
}
