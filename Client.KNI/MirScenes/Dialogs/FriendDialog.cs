using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class FriendDialog : MirImageControl
    {
        public MirImageControl TitleLabel, FriendLabel, BlacklistLabel;
        public MirLabel PageNumberLabel;
        public MirButton CloseButton, PreviousButton, NextButton;
        public MirButton AddButton, RemoveButton, MemoButton, EmailButton, WhisperButton;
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
            Movable = true;
            Sort = true;
            Visible = false;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("好友与黑名单", "Friends & Blacklist"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            FriendLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            BlacklistLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(UiKitSkin.L("好友列表", "Friends"), UiKitSkin.L("黑名单", "Blacklist"));
            _tabBar.SelectedChanged += (o, idx) =>
            {
                _tempBlockedTab = idx == 1;
                UpdateDisplay();
            };

            // Inline quick-add bar (matching BuildSocialDialogBlueprint)
            _quickAddInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 32),
                Size = new Size(c.Width - 96, 24),
                Placeholder = UiKitSkin.L("输入玩家名称添加好友...", "Enter player name..."),
                MaxLength = 20,
            };

            AddButton = UiKitSkin.CreateButton(this, new Point(c.Right - 88, c.Y + 32), new Size(84, 24), UiKitSkin.L("+ 添加", "+ Add"), MirButtonVariant.Standard, () =>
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
            });
            AddButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AddFriend);

            _listBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 62), Size = new Size(c.Width - 8, 232), NotControl = true };

            int pagerY = c.Y + 298;
            PreviousButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 74, pagerY), new Size(34, 20), "◀", MirButtonVariant.Slim, () =>
            {
                Page--;
                if (Page < 0) Page = 0;
                StartIndex = Rows.Length * Page;
                Update();
            });

            PageNumberLabel = new MirLabel
            {
                Text = "1 / 1",
                Parent = this,
                Size = new Size(72, 18),
                Location = new Point(w / 2 - 36, pagerY + 1),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                NotControl = true,
            };

            NextButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 40, pagerY), new Size(34, 20), "▶", MirButtonVariant.Slim, () =>
            {
                Page++;
                if (Page > Friends.Count() / Rows.Length) Page = Friends.Count() / Rows.Length;
                StartIndex = Rows.Length * Page;
                Update();
            });

            int bw = (f.Width - 20) / 5;
            RemoveButton = UiKitSkin.CreateButton(this, new Point(f.X + 2, f.Y + 1), new Size(bw, 22), UiKitSkin.L("删除", "Del"), MirButtonVariant.Slim, () =>
            {
                if (SelectedFriend == null) return;
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmRemoveItem, SelectedFriend.Name), MirMessageBoxButtons.YesNo);
                messageBox.YesButton.Click += (o1, e1) =>
                {
                    Network.Enqueue(new C.RemoveFriend { CharacterIndex = SelectedFriend.Index });
                    messageBox.Dispose();
                };
                messageBox.Show();
            });
            RemoveButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RemoveFriend);

            MemoButton = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 1, f.Y + 1), new Size(bw, 22), UiKitSkin.L("备注", "Memo"), MirButtonVariant.Slim, () =>
            {
                if (SelectedFriend == null) return;
                GameScene.Scene.MemoDialog.Friend = SelectedFriend;
                GameScene.Scene.MemoDialog.Show();
            });
            MemoButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendMemo);

            EmailButton = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 2, f.Y + 1), new Size(bw, 22), UiKitSkin.L("邮件", "Mail"), MirButtonVariant.Slim, () =>
            {
                if (SelectedFriend == null) return;
                GameScene.Scene.MailComposeLetterDialog.ComposeMail(SelectedFriend.Name);
            });
            EmailButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendMail);

            WhisperButton = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 3, f.Y + 1), new Size(bw, 22), UiKitSkin.L("私聊", "PM"), MirButtonVariant.Slim, () =>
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
            });
            WhisperButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendWhisper);

            _ = UiKitSkin.CreateButton(this, new Point(f.X + 2 + (bw + 4) * 4, f.Y + 1), new Size(f.Width - 4 - (bw + 4) * 4, 22), UiKitSkin.L("关闭", "Close"), MirButtonVariant.Standard, Hide);
        }

        private void UpdateDisplay()
        {
            if (!Visible) return;

            if (_blockedTab != _tempBlockedTab)
            {
                _blockedTab = _tempBlockedTab;
                if (_tabBar != null) _tabBar.SelectedIndex = _blockedTab ? 1 : 0;
                Update();
                GameScene.Scene.MemoDialog.Hide();
                GameScene.Scene.DisposeMemoLabel();
            }
        }

        public void Update(bool clearSelection = true)
        {
            if (clearSelection)
                SelectedFriend = null;

            for (int i = 0; i < Rows.Length; i++)
            {
                if (Rows[i] != null) Rows[i].Dispose();

                Rows[i] = null;
            }

            List<ClientFriend> filteredFriends = new List<ClientFriend>();

            if (_blockedTab)
                filteredFriends = Friends.Where(e => e.Blocked).ToList();
            else
                filteredFriends = Friends.Where(e => !e.Blocked).ToList();

            int maxPage = filteredFriends.Count / Rows.Length + 1;
            if (maxPage < 1) maxPage = 1;

            PageNumberLabel.Text = (Page + 1) + " / " + maxPage;

            int maxIndex = filteredFriends.Count - 1;

            if (StartIndex > maxIndex) StartIndex = maxIndex;
            if (StartIndex < 0) StartIndex = 0;

            for (int i = 0; i < Rows.Length; i++)
            {
                if (i + StartIndex >= filteredFriends.Count) break;

                if (Rows[i] != null)
                    Rows[i].Dispose();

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

                if (SelectedFriend != null)
                {
                    if (SelectedIndex == i)
                    {
                        SelectedFriend = Rows[i].Friend;
                    }
                }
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

                Rows[i].Selected = false;

                if (Rows[i].Friend == SelectedFriend)
                {
                    Rows[i].Selected = true;
                }

                Rows[i].UpdateInterface();
            }
        }

        public int FindSelectedIndex()
        {
            int selectedIndex = 0;
            if (SelectedFriend != null)
            {
                for (int i = 0; i < Rows.Length; i++)
                {
                    if (Rows[i] == null || SelectedFriend != Rows[i].Friend) continue;

                    selectedIndex = i;
                }
            }

            return selectedIndex;
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;

            GameScene.Scene.MemoDialog.Hide();
        }
        public override void Show()
        {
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
                ForeColour = UiKitSkin.MutedLabelColour,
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
                ? (Friend.Online ? UiKitSkin.L("在线", "Online") : UiKitSkin.L("离线", "Offline"))
                : Friend.Memo;
        }


        protected override void OnMouseEnter()
        {
            if (Friend == null || Friend.Memo.Length < 1) return;

            base.OnMouseEnter();
            GameScene.Scene.CreateMemoLabel(Friend);
        }
        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            GameScene.Scene.DisposeMemoLabel();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            Friend = null;
            NameLabel = null;

            Selected = false;
        }
    }
    public sealed class MemoDialog : MirImageControl
    {
        //public MirImageControl TitleLabel;
        public MirTextBox MemoTextBox;
        public MirButton CloseButton, OKButton, CancelButton;

        public ClientFriend Friend;

        public MemoDialog()
        {
            const int w = 248, h = 198;
            Movable = true;
            Sort = true;
            Visible = false;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("好友备注", "Friend Memo"), out _, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 8, c.Height - 8), NotControl = true };
            MemoTextBox = new MirTextBox
            {
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F),
                Location = new Point(c.X + 10, c.Y + 10),
                Size = new Size(c.Width - 20, c.Height - 20),
            };
            MemoTextBox.MultiLine();

            OKButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 96, f.Y + 1), new Size(90, 22), UiKitSkin.L("保 存", "Save"), MirButtonVariant.Accent, () =>
            {
                if (Friend != null)
                    Network.Enqueue(new C.AddMemo { CharacterIndex = Friend.Index, Memo = MemoTextBox.Text });
                Hide();
            });

            CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 6, f.Y + 1), new Size(90, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Hide);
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
            MemoTextBox.TextBox.SelectionLength = 0;
            MemoTextBox.TextBox.SelectionStart = MemoTextBox.Text.Length;
        }
    }
}
