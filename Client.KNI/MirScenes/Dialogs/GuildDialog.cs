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
    /// Guild Management window (<c>486x530</c> <see cref="MirWindowFrame"/> matching
    /// <c>BuildGuildDialogBlueprint</c> 1:1): 5-tab bar (Overview / Members / Storage /
    /// Diplomacy &amp; Ranks / Castle &amp; Buffs), persistent guild summary banner, 7-row
    /// highlight-card member roster, working storage grid, rank permissions, and buffs.
    /// </summary>
    public sealed class GuildDialog : MirWindowFrame
    {
        public MirLabel GuildName;
        public MirSkinButton CloseButton;

        public MirSkinButton NoticeButton, MembersButton, StorageButton, RankButton, BuffButton, StatusButton;
        public MirControl NoticePage, MembersPage, StoragePage, RankPage, BuffPage, StatusPage;
        public MirControl StoragePageBase, MembersPageBase, StatusPageBase;
        public MirImageControl TitleLabel;

        public GuildBuffButton[] Buffs;
        private bool RequestedList = false;
        public List<GuildBuffInfo> GuildBuffInfos = new List<GuildBuffInfo>();
        public List<GuildBuff> EnabledBuffs = new List<GuildBuff>();
        public int StartIndex = 0;
        private long LastRequest = 0;
        public string ActiveStats = "";

        public byte Level;
        public long Experience;
        public long MaxExperience;
        public uint Gold;
        public byte SparePoints;
        public int MemberCount;
        public int MaxMembers;
        public bool Voting;
        public byte ItemCount;
        public byte BuffCount;
        public static int MyRankId;
        public static GuildRankOptions MyOptions;
        public List<GuildRank> Ranks = new List<GuildRank>();
        public bool MembersChanged = true;
        public long LastMemberRequest = 0;
        public long LastGuildMsg = 0;
        public long LastRankNameChange = 0;
        public GuildRankOptions GetMyOptions() => MyOptions;

        public bool NoticeChanged = true;
        public long LastNoticeRequest = 0;
        public int NoticeScrollIndex = 0;
        public MirSkinButton NoticeUpButton, NoticeDownButton, NoticePositionBar, NoticeEditButton, NoticeSaveButton;
        public MirTextBox Notice;

        public int MemberScrollIndex = 0, MembersShowCount = 0;
        public MirSkinButton MembersUpButton, MembersDownButton, MembersPositionBar;
        public MirLabel MembersHeaderRank, MembersHeaderName, MembersHeaderStatus, MembersShowOffline;
        public MirSkinButton MembersShowOfflineButton;
        public MirImageControl MembersShowOfflineStatus;
        public MirDropDownBox[] MembersRanks;
        public MirLabel[] MembersName, MembersStatus;
        public MirSkinButton[] MembersDelete;
        public int MemberPageRows = 7;
        public bool MembersShowOfflinesetting = true;

        public MirLabel StatusLevelLabel, StatusHeaders, StatusGuildName, StatusLevel, StatusMembers, StatusExpLabel, RecruitMemberLabel;
        public MirImageControl StatusExpBar;
        public MirTextBox MembersRecruitName;
        public MirSkinButton RecruitMemberButton;

        public MirLabel StorageGoldText;
        public MirSkinButton StorageGoldAdd, StorageGoldRemove, StorageGoldIcon;
        public MirItemCell[] StorageGrid;
        public MirSkinButton StorageUpButton, StorageDownButton, StoragePositionBar;
        public int StorageIndex = 0;

        public MirLabel RanksSelectTextR, RanksSelectTextL, PointsLeft;
        public MirTextBox RanksName;
        public MirImageControl[] RanksOptionsStatus;
        public MirSkinButton[] RanksOptionsButtons;
        public MirLabel[] RanksOptionsTexts;
        public MirDropDownBox RanksSelectBox;
        public MirSkinButton RanksSaveName, UpButton, DownButton, PositionBar;

        // Unified 1:1 blueprint controls
        private readonly MirSkinTabBar _tabBar;
        private readonly MirLabel _sumTitleLabel;
        private readonly MirLabel _sumOnlineLabel;
        private readonly MirLabel _sumNoticeLabel;
        private readonly MirSkinProgressBar _sumExpBar;
        private readonly MirStatBadge _sumGoldBadge;

        private readonly MirSectionHeader _rosterHeader;
        private readonly MirInsetBox _rosterBox;
        private readonly MirSkinScrollBar _memberScroll;
        private readonly MirHighlightCard[] _memberCards = new MirHighlightCard[7];
        private readonly MirLabel[] _memberRowName = new MirLabel[7];
        private readonly MirLabel[] _memberRowRank = new MirLabel[7];
        private readonly MirLabel[] _memberRowClass = new MirLabel[7];
        private readonly MirLabel[] _memberRowState = new MirLabel[7];
        private readonly MirSkinButton[] _memberRowKick = new MirSkinButton[7];
        private int _selectedMemberRow;

        private readonly MirSkinScrollBar _storageScroll;
        private readonly MirSkinInput _ranksNameInput;
        private readonly MirSkinInput _recruitInput;
        private readonly MirSkinButton _footerRecruitBtn;
        private readonly MirSkinButton _footerEditNoticeBtn;
        private readonly MirSkinButton _footerWarBtn;

        private int _activeTab = 1; // 0=Overview/Notice, 1=Members, 2=Storage, 3=Diplomacy/Ranks, 4=Territory/Buffs
        private bool _previewMode;
        private string _noticePreview = string.Empty;

        public GuildDialog()
        {
            const int w = 486, h = 530;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("行会管理", "Guild Management");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            BeforeDraw += (o, e) => RefreshInterface();

            // Hidden legacy proxies
            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            GuildName = new MirLabel { Parent = this, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            NoticeButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MembersButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            StorageButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            RankButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            BuffButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            StatusButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MembersUpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MembersDownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MembersPositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MembersShowOfflineStatus = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            MembersShowOfflineButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            MembersHeaderRank = new MirLabel { Parent = this, Visible = false, NotControl = true };
            MembersHeaderName = new MirLabel { Parent = this, Visible = false, NotControl = true };
            MembersHeaderStatus = new MirLabel { Parent = this, Visible = false, NotControl = true };
            MembersShowOffline = new MirLabel { Parent = this, Visible = false, NotControl = true };
            StatusExpBar = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            StatusExpLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            StatusLevelLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            StatusHeaders = new MirLabel { Parent = this, Visible = false, NotControl = true };
            StatusGuildName = new MirLabel { Parent = this, Visible = false, NotControl = true };
            StatusLevel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            StatusMembers = new MirLabel { Parent = this, Visible = false, NotControl = true };
            StorageGoldIcon = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            StorageUpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            StorageDownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            StoragePositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            NoticeUpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            NoticeDownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            NoticePositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            UpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            DownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            PositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            // Top 5-Tab Bar (1:1 BuildGuildDialogBlueprint)
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKit.L("行会总览", "Overview"),
                UiKit.L("成员列表", "Members"),
                UiKit.L("行会仓库", "Storage"),
                UiKit.L("外交宣战", "Ranks/War"),
                UiKit.L("沙城领地", "Buffs/Keep"));
            _tabBar.SelectedIndex = 1;
            _tabBar.SelectedChanged += (o, idx) => SwitchTab(idx);

            // Persistent Guild Summary Banner (1:1 BuildGuildDialogBlueprint)
            var sum = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 33),
                Size = new Size(c.Width - 8, 76),
                NotControl = true,
            };
            _sumTitleLabel = new MirLabel
            {
                Parent = sum, AutoSize = false, Location = new Point(12, 8), Size = new Size(280, 18),
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold), ForeColour = Color.FromArgb(255, 228, 138),
                OutLine = true, NotControl = true,
                Text = UiKit.L("未加入行会", "No Guild"),
            };
            _sumOnlineLabel = new MirLabel
            {
                Parent = sum, AutoSize = false, Location = new Point(sum.Size.Width - 120, 9), Size = new Size(108, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold), ForeColour = Color.FromArgb(132, 232, 148),
                OutLine = true, NotControl = true,
                Text = UiKit.L("在线 0 / 0 人", "Online 0 / 0"),
            };
            _sumNoticeLabel = new MirLabel
            {
                Parent = sum, AutoSize = false, Location = new Point(12, 30), Size = new Size(sum.Size.Width - 24, 18),
                Font = new Font(Settings.FontName, 7.2F), ForeColour = Color.FromArgb(224, 220, 208),
                OutLine = true, NotControl = true,
                Text = UiKit.L("行会公告：暂无公告内容", "Notice: None"),
            };
            _sumExpBar = new MirSkinProgressBar
            {
                Parent = sum, Style = MirProgressStyle.Slim, Tone = MirProgressTone.Gold,
                Location = new Point(12, 54), Size = new Size(256, 10), Ratio = 0f,
            };
            _sumGoldBadge = new MirStatBadge
            {
                Parent = sum, Kind = MirStatBadgeKind.Gold,
                Location = new Point(sum.Size.Width - 160, 48), Size = new Size(148, 20),
                PrimaryColour = UiKit.GoldValueColour, Bold = true, Text = "0",
            };

            int ty = c.Y + 117;
            const int pageH = 292;

            // --- Tab 1: Members Roster (Default, 1:1 BuildGuildDialogBlueprint) ---
            MembersPage = new MirControl
            {
                Parent = this, Location = new Point(c.X + 4, ty), Size = new Size(c.Width - 8, pageH),
                BackColour = Color.Transparent, DrawControlTexture = false, Visible = true,
            };
            MembersPageBase = MembersPage;
            MembersPage.BeforeDraw += (o, e) => { if (!_previewMode) RequestUpdateMembers(); };
            MembersPage.MouseWheel += MembersPanel_MouseWheel;

            _rosterHeader = new MirSectionHeader
            {
                Parent = MembersPage,
                Location = new Point(0, 0),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L("成员名称          封号职位        职业等级       状态", "Name              Rank            Info           Status"),
            };
            const int listH = 266;
            _rosterBox = new MirInsetBox
            {
                Parent = MembersPage,
                Location = new Point(0, 26),
                Size = new Size(c.Width - 22, listH),
                NotControl = true,
            };
            _memberScroll = new MirSkinScrollBar
            {
                Parent = MembersPage,
                Location = new Point(c.Width - 20, 26),
                Size = new Size(12, listH),
                Maximum = 0,
                Value = 0,
            };
            _memberScroll.ValueChanged += (o, val) =>
            {
                if (_previewMode) return;
                MemberScrollIndex = val;
                UpdateMembers();
            };

            MembersRanks = new MirDropDownBox[MemberPageRows];
            MembersName = new MirLabel[MemberPageRows];
            MembersStatus = new MirLabel[MemberPageRows];
            MembersDelete = new MirSkinButton[MemberPageRows];

            for (int i = 0; i < MemberPageRows; i++)
            {
                int idx = i;
                var row = new MirHighlightCard
                {
                    Parent = _rosterBox,
                    Location = new Point(6, 6 + i * 36),
                    Size = new Size(_rosterBox.Size.Width - 12, 33),
                    Selected = i == 0,
                    Visible = false,
                };
                row.Click += (o, e) =>
                {
                    _selectedMemberRow = idx;
                    for (int k = 0; k < _memberCards.Length; k++)
                    {
                        _memberCards[k].Selected = k == idx;
                        _memberRowName[k].ForeColour = k == idx ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240);
                    }
                };
                _memberRowName[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(8, 7), Size = new Size(108, 18),
                    Font = new Font(Settings.FontName, 8F, i == 0 ? FontStyle.Bold : FontStyle.Regular),
                    ForeColour = i == 0 ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240),
                    OutLine = true, NotControl = true,
                };
                _memberRowRank[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(118, 7), Size = new Size(88, 18),
                    Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(224, 198, 146),
                    OutLine = true, NotControl = true,
                };
                _memberRowClass[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(212, 7), Size = new Size(96, 18),
                    Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(192, 202, 218),
                    OutLine = true, NotControl = true,
                };
                _memberRowState[i] = new MirLabel
                {
                    Parent = row, AutoSize = false, Location = new Point(row.Size.Width - 90, 7), Size = new Size(82, 18),
                    DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(128, 232, 146),
                    OutLine = true, NotControl = true,
                };
                _memberRowKick[i] = new MirSkinButton
                {
                    Parent = row, Variant = MirButtonVariant.Slim, Location = new Point(row.Size.Width - 22, 8), Size = new Size(18, 17),
                    Text = "×", Visible = false,
                };
                _memberRowKick[i].Click += (o, e) => DeleteMember(idx);

                _memberCards[i] = row;
                MembersName[i] = _memberRowName[i];
                MembersStatus[i] = _memberRowState[i];
                MembersDelete[i] = _memberRowKick[i];
                MembersRanks[i] = new MirDropDownBox { Parent = this, Visible = false, Enabled = false };
                MembersRanks[i].ValueChanged += (o, e) => OnNewRank(idx, MembersRanks[idx]._WantedIndex);
            }

            // --- Tab 0: Overview & Notice Editor ---
            NoticePage = new MirControl
            {
                Parent = this, Location = new Point(c.X + 4, ty), Size = new Size(c.Width - 8, pageH),
                BackColour = Color.Transparent, DrawControlTexture = false, Visible = false,
            };
            StatusPage = NoticePage;
            StatusPageBase = NoticePage;

            _ = new MirSectionHeader { Parent = NoticePage, Location = new Point(0, 0), Size = new Size(c.Width - 8, 22), Text = UiKit.L("行会公告板与招新", "Guild Notice & Recruitment") };
            var noticeInset = new MirInsetBox { Parent = NoticePage, Location = new Point(0, 26), Size = new Size(c.Width - 8, 198), NotControl = true };
            Notice = new MirTextBox
            {
                BackColour = Color.Transparent,
                ForeColour = UiKit.WarmBodyColour,
                Font = new Font(Settings.FontName, 8.5F),
                Enabled = false,
                Visible = true,
                Parent = noticeInset,
                Size = new Size(noticeInset.Size.Width - 16, noticeInset.Size.Height - 16),
                Location = new Point(8, 8)
            };
            Notice.MultiLine();

            NoticeEditButton = new MirSkinButton { Parent = NoticePage, Location = new Point(0, 232), Size = new Size(92, 24), Text = UiKit.L("编辑公告", "Edit Notice"), Visible = false };
            NoticeEditButton.Click += (o, e) => EditNotice();

            NoticeSaveButton = new MirSkinButton { Parent = NoticePage, Variant = MirButtonVariant.Accent, Location = new Point(0, 232), Size = new Size(92, 24), Text = UiKit.L("保存公告", "Save Notice"), Visible = false };
            NoticeSaveButton.Click += (o, e) => EditNotice();

            RecruitMemberLabel = new MirLabel
            {
                Parent = NoticePage, AutoSize = false, Location = new Point(104, 234), Size = new Size(76, 20),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.GoldTitleColour, OutLine = true, NotControl = true,
                Text = UiKit.L("邀请入帮：", "Recruit:"),
            };
            _recruitInput = new MirSkinInput
            {
                Parent = NoticePage, Location = new Point(184, 232), Size = new Size(164, 24),
                Placeholder = UiKit.L("输入玩家名...", "Player name..."), MaxLength = 20,
            };
            MembersRecruitName = _recruitInput.InnerTextBox;
            RecruitMemberButton = new MirSkinButton { Parent = NoticePage, Variant = MirButtonVariant.Accent, Location = new Point(354, 232), Size = new Size(c.Width - 362, 24), Text = UiKit.L("发送邀请", "Invite") };
            RecruitMemberButton.Click += (o, e) => AddMember();

            // --- Tab 2: Guild Storage ---
            StoragePage = new MirControl
            {
                Parent = this, Location = new Point(c.X + 4, ty), Size = new Size(c.Width - 8, pageH),
                BackColour = Color.Transparent, DrawControlTexture = false, Visible = false,
            };
            StoragePageBase = StoragePage;
            StoragePage.MouseWheel += StoragePanel_MouseWheel;
            StoragePage.BeforeDraw += (o, e) =>
            {
                StorageGoldText.Text = UiKit.L($"行会资金：{Gold:###,###,##0}", $"Guild Gold: {Gold:###,###,##0}");
                StorageGoldRemove.Visible = MyRankId == 0;
            };

            _ = new MirSectionHeader { Parent = StoragePage, Location = new Point(0, 0), Size = new Size(c.Width - 8, 22), Text = UiKit.L("行会公共仓库（拖拽存取道具）", "Guild Storage Vault") };
            var storageInset = new MirInsetBox { Parent = StoragePage, Location = new Point(0, 26), Size = new Size(c.Width - 22, 228), NotControl = true };
            _storageScroll = new MirSkinScrollBar { Parent = StoragePage, Location = new Point(c.Width - 20, 26), Size = new Size(12, 228), Maximum = 8, Value = 0 };
            _storageScroll.ValueChanged += (o, val) =>
            {
                StorageIndex = val;
                UpdateStorage();
            };

            StorageGrid = new MirItemCell[8 * 14];
            for (int y = 0; y < 14; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    int idx = 8 * y + x;
                    StorageGrid[idx] = new MirItemCell
                    {
                        ItemSlot = idx,
                        GridType = MirGridType.GuildStorage,
                        Library = Libraries.Items,
                        Parent = storageInset,
                        Size = new Size(44, 34),
                        Location = new Point(14 + x * 48, 8 + y * 36),
                        Visible = y < 6,
                    };
                    StorageGrid[idx].MouseWheel += StoragePanel_MouseWheel;
                }
            }

            StorageGoldText = new MirLabel
            {
                Parent = StoragePage, AutoSize = false, Location = new Point(4, 262), Size = new Size(220, 22),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold), ForeColour = UiKit.GoldValueColour, OutLine = true, NotControl = true, Text = "0",
            };
            StorageGoldAdd = new MirSkinButton { Parent = StoragePage, Variant = MirButtonVariant.Slim, Location = new Point(c.Width - 156, 261), Size = new Size(70, 24), Text = UiKit.L("捐献金币", "Donate") };
            StorageGoldAdd.Click += (o, e) => StorageAddGold();
            StorageGoldRemove = new MirSkinButton { Parent = StoragePage, Variant = MirButtonVariant.Slim, Location = new Point(c.Width - 80, 261), Size = new Size(70, 24), Text = UiKit.L("取出资金", "Withdraw") };
            StorageGoldRemove.Click += (o, e) => StorageRemoveGold();

            // --- Tab 3: Ranks & Diplomacy ---
            RankPage = new MirControl
            {
                Parent = this, Location = new Point(c.X + 4, ty), Size = new Size(c.Width - 8, pageH),
                BackColour = Color.Transparent, DrawControlTexture = false, Visible = false,
            };
            RankPage.BeforeDraw += (o, e) => { if (!_previewMode) RequestUpdateMembers(); };

            _ = new MirSectionHeader { Parent = RankPage, Location = new Point(0, 0), Size = new Size(c.Width - 8, 22), Text = UiKit.L("封号职级与权限管理", "Ranks & Diplomacy") };
            var rankInset = new MirInsetBox { Parent = RankPage, Location = new Point(0, 26), Size = new Size(c.Width - 8, 264), NotControl = true };

            RanksSelectTextL = new MirLabel { Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EditRank), Location = new Point(12, 10), Size = new Size(160, 18), ForeColour = UiKit.GoldTitleColour, OutLine = true, Parent = rankInset, NotControl = true };
            RanksSelectTextR = new MirLabel { Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectRank), Location = new Point(220, 10), Size = new Size(160, 18), ForeColour = UiKit.GoldTitleColour, OutLine = true, Parent = rankInset, NotControl = true };

            _ranksNameInput = new MirSkinInput { Parent = rankInset, Location = new Point(12, 30), Size = new Size(190, 24), MaxLength = 20 };
            RanksName = _ranksNameInput.InnerTextBox;
            RanksName.Enabled = false;
            RanksName.BeforeDraw += (o, e) => RanksName_BeforeDraw();
            RanksName.TextBox.KeyPress += RanksName_KeyPress;

            RanksSelectBox = new MirDropDownBox { Parent = rankInset, Location = new Point(220, 32), Size = new Size(190, 20), ForeColour = UiKit.WarmBodyColour, Visible = true, Enabled = true };
            RanksSelectBox.ValueChanged += (o, e) => OnRankSelect(RanksSelectBox._WantedIndex);

            string[] Options = { "编辑职级", "招收成员", "踢出成员", "存入仓库", "取出仓库", "外交结盟", "修改公告", "开启增益" };
            RanksOptionsButtons = new MirSkinButton[8];
            RanksOptionsStatus = new MirImageControl[8];
            RanksOptionsTexts = new MirLabel[8];
            for (int i = 0; i < RanksOptionsButtons.Length; i++)
            {
                int index = i;
                int rx = i % 2 == 0 ? 12 : 220;
                int ry = 66 + (i / 2) * 34;
                RanksOptionsButtons[i] = new MirSkinButton { Parent = rankInset, Variant = MirButtonVariant.Slim, Location = new Point(rx, ry), Size = new Size(190, 24), Text = Options[i], Enabled = false };
                RanksOptionsButtons[i].Click += (o, e) => SwitchRankOption(index);
                RanksOptionsStatus[i] = new MirImageControl { Parent = rankInset, DrawImage = false, Visible = false, NotControl = true };
                RanksOptionsTexts[i] = new MirLabel { Parent = rankInset, Visible = false, NotControl = true };
            }

            RanksSaveName = new MirSkinButton { Parent = rankInset, Variant = MirButtonVariant.Accent, Location = new Point(12, 224), Size = new Size(136, 24), Text = UiKit.L("保存职级名称", "Save Rank Name"), Enabled = false };
            RanksSaveName.Click += (o, e) => RanksChangeName();

            // --- Tab 4: Castle Territory & Guild Buffs ---
            BuffPage = new MirControl
            {
                Parent = this, Location = new Point(c.X + 4, ty), Size = new Size(c.Width - 8, pageH),
                BackColour = Color.Transparent, DrawControlTexture = false, Visible = false,
            };
            BuffPage.MouseWheel += BuffsPanel_MouseWheel;

            _ = new MirSectionHeader { Parent = BuffPage, Location = new Point(0, 0), Size = new Size(c.Width - 8, 22), Text = UiKit.L("行会技能增益与沙巴克领地", "Guild Buffs & Territory") };
            var buffInset = new MirInsetBox { Parent = BuffPage, Location = new Point(0, 26), Size = new Size(c.Width - 8, 264), NotControl = true };

            PointsLeft = new MirLabel
            {
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Parent = buffInset, Location = new Point(12, 6), Size = new Size(240, 18),
                ForeColour = UiKit.GoldTitleColour, OutLine = true, NotControl = true,
            };

            Buffs = new GuildBuffButton[8];
            for (byte i = 0; i < Buffs.Length; i++)
            {
                byte Id = i;
                int col = i % 2;
                int row = i / 2;
                Buffs[i] = new GuildBuffButton { Parent = buffInset, Visible = true, Location = new Point(10 + col * 212, 28 + row * 44), Size = new Size(204, 38), Id = Id };
                Buffs[i].Click += (o, e) => RequestBuff(Id);
                Buffs[i].MouseWheel += BuffsPanel_MouseWheel;
            }

            // Footer (1:1 BuildGuildDialogBlueprint)
            _footerRecruitBtn = new MirSkinButton { Parent = this, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("招收成员", "Recruit") };
            _footerRecruitBtn.Click += (o, e) =>
            {
                if (_previewMode) return;
                var box = new MirInputBox(UiKit.L("请输入要招收的玩家名称：", "Enter player name to recruit:"));
                box.OKButton.Click += (o1, e1) =>
                {
                    if (!string.IsNullOrWhiteSpace(box.InputTextBox.Text))
                        Network.Enqueue(new C.EditGuildMember { ChangeType = 0, Name = box.InputTextBox.Text.Trim() });
                    box.Dispose();
                };
                box.Show();
            };

            _footerEditNoticeBtn = new MirSkinButton { Parent = this, Location = new Point(f.X + 98, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("编辑公告", "Edit Notice") };
            _footerEditNoticeBtn.Click += (o, e) =>
            {
                if (_previewMode) return;
                SwitchTab(0);
                if (MyOptions.HasFlag(GuildRankOptions.CanChangeNotice))
                    EditNotice();
            };

            _footerWarBtn = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 192, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("发起行会战", "Guild War") };
            _footerWarBtn.Click += (o, e) =>
            {
                if (_previewMode) return;
                var box = new MirInputBox(UiKit.L("请输入要宣战的行会名称：", "Enter target guild name to declare war:"));
                box.OKButton.Click += (o1, e1) =>
                {
                    string target = (box.InputTextBox.Text ?? string.Empty).Trim();
                    if (!string.IsNullOrEmpty(target))
                        Network.Enqueue(new C.Chat { Message = "@WAR " + target });
                    box.Dispose();
                };
                box.Show();
            };

            var closeBtn = new MirSkinButton { Parent = this, Location = new Point(f.Right - 86, f.Y + 1), Size = new Size(82, 22), Text = UiKit.L("关 闭", "Close") };
            closeBtn.Click += (o, e) => Hide();
        }

        private void SwitchTab(int idx)
        {
            _activeTab = Math.Clamp(idx, 0, 4);
            if (_tabBar.SelectedIndex != _activeTab)
                _tabBar.SelectedIndex = _activeTab;

            NoticePage.Visible = _activeTab == 0;
            MembersPage.Visible = _activeTab == 1;
            StoragePage.Visible = _activeTab == 2;
            RankPage.Visible = _activeTab == 3;
            BuffPage.Visible = _activeTab == 4;

            if (_previewMode) return;
            if (_activeTab == 0) RequestUpdateNotice();
            else if (_activeTab == 1 || _activeTab == 3) RequestUpdateMembers();
            else if (_activeTab == 2) Network.Enqueue(new C.GuildStorageItemChange { Type = 3 });
            else if (_activeTab == 4) RequestGuildBuffList();
        }

        public void ApplyPreviewData(string guildTitle, string leaderName, int onlineCount, int totalCount,
            string noticeText, float expRatio, long gold,
            (string Name, string Rank, string Cls, string State, bool On, bool Sel)[] members)
        {
            _previewMode = true;
            Visible = true;
            Title = $"行会管理 · {guildTitle}";
            _tabBar.SelectedIndex = 1;
            SwitchTab(1);

            string cleanName = guildTitle.Split('(')[0].Trim();
            _sumTitleLabel.Text = $"{cleanName}   ·   会长：{leaderName}";
            _sumOnlineLabel.Text = $"在线 {onlineCount} / {totalCount} 人";
            _sumNoticeLabel.Text = $"行会公告：{noticeText}";
            _sumExpBar.Ratio = expRatio;
            _sumGoldBadge.Text = gold.ToString("###,###,##0");

            _memberScroll.Maximum = 30;
            _memberScroll.Value = 0;

            for (int i = 0; i < _memberCards.Length; i++)
            {
                if (i >= members.Length)
                {
                    _memberCards[i].Visible = false;
                    continue;
                }
                var m = members[i];
                _memberCards[i].Visible = true;
                _memberCards[i].Selected = m.Sel;
                _memberRowName[i].Text = m.Name;
                _memberRowName[i].ForeColour = m.Sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240);
                _memberRowRank[i].Text = m.Rank;
                _memberRowClass[i].Text = m.Cls;
                _memberRowState[i].Text = m.State;
                _memberRowState[i].ForeColour = m.On ? Color.FromArgb(128, 232, 146) : Color.FromArgb(148, 152, 162);
                _memberRowKick[i].Visible = false;
            }
        }

        public void RequestBuff(byte Id)
        {
            if ((Id + StartIndex) >= GuildBuffInfos.Count) return;
            GuildBuffInfo BuffInfo = GuildBuffInfos[Id + StartIndex];
            if (BuffInfo == null) return;
            GuildBuff Buff = FindGuildBuff(BuffInfo.Id);
            if (Buff == null)
            {
                string Error = "";
                if (SparePoints < BuffInfo.PointsRequirement) Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InsufficientPointsAvailable);
                if (Level < BuffInfo.LevelRequirement) Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildLevelTooLow);
                if (!GetMyOptions().HasFlag(GuildRankOptions.CanActivateBuff)) Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildRankNoBuffActivation);
                if (Error != "") { new MirMessageBox(Error).Show(); return; }
                if (CMain.Time < LastRequest + 100) return;
                LastRequest = CMain.Time;
                Network.Enqueue(new C.GuildBuffUpdate { Action = 1, Id = BuffInfo.Id });
            }
            else
            {
                string Error = "";
                if (Buff.Active) Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuffIsActive);
                if (Gold < BuffInfo.ActivationCost) Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildFundsInsufficient);
                if (!GetMyOptions().HasFlag(GuildRankOptions.CanActivateBuff)) Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildRankNoBuffActivation);
                if (Error != "") { new MirMessageBox(Error).Show(); return; }
                if (CMain.Time < LastRequest + 100) return;
                LastRequest = CMain.Time;
                Network.Enqueue(new C.GuildBuffUpdate { Action = 2, Id = BuffInfo.Id });
            }
        }

        public GuildBuff FindGuildBuff(int Index)
        {
            for (int i = 0; i < EnabledBuffs.Count; i++)
                if (EnabledBuffs[i] != null && EnabledBuffs[i].Id == Index)
                    return EnabledBuffs[i];
            return null;
        }

        private void BuffsPanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;
            if (StartIndex == 0 && count >= 0) return;
            if (StartIndex >= Math.Max(0, GuildBuffInfos.Count - 8) && count <= 0) return;
            StartIndex = Math.Clamp(StartIndex - (count > 0 ? 1 : -1), 0, Math.Max(0, GuildBuffInfos.Count - 8));
            RefreshInterface();
        }

        public void RefreshInterface()
        {
            if (_previewMode) return;
            if (StartIndex < 0) StartIndex = 0;
            if (MapObject.User == null) return;

            if (string.IsNullOrEmpty(MapObject.User.GuildName))
            {
                Hide();
                return;
            }

            Title = UiKit.L($"行会管理 · {MapObject.User.GuildName} (Lv.{Level})", $"Guild · {MapObject.User.GuildName} (Lv.{Level})");

            string leader = Ranks.Count > 0 && Ranks[0].Members != null && Ranks[0].Members.Count > 0
                ? Ranks[0].Members[0].Name
                : MapObject.User.Name;
            int onlineCount = Ranks.Sum(r => r?.Members?.Count(m => m.Online) ?? 0);
            int totalCount = Math.Max(MemberCount, Ranks.Sum(r => r?.Members?.Count ?? 0));

            _sumTitleLabel.Text = UiKit.L($"{MapObject.User.GuildName}   ·   会长：{leader}", $"{MapObject.User.GuildName}   ·   Leader: {leader}");
            _sumOnlineLabel.Text = UiKit.L($"在线 {onlineCount} / {Math.Max(totalCount, MaxMembers)} 人", $"Online {onlineCount} / {Math.Max(totalCount, MaxMembers)}");
            _sumNoticeLabel.Text = string.IsNullOrWhiteSpace(_noticePreview)
                ? UiKit.L("行会公告：暂无公告内容", "Notice: No guild notice set")
                : UiKit.L($"行会公告：{_noticePreview}", $"Notice: {_noticePreview}");
            _sumExpBar.Ratio = MaxExperience > 0 ? Math.Clamp((float)(Experience / (double)MaxExperience), 0f, 1f) : 0f;
            _sumGoldBadge.Text = Gold.ToString("###,###,##0");

            PointsLeft.Text = UiKit.L($"可用技能点：{SparePoints}", $"Spare Points: {SparePoints}");
            for (int i = 0; i < Buffs.Length; i++)
            {
                if (StartIndex + i >= GuildBuffInfos.Count)
                {
                    Buffs[i].Visible = false;
                    continue;
                }
                GuildBuffInfo BuffInfo = GuildBuffInfos[i + StartIndex];
                if (BuffInfo == null) { Buffs[i].Visible = false; continue; }
                Buffs[i].Visible = true;
                GuildBuff Buff = FindGuildBuff(BuffInfo.Id);
                Buffs[i].Name.Text = BuffInfo.Name;
                Buffs[i].Icon.Index = BuffInfo.Icon;

                if (Buff == null)
                {
                    if (BuffInfo.LevelRequirement > Level)
                    {
                        Buffs[i].Info.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InsufficientLevel);
                        Buffs[i].Info.ForeColour = Color.Red;
                    }
                    else
                    {
                        Buffs[i].Info.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Available);
                        Buffs[i].Info.ForeColour = Buffs[i].Name.ForeColour;
                    }
                    Buffs[i].Icon.Index += 2;
                    Buffs[i].Obtained.Text = "";
                }
                else
                {
                    Buffs[i].Info.Text = BuffInfo.TimeLimit > 0
                        ? GameLanguage.ClientTextMap.GetLocalization(Buff.Active ? ClientTextKeys.CountingDown : ClientTextKeys.Expired)
                        : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Obtained);
                    Buffs[i].Info.ForeColour = Buffs[i].Name.ForeColour;
                    Buffs[i].Obtained.Text = GameLanguage.ClientTextMap.GetLocalization(Buff.Active ? ClientTextKeys.Active : ClientTextKeys.Inactive);
                    if (Buff.Active) Buffs[i].Icon.Index += 1;
                }
            }
        }

        public GuildBuffInfo FindGuildBuffInfo(int Index)
        {
            if (!RequestedList) RequestGuildBuffList();
            for (int i = 0; i < GuildBuffInfos.Count; i++)
                if (GuildBuffInfos[i].Id == Index)
                    return GuildBuffInfos[i];
            return null;
        }

        public void RequestGuildBuffList()
        {
            if (!RequestedList)
            {
                RequestedList = true;
                Network.Enqueue(new C.GuildBuffUpdate { Action = 0 });
            }
        }

        public void UpdateActiveStats()
        {
            string text = "";
            var stats = new Stats();
            foreach (GuildBuff buff in EnabledBuffs)
            {
                if (buff.Info == null || !buff.Active) continue;
                stats.Add(buff.Info.Stats);
            }
            foreach (var val in stats.Values)
            {
                var c = val.Value < 0 ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Decreases) : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Increases);
                text += GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ValueByOwnerPercent, c, val.Key, val.Value, val.Key.ToString().Contains("Percent") ? "%" : "");
            }
            ActiveStats = text;
        }

        public void CreateHintLabel(byte Id)
        {
            if (GameScene.Scene == null) return;
            GameScene.Scene.GuildBuffLabel = new MirTooltipFrame
            {
                Parent = GameScene.Scene,
            };
            if (Id + StartIndex >= GuildBuffInfos.Count) return;
            GuildBuffInfo Buff = GuildBuffInfos[Id + StartIndex];
            if (Buff == null) return;

            var sb = new List<string>();
            if (Buff.LevelRequirement > 0) sb.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MinimumGuildLevel) + Buff.LevelRequirement);
            if (Buff.PointsRequirement > 0) sb.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PointsRequired) + Buff.PointsRequirement);
            if (Buff.ActivationCost > 0) sb.Add(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ActivationCostGold, Buff.ActivationCost.ToString()));
            if (Buff.TimeLimit > 0)
            {
                GuildBuff activeBuff = FindGuildBuff(Buff.Id);
                sb.Add(activeBuff != null && activeBuff.Active
                    ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.TimeRemainingMinutes, activeBuff.ActiveTimeRemaining)
                    : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuffLengthMinutes, Buff.TimeLimit.ToString()));
            }
            string statStr = Buff.ShowStats();
            if (!string.IsNullOrEmpty(statStr)) sb.Add(statStr);

            var titleLbl = new MirLabel { AutoSize = true, ForeColour = UiKit.GoldTitleColour, Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold), Location = new Point(8, 6), OutLine = true, Parent = GameScene.Scene.GuildBuffLabel, Text = Buff.Name };
            var bodyLbl = new MirLabel { AutoSize = true, ForeColour = UiKit.WarmBodyColour, Location = new Point(8, 24), OutLine = true, Parent = GameScene.Scene.GuildBuffLabel, Text = string.Join("\n", sb) };
            GameScene.Scene.GuildBuffLabel.Size = new Size(Math.Max(titleLbl.Size.Width, bodyLbl.Size.Width) + 16, bodyLbl.Location.Y + bodyLbl.Size.Height + 8);
        }

        public void ResetButtonStats()
        {
            NoticeEditButton.Visible = MyOptions.HasFlag(GuildRankOptions.CanChangeNotice);
        }

        public void EditNotice()
        {
            if (!Notice.Enabled)
            {
                Notice.Enabled = true;
                Notice.SetFocus();
                NoticeEditButton.Visible = false;
                NoticeSaveButton.Visible = true;
            }
            else
            {
                Notice.Enabled = false;
                NoticeEditButton.Visible = true;
                NoticeSaveButton.Visible = false;
                Network.Enqueue(new C.EditGuildNotice { notice = Notice.MultiText.ToList() });
            }
        }

        public void NoticeChange(List<string> newnotice)
        {
            Notice.Enabled = false;
            NoticeScrollIndex = 0;
            Notice.Text = "";
            Notice.MultiText = newnotice.ToArray();
            _noticePreview = newnotice.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? string.Empty;
            NoticeChanged = false;
        }

        public void NewMembersList(List<GuildRank> NewRanks)
        {
            Ranks = NewRanks;
            MemberCount = CountMembers(Ranks);
            MembersChanged = false;
            RefreshMemberList();
        }

        private static int CountMembers(List<GuildRank> ranks)
        {
            if (ranks == null) return 0;
            int total = 0;
            for (int i = 0; i < ranks.Count; i++)
                if (ranks[i]?.Members != null) total += ranks[i].Members.Count;
            return total;
        }

        public void RefreshMemberList()
        {
            MemberScrollIndex = 0;
            List<string> RankNames = new List<string>();
            for (int i = 0; i < Ranks.Count; i++)
            {
                if (Ranks[i] != null)
                {
                    Ranks[i].Index = i;
                    RankNames.Add(Ranks[i].Name);
                }
                else
                    RankNames.Add("Missing Rank");
            }
            for (int i = 0; i < MembersRanks.Length; i++)
            {
                MembersRanks[i].Items = RankNames;
                MembersRanks[i].MinimumOption = MyRankId;
            }
            RanksSelectBox.Items = RankNames.ToList();
            RanksSelectBox.MinimumOption = 0;
            if (RankNames.Count < 255) RanksSelectBox.Items.Add("Add New");
            UpdateMembers();
            UpdateRanks();
        }

        public void MemberStatusChange(string name, bool online)
        {
            for (int i = 0; i < Ranks.Count; i++)
                for (int j = 0; j < Ranks[i].Members.Count; j++)
                    if (Ranks[i].Members[j].Name == name)
                        Ranks[i].Members[j].Online = online;
            UpdateMembers();
        }

        public void OnNewRank(int Index, int SelectedIndex)
        {
            if (SelectedIndex >= Ranks.Count) return;
            if (LastGuildMsg > CMain.Time) return;
            MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmChangeRank, MembersName[Index].Text, Ranks[SelectedIndex].Name), MirMessageBoxButtons.YesNo);
            messageBox.YesButton.Click += (o, a) =>
            {
                Network.Enqueue(new C.EditGuildMember { ChangeType = 2, Name = MembersName[Index].Text, RankIndex = (byte)Ranks[SelectedIndex].Index, RankName = Ranks[SelectedIndex].Name });
                LastGuildMsg = CMain.Time + 5000;
            };
            messageBox.Show();
        }

        public void AddMember()
        {
            if (!MyOptions.HasFlag(GuildRankOptions.CanRecruit)) return;
            if (LastGuildMsg > CMain.Time) return;
            Network.Enqueue(new C.EditGuildMember { ChangeType = 0, Name = MembersRecruitName.Text });
            LastGuildMsg = CMain.Time + 5000;
            MembersRecruitName.Text = "";
        }

        public void DeleteMember(int Index)
        {
            if (MembersName[Index].Text == MapControl.User?.Name) return;
            if (LastGuildMsg > CMain.Time) return;
            MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmKickPlayer, MembersName[Index].Text), MirMessageBoxButtons.YesNo);
            messageBox.YesButton.Click += (o, a) =>
            {
                Network.Enqueue(new C.EditGuildMember { ChangeType = 1, Name = MembersName[Index].Text });
                LastGuildMsg = CMain.Time + 5000;
            };
            messageBox.Show();
        }

        public void UpdateMembers()
        {
            if (_previewMode) return;

            var flat = new List<(GuildRank Rank, GuildMember Member)>();
            for (int i = 0; i < Ranks.Count; i++)
                for (int j = 0; j < Ranks[i].Members.Count; j++)
                    if (MembersShowOfflinesetting || Ranks[i].Members[j].Online)
                        flat.Add((Ranks[i], Ranks[i].Members[j]));

            MembersShowCount = flat.Count;
            int maxScroll = Math.Max(0, flat.Count - MemberPageRows);
            MemberScrollIndex = Math.Clamp(MemberScrollIndex, 0, maxScroll);
            _memberScroll.Maximum = maxScroll;
            if (_memberScroll.Value != MemberScrollIndex) _memberScroll.Value = MemberScrollIndex;

            bool canRecruit = MyOptions.HasFlag(GuildRankOptions.CanRecruit);
            RecruitMemberButton.Visible = canRecruit;
            _recruitInput.Visible = canRecruit;
            RecruitMemberLabel.Visible = canRecruit;

            DateTime now = CMain.Now;
            for (int row = 0; row < MemberPageRows; row++)
            {
                int idx = row + MemberScrollIndex;
                if (idx >= flat.Count)
                {
                    _memberCards[row].Visible = false;
                    continue;
                }
                var (rank, member) = flat[idx];
                bool sel = row == _selectedMemberRow;
                _memberCards[row].Visible = true;
                _memberCards[row].Selected = sel;
                _memberRowName[row].Text = member.Name;
                _memberRowName[row].ForeColour = sel ? Color.FromArgb(255, 228, 134) : Color.FromArgb(236, 236, 240);
                _memberRowRank[row].Text = rank.Name;
                _memberRowClass[row].Text = member.Online ? UiKit.L("行会成员", "Member") : UiKit.L("离线成员", "Offline");

                string stateText;
                if (member.Online)
                {
                    stateText = UiKit.L("● 在线", "● Online");
                    _memberRowState[row].ForeColour = Color.FromArgb(128, 232, 146);
                }
                else
                {
                    TimeSpan diff = now - member.LastLogin.ToLocalTime();
                    string when = diff.Days == 0 ? UiKit.L("今天", "Today") : (diff.Days == 1 ? UiKit.L("昨天", "Yesterday") : UiKit.L($"{diff.Days}天前", $"{diff.Days}d ago"));
                    stateText = "○ " + when;
                    _memberRowState[row].ForeColour = Color.FromArgb(148, 152, 162);
                }
                _memberRowState[row].Text = stateText;

                bool canKick = MyOptions.HasFlag(GuildRankOptions.CanKick) && rank.Index >= MyRankId && member.Name != MapControl.User?.Name;
                _memberRowKick[row].Visible = canKick;
                _memberRowState[row].Location = new Point(_memberCards[row].Size.Width - (canKick ? 114 : 90), 7);
            }
        }

        private void MembersPanel_MouseWheel(object sender, MouseEventArgs e)
        {
            if (_previewMode) return;
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;
            _memberScroll.Value = Math.Clamp(_memberScroll.Value - (count > 0 ? 1 : -1), 0, _memberScroll.Maximum);
        }

        public void NewRankRecieved(GuildRank New)
        {
            int NewIndex = Ranks.Count > 1 ? Ranks.Count - 1 : 1;
            Ranks.Insert(NewIndex, New);
            Ranks[Ranks.Count - 1].Index = Ranks.Count - 1;
            RefreshMemberList();
            UpdateRanks();
        }

        public void MyRankChanged(GuildRank New)
        {
            MyOptions = New.Options;
            MapObject.User.GuildRankName = New.Name;
            GuildMember Member = null;
            int OldRank = MyRankId;
            MyRankId = New.Index;
            if (OldRank >= Ranks.Count) return;
            for (int i = 0; i < Ranks[OldRank].Members.Count; i++)
                if (Ranks[OldRank].Members[i].Name == MapObject.User.Name)
                {
                    Member = Ranks[OldRank].Members[i];
                    Ranks[OldRank].Members.Remove(Member);
                    break;
                }
            if (Member == null) return;
            if (Ranks.Count <= New.Index)
            {
                Ranks[MyRankId].Members.Add(Member);
                MembersChanged = true;
                return;
            }
            Ranks[New.Index].Members.Add(Member);
            ResetButtonStats();
            UpdateMembers();
        }

        public void RankChangeRecieved(GuildRank New)
        {
            for (int i = 0; i < Ranks.Count; i++)
                if (Ranks[i].Index == New.Index)
                {
                    if (Ranks[i].Name == MapObject.User.GuildRankName)
                        for (int j = 0; j < Ranks[i].Members.Count; j++)
                            if (Ranks[i].Members[j].Name == MapObject.User.Name)
                            {
                                MapObject.User.GuildRankName = New.Name;
                                MyOptions = New.Options;
                                ResetButtonStats();
                                UpdateMembers();
                            }
                    bool renamed = Ranks[i].Name != New.Name;
                    Ranks[i] = New;
                    if (renamed) RefreshMemberList();
                }
            UpdateRanks();
        }

        public void UpdateRanks()
        {
            if (RanksSelectBox.SelectedIndex == -1 || RanksSelectBox.SelectedIndex >= Ranks.Count || Ranks[RanksSelectBox.SelectedIndex].Index < MyRankId)
            {
                for (int i = 0; i < RanksOptionsButtons.Length; i++) RanksOptionsButtons[i].Enabled = false;
                for (int i = 0; i < RanksOptionsStatus.Length; i++) { RanksOptionsStatus[i].Enabled = false; if (RanksSelectBox.SelectedIndex == -1) RanksOptionsStatus[i].Visible = false; }
                LastRankNameChange = long.MaxValue;
                RanksName.Text = "";
                return;
            }
            RanksName.Text = Ranks[RanksSelectBox.SelectedIndex].Name;
            LastRankNameChange = Ranks[RanksSelectBox.SelectedIndex].Index >= MyRankId ? 0 : long.MaxValue;
            for (int i = 0; i < RanksOptionsStatus.Length; i++)
            {
                bool active = Ranks[RanksSelectBox.SelectedIndex].Options.HasFlag((GuildRankOptions)(1 << i));
                RanksOptionsStatus[i].Visible = active;
                RanksOptionsButtons[i].Selected = active;
                RanksOptionsButtons[i].Active = active;
                RanksOptionsButtons[i].Enabled = Ranks[RanksSelectBox.SelectedIndex].Index >= MyRankId;
            }
        }

        public void OnRankSelect(int Index)
        {
            if (Index < Ranks.Count)
                RanksSelectBox.SelectedIndex = Index;
            else
            {
                if (Ranks.Count == 255 || LastGuildMsg > CMain.Time) return;
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmCreateNewRank), MirMessageBoxButtons.YesNo);
                messageBox.YesButton.Click += (o, a) =>
                {
                    Network.Enqueue(new C.EditGuildMember { ChangeType = 4, RankName = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RankTitle, Ranks.Count - 1) });
                    LastGuildMsg = CMain.Time + 5000;
                };
                messageBox.Show();
            }
            UpdateRanks();
        }

        public void SwitchRankOption(int OptionIndex)
        {
            if (RanksSelectBox.SelectedIndex == -1 || RanksSelectBox.SelectedIndex >= Ranks.Count || LastGuildMsg > CMain.Time) return;
            Network.Enqueue(new C.EditGuildMember { ChangeType = 5, RankIndex = (byte)Ranks[RanksSelectBox.SelectedIndex].Index, RankName = OptionIndex.ToString(), Name = RanksOptionsStatus[OptionIndex].Visible ? "false" : "true" });
            LastGuildMsg = CMain.Time + 300;
        }

        public void RanksChangeName()
        {
            if (!string.IsNullOrEmpty(RanksName.Text) && RanksSelectBox.SelectedIndex >= 0 && RanksSelectBox.SelectedIndex < Ranks.Count)
            {
                Network.Enqueue(new C.EditGuildMember { ChangeType = 3, RankIndex = (byte)Ranks[RanksSelectBox.SelectedIndex].Index, RankName = RanksName.Text });
                LastRankNameChange = CMain.Time + 5000;
                RanksName.Enabled = false;
            }
        }

        public void RanksName_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == '\\') { e.Handled = true; return; }
            if (e.KeyChar == (char)Keys.Enter) { e.Handled = true; RanksChangeName(); return; }
            if (e.KeyChar == (char)Keys.Escape) { e.Handled = true; UpdateRanks(); }
        }

        public void RanksName_BeforeDraw()
        {
            bool canEdit = LastRankNameChange < CMain.Time;
            RanksName.Enabled = canEdit;
            RanksSaveName.Enabled = canEdit;
        }

        public void UpdateStorage()
        {
            for (int y = 0; y < 14; y++)
            {
                bool vis = y >= StorageIndex && y < StorageIndex + 6;
                for (int x = 0; x < 8; x++)
                {
                    int idx = 8 * y + x;
                    StorageGrid[idx].Visible = vis;
                    if (vis)
                        StorageGrid[idx].Location = new Point(14 + x * 48, 8 + (y - StorageIndex) * 36);
                }
            }
        }

        private void StoragePanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;
            _storageScroll.Value = Math.Clamp(_storageScroll.Value - (count > 0 ? 1 : -1), 0, _storageScroll.Maximum);
        }

        public void StorageAddGold()
        {
            if (LastGuildMsg > CMain.Time) return;
            MirAmountBox amountBox = new MirAmountBox(UiKit.L("请输入要捐献的金币数量：", "Amount of gold to donate:"), 116, GameScene.Gold);
            amountBox.OKButton.Click += (o, a) =>
            {
                if (amountBox.Amount <= 0) return;
                LastGuildMsg = CMain.Time + 100;
                Network.Enqueue(new C.GuildStorageGoldChange { Type = 0, Amount = amountBox.Amount });
            };
            amountBox.Show();
        }

        public void StorageRemoveGold()
        {
            if (LastGuildMsg > CMain.Time) return;
            MirAmountBox amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GoldToRetrieve), 116, Gold);
            amountBox.OKButton.Click += (o, a) =>
            {
                if (amountBox.Amount <= 0) return;
                LastGuildMsg = CMain.Time + 100;
                Network.Enqueue(new C.GuildStorageGoldChange { Type = 1, Amount = amountBox.Amount });
            };
            amountBox.Show();
        }

        public void RequestUpdateNotice()
        {
            if (NoticeChanged && LastNoticeRequest < CMain.Time)
            {
                LastNoticeRequest = CMain.Time + 5000;
                Network.Enqueue(new C.RequestGuildInfo { Type = 0 });
            }
        }

        public void RequestUpdateMembers()
        {
            if (MembersChanged && LastMemberRequest < CMain.Time)
            {
                LastMemberRequest = CMain.Time + 5000;
                Network.Enqueue(new C.RequestGuildInfo { Type = 1 });
            }
        }

        public void StatusChanged(GuildRankOptions status)
        {
            Notice.Enabled = false;
            MyOptions = status;
            NoticeEditButton.Visible = MyOptions.HasFlag(GuildRankOptions.CanChangeNotice);
        }

        public override void Show()
        {
            if (Visible) return;
            if (string.IsNullOrEmpty(MapControl.User?.GuildName))
            {
                new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NotInGuild), MirMessageBoxButtons.OK).Show();
                return;
            }
            Visible = true;
            RequestUpdateNotice();
            RequestUpdateMembers();
        }
    }

    public sealed class GuildBuffButton : MirControl
    {
        public byte Id;
        public MirImageControl Icon;
        public MirLabel Name, Info, Obtained;

        public GuildBuffButton()
        {
            BorderColour = Color.Orange;
            BackColour = Color.Transparent;
            DrawControlTexture = false;

            Size = new Size(204, 38);
            Icon = new MirImageControl
            {
                Index = 0,
                Library = Libraries.GuildSkill,
                Parent = this,
                Location = new Point(4, 3),
                NotControl = true
            };
            Name = new MirLabel
            {
                AutoSize = true,
                Parent = this,
                Location = new Point(38, 3),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                NotControl = true
            };
            Info = new MirLabel
            {
                AutoSize = true,
                Parent = this,
                Location = new Point(38, 19),
                Font = new Font(Settings.FontName, 7.2F),
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                NotControl = true
            };
            Obtained = new MirLabel
            {
                DrawFormat = TextFormatFlags.Right,
                AutoSize = true,
                Parent = this,
                Location = new Point(150, 19),
                Font = new Font(Settings.FontName, 7.2F),
                ForeColour = UiKit.PositiveColour,
                OutLine = true,
                NotControl = true,
                Text = ""
            };
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            var r = new Rectangle(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            UiKit.DrawNineSlice(UiKit.DefaultTheme, Border ? "input_focus" : "inset", r.X, r.Y, r.Width, r.Height);
            if (Border)
                DXManager.FillRect(new Rectangle(r.X + 3, r.Y + 3, Math.Max(1, r.Width - 6), Math.Max(1, r.Height - 6)), Color.FromArgb(44, 168, 124, 46));
            base.DrawControl();
        }

        protected override void OnMouseEnter()
        {
            base.OnMouseEnter();
            GameScene.Scene?.GuildDialog?.CreateHintLabel(Id);
            Border = true;
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            GameScene.Scene?.DisposeGuildBuffLabel();
            Border = false;
        }
    }
}
