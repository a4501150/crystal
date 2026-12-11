using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using Font = System.Drawing.Font;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// Unified Social Center (<c>486x530</c> <see cref="MirWindowFrame"/> matching
    /// <c>BuildSocialDialogBlueprint</c> 1:1): Party roster with live HP/MP bars and
    /// preferences at the top; Friends, Mentor/Lover, and Blacklist with quick-add and
    /// inline Party/Whisper actions below.
    /// </summary>
    public sealed class GroupDialog : MirWindowFrame
    {
        public static bool AllowGroup;
        public static bool LeaderLootMode;
        public static List<string> GroupList = new List<string>();
        public static Dictionary<string, string> GroupMembersMap = new Dictionary<string, string>();

        public MirImageControl TitleLabel;
        public MirSkinButton SwitchButton, CloseButton, AddButton, DelButton;
        public MirLabel[] GroupMembers;

        private readonly MirSectionHeader _partyHeader;
        private readonly MirHighlightCard[] _partyRows = new MirHighlightCard[3];
        private readonly MirLabel[] _partyNames = new MirLabel[3];
        private readonly MirLabel[] _partyMetas = new MirLabel[3];
        private readonly MirSkinProgressBar[] _partyHp = new MirSkinProgressBar[3];
        private readonly MirSkinProgressBar[] _partyMp = new MirSkinProgressBar[3];
        private readonly MirSkinButton[] _partyActionBtns = new MirSkinButton[3];
        private readonly MirSkinCheckBox _allowGroupCheck;
        private readonly MirSkinCheckBox _leaderLootCheck;

        private readonly MirSkinTabBar _socialTabs;
        private readonly MirSkinInput _quickAddInput;
        private readonly MirSkinButton _quickAddBtn;
        private readonly MirInsetBox _frBox;
        private readonly MirSkinScrollBar _friendScroll;
        private readonly MirHighlightCard[] _friendRows = new MirHighlightCard[4];
        private readonly MirLabel[] _friendNames = new MirLabel[4];
        private readonly MirLabel[] _friendNotes = new MirLabel[4];
        private readonly MirSkinButton[] _friendPartyBtns = new MirSkinButton[4];
        private readonly MirSkinButton[] _friendPmBtns = new MirSkinButton[4];
        private readonly string[] _friendRowTargetNames = new string[4];
        private readonly MirLabel _mentorEmptyLabel;
        private readonly MirSkinButton _openMentorBtn;
        private readonly MirSkinButton _openLoverBtn;

        private int _socialTab; // 0 = Friends, 1 = Mentor/Lover, 2 = Blacklist
        private int _friendScrollOffset;
        private int _selectedFriendIdx;
        private bool _previewMode;
        private bool _syncingCheck;

        public GroupDialog()
        {
            const int w = 486, h = 530;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Visible = false;
            Title = UiKit.L("社交中心 · 组队与好友", "Social · Party & Friends");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            SwitchButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            // Keep legacy GroupMembers array populated with raw member names for BigMapDialog radar
            GroupMembers = new MirLabel[Globals.MaxGroup];
            for (int i = 0; i < GroupMembers.Length; i++)
                GroupMembers[i] = new MirLabel { Parent = this, Visible = false, NotControl = true };

            // Top Half: Active Party Roster with Live HP/MP Bars (1:1 BuildSocialDialogBlueprint)
            _partyHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L($"当前队伍 (0 / {Globals.MaxGroup})", $"Party (0 / {Globals.MaxGroup})"),
            };

            var partyBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 30),
                Size = new Size(c.Width - 8, 156),
                NotControl = true,
            };

            for (int i = 0; i < _partyRows.Length; i++)
            {
                int rowIdx = i;
                var row = new MirHighlightCard
                {
                    Parent = partyBox,
                    Location = new Point(6, 6 + i * 40),
                    Size = new Size(partyBox.Size.Width - 12, 36),
                    Selected = i == 0,
                    Visible = i == 0,
                };
                _partyNames[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(8, 3), Size = new Size(160, 16),
                    Font = new Font(Settings.FontName, 8F, i == 0 ? FontStyle.Bold : FontStyle.Regular),
                    ForeColour = i == 0 ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240),
                    OutLine = true, NotControl = true,
                };
                _partyMetas[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(8, 19), Size = new Size(172, 14),
                    Font = new Font(Settings.FontName, 7F),
                    ForeColour = Color.FromArgb(174, 180, 192),
                    OutLine = true, NotControl = true,
                };
                _partyHp[i] = new MirSkinProgressBar
                {
                    Parent = row, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Hp,
                    Location = new Point(186, 8), Size = new Size(168, 9), Ratio = 1f,
                };
                _partyMp[i] = new MirSkinProgressBar
                {
                    Parent = row, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Mp,
                    Location = new Point(186, 21), Size = new Size(168, 8), Ratio = 1f,
                };
                var actBtn = new MirSkinButton
                {
                    Parent = row, Variant = MirButtonVariant.Slim,
                    Location = new Point(row.Size.Width - 58, 9), Size = new Size(50, 18),
                    Text = i == 0 ? UiKit.L("队长", "Lead") : UiKit.L("私聊", "PM"),
                };
                actBtn.Click += (o, e) =>
                {
                    if (_previewMode || rowIdx >= GroupList.Count) return;
                    string target = GroupList[rowIdx];
                    if (string.IsNullOrEmpty(target) || target == MapObject.User?.Name) return;
                    StartWhisper(target);
                };
                _partyActionBtns[i] = actBtn;
                _partyRows[i] = row;
            }

            _allowGroupCheck = new MirSkinCheckBox
            {
                Parent = partyBox,
                Location = new Point(10, 131),
                Size = new Size(150, 18),
                Text = UiKit.L("允许自由组队", "Allow Party"),
                Checked = AllowGroup,
            };
            _allowGroupCheck.CheckedChanged += (o, e) =>
            {
                if (_previewMode || _syncingCheck) return;
                Network.Enqueue(new C.SwitchGroup { AllowGroup = _allowGroupCheck.Checked });
            };

            _leaderLootCheck = new MirSkinCheckBox
            {
                Parent = partyBox,
                Location = new Point(176, 131),
                Size = new Size(180, 18),
                Text = UiKit.L("经验与掉落队长分配", "Leader Loot Distribution"),
                Checked = LeaderLootMode,
            };
            _leaderLootCheck.CheckedChanged += (o, e) =>
            {
                if (_previewMode) return;
                LeaderLootMode = _leaderLootCheck.Checked;
            };

            // Bottom Half: Friends, Mentor/Lover & Blacklist (1:1 BuildSocialDialogBlueprint)
            int fy = c.Y + 194;
            _socialTabs = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, fy),
                Size = new Size(c.Width - 8, 22),
            };
            _socialTabs.SetTabs(
                UiKit.L("好友列表 (0/0)", "Friends (0/0)"),
                UiKit.L("师徒情缘", "Mentor & Lover"),
                UiKit.L("黑名单 (0)", "Blacklist (0)"));
            _socialTabs.SelectedIndex = 0;
            _socialTabs.SelectedChanged += (o, idx) =>
            {
                if (_previewMode) return;
                _socialTab = idx;
                _friendScrollOffset = 0;
                RefreshSocialFriends();
            };

            _quickAddInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 4, fy + 28),
                Size = new Size(c.Width - 96, 24),
                Placeholder = UiKit.L("输入玩家名称添加好友或邀请组队...", "Enter player name to add or invite..."),
                MaxLength = 20,
            };

            _quickAddBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(c.Right - 88, fy + 28),
                Size = new Size(84, 24),
                Text = UiKit.L("+ 添加", "+ Add"),
            };
            _quickAddBtn.Click += (o, e) =>
            {
                if (_previewMode) return;
                string typed = (_quickAddInput.Text ?? string.Empty).Trim();
                bool blocked = _socialTab == 2;
                if (!string.IsNullOrEmpty(typed))
                {
                    Network.Enqueue(new C.AddFriend { Name = typed, Blocked = blocked });
                    _quickAddInput.Text = string.Empty;
                    return;
                }
                string msg = blocked
                    ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendEnterBlockName)
                    : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.FriendEnterAddName);
                MirInputBox box = new MirInputBox(msg);
                box.OKButton.Click += (o1, e1) =>
                {
                    Network.Enqueue(new C.AddFriend { Name = box.InputTextBox.Text, Blocked = blocked });
                    box.Dispose();
                };
                box.Show();
            };

            _frBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, fy + 58),
                Size = new Size(c.Width - 22, 162),
                NotControl = true,
            };
            _friendScroll = new MirSkinScrollBar
            {
                Parent = this,
                Location = new Point(c.Right - 16, fy + 58),
                Size = new Size(12, 162),
                Maximum = 0,
                Value = 0,
            };
            _friendScroll.ValueChanged += (o, val) =>
            {
                if (_previewMode) return;
                _friendScrollOffset = val;
                RefreshSocialFriends();
            };

            for (int i = 0; i < _friendRows.Length; i++)
            {
                int rowIdx = i;
                var row = new MirHighlightCard
                {
                    Parent = _frBox,
                    Location = new Point(6, 6 + i * 37),
                    Size = new Size(_frBox.Size.Width - 12, 34),
                    Visible = false,
                };
                row.Click += (o, e) =>
                {
                    _selectedFriendIdx = _friendScrollOffset + rowIdx;
                    RefreshSocialFriends();
                };
                _friendNames[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(8, 7), Size = new Size(118, 18),
                    Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                    OutLine = true, NotControl = true,
                };
                _friendNotes[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(128, 8), Size = new Size(176, 17),
                    Font = new Font(Settings.FontName, 7.2F),
                    ForeColour = Color.FromArgb(196, 200, 210),
                    OutLine = true, NotControl = true,
                };
                var pBtn = new MirSkinButton
                {
                    Parent = row, Variant = MirButtonVariant.Slim,
                    Location = new Point(row.Size.Width - 96, 8), Size = new Size(42, 18),
                    Text = UiKit.L("组队", "Grp"),
                };
                pBtn.Click += (o, e) =>
                {
                    if (!_previewMode && !string.IsNullOrEmpty(_friendRowTargetNames[rowIdx]))
                        AddMember(_friendRowTargetNames[rowIdx]);
                };
                var pmBtn = new MirSkinButton
                {
                    Parent = row, Variant = MirButtonVariant.Slim,
                    Location = new Point(row.Size.Width - 50, 8), Size = new Size(42, 18),
                    Text = UiKit.L("私聊", "PM"),
                };
                pmBtn.Click += (o, e) =>
                {
                    if (!_previewMode && !string.IsNullOrEmpty(_friendRowTargetNames[rowIdx]))
                        StartWhisper(_friendRowTargetNames[rowIdx]);
                };
                _friendPartyBtns[i] = pBtn;
                _friendPmBtns[i] = pmBtn;
                _friendRows[i] = row;
            }

            _mentorEmptyLabel = new MirLabel
            {
                Parent = _frBox, AutoSize = false, Location = new Point(16, 18), Size = new Size(_frBox.Size.Width - 32, 56),
                DrawFormat = TextFormatFlags.WordBreak, Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.WarmBodyColour,
                OutLine = true, NotControl = true, Visible = false,
                Text = UiKit.L("在此查看师徒传承与婚姻情缘关系，点击下方按钮进入对应界面。", "View your Mentor and Marriage panels using the buttons below."),
            };
            _openMentorBtn = new MirSkinButton
            {
                Parent = _frBox, Location = new Point(16, 86), Size = new Size(132, 26),
                Text = UiKit.L("打开师徒系统", "Open Mentor"), Visible = false,
            };
            _openMentorBtn.Click += (o, e) => GameScene.Scene?.MentorDialog?.Show();

            _openLoverBtn = new MirSkinButton
            {
                Parent = _frBox, Location = new Point(160, 86), Size = new Size(132, 26),
                Text = UiKit.L("打开情缘伴侣", "Open Lover"), Visible = false,
            };
            _openLoverBtn.Click += (o, e) => GameScene.Scene?.RelationshipDialog?.Show();

            // Footer (1:1 BuildSocialDialogBlueprint)
            AddButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 4, f.Y + 1),
                Size = new Size(96, 22),
                Text = UiKit.L("邀请组队", "Invite Party"),
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupAdd),
            };
            AddButton.Click += (o, e) =>
            {
                if (_previewMode) return;
                string typed = (_quickAddInput.Text ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(typed))
                {
                    AddMember(typed);
                    _quickAddInput.Text = string.Empty;
                }
                else
                {
                    AddMember();
                }
            };

            DelButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Accent,
                Location = new Point(f.X + 106, f.Y + 1),
                Size = new Size(96, 22),
                Text = UiKit.L("退出队伍", "Leave Party"),
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupRemove),
            };
            DelButton.Click += (o, e) =>
            {
                if (_previewMode) return;
                if (GroupList.Count > 0 && MapObject.User != null)
                {
                    if (GroupList[0] == MapObject.User.Name && GroupList.Count > 1)
                        DelMember();
                    else
                        Network.Enqueue(new C.DelMember { Name = MapObject.User.Name });
                }
            };

            var closeBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.Right - 86, f.Y + 1),
                Size = new Size(82, 22),
                Text = UiKit.L("关 闭", "Close"),
            };
            closeBtn.Click += (o, e) => Hide();

            BeforeDraw += GroupPanel_BeforeDraw;
            GroupList.Clear();
        }

        private static void StartWhisper(string playerName)
        {
            var chat = GameScene.Scene?.ChatDialog;
            if (chat == null || string.IsNullOrEmpty(playerName)) return;
            chat.Visible = true;
            chat.ChatTextBox.SetFocus();
            chat.ChatTextBox.Text = "/" + playerName + " ";
            chat.ChatTextBox.TextBox.SelectionLength = 0;
            chat.ChatTextBox.TextBox.SelectionStart = chat.ChatTextBox.Text.Length;
        }

        public void ShowSocial(int tab = 0)
        {
            _socialTab = Math.Clamp(tab, 0, 2);
            _socialTabs.SelectedIndex = _socialTab;
            Visible = true;
            Network.Enqueue(new C.RefreshFriends());
            RefreshSocialFriends();
        }

        public override void Show()
        {
            if (!Visible)
            {
                Visible = true;
                if (!_previewMode)
                    Network.Enqueue(new C.RefreshFriends());
                RefreshSocialFriends();
            }
        }

        public void ApplyPreviewData(
            (string Name, string Meta, float Hp, float Mp, bool Leader)[] party,
            (string Name, string Note, bool Online, bool Selected)[] friends,
            int totalFriends = 12, int blacklistCount = 1)
        {
            _previewMode = true;
            Visible = true;

            string leaderName = party.Length > 0 ? party[0].Name.Replace("★", "").Trim() : "";
            _partyHeader.Text = $"当前队伍 ({party.Length} / {Globals.MaxGroup})  ·  队长：{leaderName}";

            for (int i = 0; i < _partyRows.Length; i++)
            {
                if (i >= party.Length)
                {
                    _partyRows[i].Visible = false;
                    continue;
                }
                var p = party[i];
                _partyRows[i].Visible = true;
                _partyRows[i].Selected = p.Leader;
                _partyNames[i].Text = p.Name;
                _partyNames[i].ForeColour = p.Leader ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240);
                _partyMetas[i].Text = p.Meta;
                _partyHp[i].Ratio = p.Hp;
                _partyMp[i].Ratio = p.Mp;
                _partyActionBtns[i].Text = p.Leader ? "队长" : "私聊";
            }

            _syncingCheck = true;
            _allowGroupCheck.Checked = true;
            _leaderLootCheck.Checked = false;
            _syncingCheck = false;

            int onlineCount = friends.Count(f => f.Online);
            _socialTabs.SetTabText(0, $"好友列表 ({onlineCount}/{totalFriends})");
            _socialTabs.SetTabText(2, $"黑名单 ({blacklistCount})");
            _socialTabs.SelectedIndex = 0;
            _friendScroll.Maximum = 10;
            _friendScroll.Value = 0;

            _mentorEmptyLabel.Visible = false;
            _openMentorBtn.Visible = false;
            _openLoverBtn.Visible = false;

            for (int i = 0; i < _friendRows.Length; i++)
            {
                if (i >= friends.Length)
                {
                    _friendRows[i].Visible = false;
                    continue;
                }
                var fr = friends[i];
                _friendRows[i].Visible = true;
                _friendRows[i].Selected = fr.Selected;
                _friendNames[i].Text = (fr.Online ? "● " : "○ ") + fr.Name;
                _friendNames[i].ForeColour = fr.Online ? Color.FromArgb(148, 232, 164) : Color.FromArgb(152, 156, 166);
                _friendNotes[i].Text = fr.Note;
            }
        }

        public void RefreshSocialFriends()
        {
            if (_previewMode) return;

            var all = GameScene.Scene?.FriendDialog?.Friends ?? new List<ClientFriend>();
            var normal = all.Where(f => !f.Blocked).ToList();
            var blocked = all.Where(f => f.Blocked).ToList();
            int online = normal.Count(f => f.Online);

            _socialTabs.SetTabText(0, UiKit.L($"好友列表 ({online}/{normal.Count})", $"Friends ({online}/{normal.Count})"));
            _socialTabs.SetTabText(2, UiKit.L($"黑名单 ({blocked.Count})", $"Blocked ({blocked.Count})"));

            bool isMentorTab = _socialTab == 1;
            _mentorEmptyLabel.Visible = isMentorTab;
            _openMentorBtn.Visible = isMentorTab;
            _openLoverBtn.Visible = isMentorTab;

            if (isMentorTab)
            {
                for (int i = 0; i < _friendRows.Length; i++) _friendRows[i].Visible = false;
                _friendScroll.Maximum = 0;
                _friendScroll.Value = 0;
                return;
            }

            var list = _socialTab == 2 ? blocked : normal;
            int maxScroll = Math.Max(0, list.Count - _friendRows.Length);
            _friendScrollOffset = Math.Clamp(_friendScrollOffset, 0, maxScroll);
            _friendScroll.Maximum = maxScroll;
            if (_friendScroll.Value != _friendScrollOffset) _friendScroll.Value = _friendScrollOffset;

            for (int i = 0; i < _friendRows.Length; i++)
            {
                int idx = i + _friendScrollOffset;
                if (idx >= list.Count)
                {
                    _friendRows[i].Visible = false;
                    _friendRowTargetNames[i] = null;
                    continue;
                }
                var fr = list[idx];
                _friendRowTargetNames[i] = fr.Name;
                _friendRows[i].Visible = true;
                _friendRows[i].Selected = idx == _selectedFriendIdx;
                _friendNames[i].Text = (fr.Online ? "● " : "○ ") + fr.Name;
                _friendNames[i].ForeColour = fr.Online ? Color.FromArgb(148, 232, 164) : Color.FromArgb(152, 156, 166);
                _friendNotes[i].Text = string.IsNullOrWhiteSpace(fr.Memo)
                    ? (fr.Online ? UiKit.L("在线", "Online") : UiKit.L("离线", "Offline"))
                    : fr.Memo;
                _friendPartyBtns[i].Visible = !fr.Blocked;
                _friendPmBtns[i].Visible = !fr.Blocked;
            }
        }

        private void GroupPanel_BeforeDraw(object sender, EventArgs e)
        {
            if (_previewMode) return;

            string leaderStr = GroupList.Count > 0 ? $"  ·  {UiKit.L("队长", "Lead")}：{GroupList[0]}" : string.Empty;
            _partyHeader.Text = UiKit.L($"当前队伍 ({GroupList.Count} / {Globals.MaxGroup}){leaderStr}", $"Party ({GroupList.Count} / {Globals.MaxGroup}){leaderStr}");

            _syncingCheck = true;
            if (_allowGroupCheck.Checked != AllowGroup) _allowGroupCheck.Checked = AllowGroup;
            _syncingCheck = false;

            for (int i = 0; i < GroupMembers.Length; i++)
                GroupMembers[i].Text = i < GroupList.Count ? GroupList[i] : string.Empty;

            if (GroupList.Count == 0)
            {
                _partyRows[0].Visible = true;
                _partyRows[0].Selected = false;
                _partyRows[0].Empty = true;
                _partyNames[0].Text = UiKit.L("尚未加入队伍", "Not in a party");
                _partyNames[0].ForeColour = UiKit.MutedLabelColour;
                _partyMetas[0].Text = UiKit.L("点击下方「邀请组队」或右键玩家组队", "Click Invite Party below to form a group");
                _partyHp[0].Visible = false;
                _partyMp[0].Visible = false;
                _partyActionBtns[0].Visible = false;
                for (int i = 1; i < _partyRows.Length; i++) _partyRows[i].Visible = false;
            }
            else
            {
                for (int i = 0; i < _partyRows.Length; i++)
                {
                    if (i >= GroupList.Count)
                    {
                        _partyRows[i].Visible = false;
                        continue;
                    }
                    string name = GroupList[i];
                    bool isLeader = i == 0;
                    _partyRows[i].Visible = true;
                    _partyRows[i].Empty = false;
                    _partyRows[i].Selected = isLeader;
                    _partyNames[i].Text = isLeader ? "★ " + name : "  " + name;
                    _partyNames[i].ForeColour = isLeader ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240);

                    string mapName = GroupMembersMap.TryGetValue(name, out var m) ? m : GameScene.Scene?.MapControl?.Title ?? "";
                    float hpRatio = 1f, mpRatio = 1f;
                    if (MapObject.User != null && name == MapObject.User.Name)
                    {
                        hpRatio = Math.Clamp(MapObject.User.HP / (float)Math.Max(1, MapObject.User.Stats[Stat.HP]), 0f, 1f);
                        mpRatio = Math.Clamp(MapObject.User.MP / (float)Math.Max(1, MapObject.User.Stats[Stat.MP]), 0f, 1f);
                        _partyMetas[i].Text = $"Lv.{MapObject.User.Level} {MapObject.User.Class.ToLocalizedString()} · {mapName}";
                    }
                    else
                    {
                        var found = MapControl.Objects.Values.OfType<PlayerObject>().FirstOrDefault(o => o.Name == name);
                        if (found != null)
                            hpRatio = Math.Clamp(found.PercentHealth / 100f, 0f, 1f);
                        _partyMetas[i].Text = string.IsNullOrEmpty(mapName) ? UiKit.L("队友", "Member") : mapName;
                    }

                    _partyHp[i].Visible = true;
                    _partyMp[i].Visible = true;
                    _partyHp[i].Ratio = hpRatio;
                    _partyMp[i].Ratio = mpRatio;
                    _partyActionBtns[i].Visible = true;
                    _partyActionBtns[i].Text = isLeader ? UiKit.L("队长", "Lead") : UiKit.L("私聊", "PM");
                }
            }

            DelButton.Text = GroupList.Count > 0 && GroupList[0] == MapObject.User?.Name && GroupList.Count > 1
                ? UiKit.L("踢出/退队", "Kick / Leave")
                : UiKit.L("退出队伍", "Leave Party");
        }

        public void AddMember(string name)
        {
            if (GroupList.Count >= Globals.MaxGroup)
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupHasMaxMembers), ChatType.System);
                return;
            }
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User?.Name)
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotGroupLeader), ChatType.System);
                return;
            }

            Network.Enqueue(new C.AddMember { Name = name });
        }

        private void AddMember()
        {
            if (GroupList.Count >= Globals.MaxGroup)
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupHasMaxMembers), ChatType.System);
                return;
            }
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User?.Name)
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotGroupLeader), ChatType.System);
                return;
            }

            MirInputBox inputBox = new MirInputBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupAddEnterName));
            inputBox.OKButton.Click += (o, e) =>
            {
                Network.Enqueue(new C.AddMember { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }

        private void DelMember()
        {
            if (GroupList.Count > 0 && GroupList[0] != MapObject.User?.Name)
            {
                GameScene.Scene?.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotGroupLeader), ChatType.System);
                return;
            }

            MirInputBox inputBox = new MirInputBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GroupRemoveEnterName));
            inputBox.OKButton.Click += (o, e) =>
            {
                Network.Enqueue(new C.DelMember { Name = inputBox.InputTextBox.Text });
                inputBox.Dispose();
            };
            inputBox.Show();
        }
    }
}
