using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using Font = System.Drawing.Font;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class FriendDialog : MirWindowFrame
    {
        public MirImageControl TitleLabel, FriendLabel, BlacklistLabel;
        public MirLabel PageNumberLabel;
        public MirSkinButton CloseButton, PreviousButton, NextButton;
        public MirSkinButton AddButton, RemoveButton, MemoButton, EmailButton, WhisperButton;
        public FriendRow[] Rows = new FriendRow[12];

        public List<ClientFriend> Friends = new List<ClientFriend>();
        private ClientFriend SelectedFriend = null;
        private bool _tempBlockedTab = false;
        private bool _blockedTab = false;

        public int SelectedIndex = 0;
        public int StartIndex = 0;
        public int Page = 0;

        private MirSkinTabBar _tabBar;
        private MirSkinInput _quickAddInput;
        private MirInsetBox _listBox;

        public FriendDialog()
        {
            const int w = 396, h = 424;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("好友与黑名单", "Friends & Blacklist");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            FriendLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            BlacklistLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(UiKit.L("好友列表", "Friends"), UiKit.L("黑名单", "Blacklist"));
            _tabBar.SelectedChanged += (o, idx) =>
            {
                _tempBlockedTab = idx == 1;
                UpdateDisplay();
            };

            _quickAddInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 32),
                Size = new Size(c.Width - 96, 24),
                Placeholder = UiKit.L("输入玩家名称添加好友...", "Enter player name..."),
                MaxLength = 20,
            };

            AddButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(c.Right - 88, c.Y + 32),
                Size = new Size(84, 24),
                Text = UiKit.L("+ 添加", "+ Add"),
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AddFriend),
            };
            AddButton.Click += (o, e) =>
            {
                string typed = (_quickAddInput?.Text ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(typed))
                {
                    Network.Enqueue(new C.AddFriend { Name = typed, Blocked = _blockedTab });
                    _quickAddInput.Text = string.Empty;
                    return;
                }
                string message = _blockedTab
                    ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendEnterBlockName)
                    : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendEnterAddName);
                MirInputBox inputBox = new MirInputBox(message);
                inputBox.OKButton.Click += (o1, e1) =>
                {
                    Network.Enqueue(new C.AddFriend { Name = inputBox.InputTextBox.Text, Blocked = _blockedTab });
                    inputBox.Dispose();
                };
                inputBox.Show();
            };

            _listBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 62), Size = new Size(c.Width - 8, 232), NotControl = true };

            int pagerY = c.Y + 298;
            PreviousButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(w / 2 - 74, pagerY), Size = new Size(34, 20), Text = "◀" };
            PreviousButton.Click += (o, e) =>
            {
                Page--;
                if (Page < 0) Page = 0;
                StartIndex = Rows.Length * Page;
                Update();
            };

            PageNumberLabel = new MirLabel
            {
                Text = "1 / 1",
                Parent = this,
                Size = new Size(72, 18),
                Location = new Point(w / 2 - 36, pagerY + 1),
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                NotControl = true,
            };

            NextButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(w / 2 + 40, pagerY), Size = new Size(34, 20), Text = "▶" };
            NextButton.Click += (o, e) =>
            {
                Page++;
                if (Page > Friends.Count / Rows.Length) Page = Friends.Count / Rows.Length;
                StartIndex = Rows.Length * Page;
                Update();
            };

            int bw = (f.Width - 20) / 5;
            RemoveButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("删除", "Del"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RemoveFriend) };
            RemoveButton.Click += (o, e) =>
            {
                if (SelectedFriend == null) return;
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmRemoveItem, SelectedFriend.Name), MirMessageBoxButtons.YesNo);
                messageBox.YesButton.Click += (o1, e1) =>
                {
                    Network.Enqueue(new C.RemoveFriend { CharacterIndex = SelectedFriend.Index });
                    messageBox.Dispose();
                };
                messageBox.Show();
            };

            MemoButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2 + (bw + 4) * 1, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("备注", "Memo"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendMemo) };
            MemoButton.Click += (o, e) =>
            {
                if (SelectedFriend == null) return;
                GameScene.Scene.MemoDialog.Friend = SelectedFriend;
                GameScene.Scene.MemoDialog.Show();
            };

            EmailButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2 + (bw + 4) * 2, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("邮件", "Mail"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendMail) };
            EmailButton.Click += (o, e) =>
            {
                if (SelectedFriend == null) return;
                GameScene.Scene.MailComposeLetterDialog.ComposeMail(SelectedFriend.Name);
            };

            WhisperButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 2 + (bw + 4) * 3, f.Y + 1), Size = new Size(bw, 22), Text = UiKit.L("私聊", "PM"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendWhisper) };
            WhisperButton.Click += (o, e) =>
            {
                if (SelectedFriend == null) return;
                if (!SelectedFriend.Online)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PlayerNotOnline), ChatType.System);
                    return;
                }
                GameScene.Scene.ChatDialog.ChatTextBox.SetFocus();
                GameScene.Scene.ChatDialog.ChatTextBox.Text = "/" + SelectedFriend.Name + " ";
                GameScene.Scene.ChatDialog.ChatTextBox.Visible = true;
                GameScene.Scene.ChatDialog.ChatTextBox.TextBox.SelectionLength = 0;
                GameScene.Scene.ChatDialog.ChatTextBox.TextBox.SelectionStart = GameScene.Scene.ChatDialog.ChatTextBox.Text.Length;
            };

            var closeBtn = new MirSkinButton { Parent = this, Location = new Point(f.X + 2 + (bw + 4) * 4, f.Y + 1), Size = new Size(f.Width - 4 - (bw + 4) * 4, 22), Text = UiKit.L("关闭", "Close") };
            closeBtn.Click += (o, e) => Hide();
        }

        private void UpdateDisplay()
        {
            if (!Visible) return;

            if (_blockedTab != _tempBlockedTab)
            {
                _blockedTab = _tempBlockedTab;
                if (_tabBar != null) _tabBar.SelectedIndex = _blockedTab ? 1 : 0;
                Update();
                GameScene.Scene?.MemoDialog?.Hide();
                GameScene.Scene?.DisposeMemoLabel();
            }
        }

        public void Update(bool clearSelection = true)
        {
            GameScene.Scene?.GroupDialog?.RefreshSocialFriends();

            if (clearSelection)
                SelectedFriend = null;

            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i] != null) Rows[i].Dispose();
                Rows[i] = null;
            }

            List<ClientFriend> filteredFriends = _blockedTab
                ? Friends.Where(e => e.Blocked).ToList()
                : Friends.Where(e => !e.Blocked).ToList();

            int maxPage = filteredFriends.Count / Rows.Length + 1;
            if (maxPage < 1) maxPage = 1;

            PageNumberLabel.Text = (Page + 1) + " / " + maxPage;

            int maxIndex = filteredFriends.Count - 1;
            if (StartIndex > maxIndex) StartIndex = maxIndex;
            if (StartIndex < 0) StartIndex = 0;

            for (int i = 0; i < Rows.Length; i++)
            {
                if (i + StartIndex >= filteredFriends.Count) break;

                Rows[i] = new FriendRow
                {
                    Friend = filteredFriends[i + StartIndex],
                    Location = new Point(_listBox.Location.X + 6 + (i % 2) * ((_listBox.Size.Width - 16) / 2 + 4), _listBox.Location.Y + 6 + (i / 2) * 36),
                    Size = new Size((_listBox.Size.Width - 16) / 2, 32),
                    Parent = this,
                };
                Rows[i].Click += (o, e) =>
                {
                    FriendRow row = (FriendRow)o;
                    if (row.Friend != SelectedFriend)
                    {
                        SelectedFriend = row.Friend;
                        SelectedIndex = FindSelectedIndex();
                        UpdateRows();
                    }
                };

                if (SelectedFriend != null && SelectedIndex == i)
                    SelectedFriend = Rows[i].Friend;
            }
        }

        public void UpdateRows()
        {
            if (SelectedFriend == null)
            {
                if (Rows[0] == null) return;
                SelectedFriend = Rows[0].Friend;
            }

            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i] == null) continue;
                Rows[i].Selected = Rows[i].Friend == SelectedFriend;
                Rows[i].UpdateInterface();
            }
        }

        public int FindSelectedIndex()
        {
            int selectedIndex = 0;
            if (SelectedFriend != null)
            {
                for (int i = 0; i < Rows.Length; i++)
                    if (Rows[i] != null && SelectedFriend == Rows[i].Friend)
                        selectedIndex = i;
            }
            return selectedIndex;
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;
            GameScene.Scene?.MemoDialog?.Hide();
        }

        public override void Show()
        {
            // Unified Social Center merges Group + Friends into one 486x530 window
            if (GameScene.Scene?.GroupDialog != null)
            {
                GameScene.Scene.GroupDialog.ShowSocial(0);
                return;
            }
            if (Visible) return;
            Visible = true;
            UpdateDisplay();
            Network.Enqueue(new C.RefreshFriends());
        }
    }

    public sealed class FriendRow : MirControl
    {
        public ClientFriend Friend;
        public MirLabel NameLabel, OnlineLabel;

        public bool Selected = false;

        public FriendRow()
        {
            Sound = SoundList.ButtonA;
            Size = new Size(168, 32);
            BackColour = Color.Transparent;
            DrawControlTexture = false;

            BeforeDraw += FriendRow_BeforeDraw;

            NameLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(8, 3),
                Size = new Size(152, 16),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                OutLine = true,
                Parent = this,
                NotControl = true,
            };

            OnlineLabel = new MirLabel
            {
                AutoSize = false,
                Location = new Point(16, 17),
                Size = new Size(144, 13),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7F),
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                Parent = this,
                NotControl = true,
            };

            UpdateInterface();
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X, y = DisplayLocation.Y;
            UiKit.DrawNineSlice(UiKit.DefaultTheme, Selected ? "input_focus" : "inset", x, y, Size.Width, Size.Height);
            if (Selected)
                DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(62, 168, 124, 46));
            else if (MouseControl == this)
                DXManager.FillRect(new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)), Color.FromArgb(34, 152, 118, 56));
            base.DrawControl();
        }

        void FriendRow_BeforeDraw(object sender, EventArgs e)
        {
            UpdateInterface();
        }

        public void UpdateInterface()
        {
            if (Friend == null) return;

            NameLabel.Text = (Friend.Online ? "● " : "○ ") + Friend.Name;
            NameLabel.ForeColour = Friend.Online ? Color.FromArgb(148, 232, 164) : Color.FromArgb(156, 160, 170);
            OnlineLabel.Text = string.IsNullOrWhiteSpace(Friend.Memo)
                ? (Friend.Online ? UiKit.L("在线", "Online") : UiKit.L("离线", "Offline"))
                : Friend.Memo;
        }

        protected override void OnMouseEnter()
        {
            if (Friend == null || string.IsNullOrEmpty(Friend.Memo)) return;
            base.OnMouseEnter();
            GameScene.Scene?.CreateMemoLabel(Friend);
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            GameScene.Scene?.DisposeMemoLabel();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Friend = null;
            NameLabel = null;
            Selected = false;
        }
    }

    public sealed class MemoDialog : MirWindowFrame
    {
        public MirTextBox MemoTextBox;
        public MirSkinButton CloseButton, OKButton, CancelButton;

        public ClientFriend Friend;

        public MemoDialog()
        {
            const int w = 248, h = 198;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("好友备注", "Friend Memo");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, c.Height - 8), NotControl = true };
            MemoTextBox = new MirTextBox
            {
                BackColour = Color.Transparent,
                ForeColour = UiKit.WarmBodyColour,
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F),
                Location = new Point(c.X + 10, c.Y + 10),
                Size = new Size(c.Width - 20, c.Height - 20),
            };
            MemoTextBox.MultiLine();

            OKButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(w / 2 - 96, f.Y + 1), Size = new Size(90, 22), Text = UiKit.L("保 存", "Save") };
            OKButton.Click += (o, e) =>
            {
                if (Friend != null)
                    Network.Enqueue(new C.AddMemo { CharacterIndex = Friend.Index, Memo = MemoTextBox.Text });
                Hide();
            };

            CancelButton = new MirSkinButton { Parent = this, Location = new Point(w / 2 + 6, f.Y + 1), Size = new Size(90, 22), Text = UiKit.L("取 消", "Cancel") };
            CancelButton.Click += (o, e) => Hide();
        }

        public override void Show()
        {
            if (Visible) return;
            Visible = true;
            if (Friend == null)
            {
                Hide();
                return;
            }
            MemoTextBox.Text = Friend.Memo;
            MemoTextBox.SetFocus();
        }
    }
}
