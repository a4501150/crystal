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

    public sealed class GuildDialog : MirImageControl
    {
        #region NoticeBase
        public MirLabel GuildName;
        public MirButton CloseButton;
        #endregion

        #region GuildLeft
        public MirButton NoticeButton, MembersButton, StorageButton, RankButton;
        public MirImageControl NoticePage, MembersPage, StoragePage, RankPage;
        public MirImageControl StoragePageBase, MembersPageBase;
        public MirImageControl TitleLabel;
        #endregion

        #region GuildRight
        public MirButton BuffButton, StatusButton;
        public MirImageControl BuffPage, StatusPage, StatusPageBase;

        public GuildBuffButton[] Buffs;
        private bool RequestedList = false;
        public List<GuildBuffInfo> GuildBuffInfos = new List<GuildBuffInfo>();
        public List<GuildBuff> EnabledBuffs = new List<GuildBuff>();
        public int StartIndex = 0;
        private long LastRequest = 0;

        public string ActiveStats = "";
        #endregion

        #region DataValues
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
        public GuildRankOptions GetMyOptions()
        {
            return MyOptions;
        }
        #endregion

        #region NoticePagePub
        public bool NoticeChanged = true;
        public long LastNoticeRequest = 0;
        public int NoticeScrollIndex = 0;
        public MirButton NoticeUpButton, NoticeDownButton, NoticePositionBar, NoticeEditButton, NoticeSaveButton;
        public MirTextBox Notice;
        #endregion

        #region MembersPagePub
        public int MemberScrollIndex = 0, MembersShowCount = 1;
        public MirButton MembersUpButton, MembersDownButton, MembersPositionBar;
        public MirLabel MembersHeaderRank, MembersHeaderName, MembersHeaderStatus, MembersShowOffline;
        public MirButton MembersShowOfflineButton;
        public MirImageControl MembersShowOfflineStatus;
        public MirDropDownBox[] MembersRanks;
        public MirLabel[] MembersName, MembersStatus;
        public MirButton[] MembersDelete;
        public int MemberPageRows = 18;
        public bool MembersShowOfflinesetting = true;
        #endregion

        #region StatusPagePub
        public MirLabel StatusLevelLabel;
        public MirLabel StatusHeaders;
        public MirLabel StatusGuildName, StatusLevel, StatusMembers;
        public MirImageControl StatusExpBar;
        public MirLabel StatusExpLabel, RecruitMemberLabel;
        public MirTextBox MembersRecruitName;
        public MirButton RecruitMemberButton;
        #endregion

        #region StoragePagePub
        public MirLabel StorageGoldText;
        public MirButton StorageGoldAdd, StorageGoldRemove, StorageGoldIcon;
        public MirItemCell[] StorageGrid;
        public MirButton StorageUpButton, StorageDownButton, StoragePositionBar;
        public int StorageIndex = 1;
        #endregion

        #region RankPagePub

        public MirLabel RanksSelectTextR, RanksSelectTextL, PointsLeft;
        public MirTextBox RanksName;
        public MirImageControl[] RanksOptionsStatus;
        public MirButton[] RanksOptionsButtons;
        public MirLabel[] RanksOptionsTexts;
        public MirDropDownBox RanksSelectBox;
        public MirButton RanksSaveName, UpButton, DownButton, PositionBar;
        #endregion

        #region BuffPagePub
        #endregion

        private MirSkinProgressBar _statusExpProgress;
        private MirStatBadge _storageGoldBadge;

        #region GuildUI
        public GuildDialog()
        {
            const int w = 604, h = 478;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("行会管理", "Guild Management"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            BeforeDraw += (o, e) => RefreshInterface();

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };

            NoticeButton = UiKitSkin.CreateButton(this, new Point(c.X + 6, c.Y + 4), new Size(82, 23), UiKitSkin.L("行会公告", "Notice"), MirButtonVariant.Slim, () => LeftDialog(0));
            MembersButton = UiKitSkin.CreateButton(this, new Point(c.X + 92, c.Y + 4), new Size(82, 23), UiKitSkin.L("成员名单", "Members"), MirButtonVariant.Slim, () => LeftDialog(1));
            StorageButton = UiKitSkin.CreateButton(this, new Point(c.X + 178, c.Y + 4), new Size(82, 23), UiKitSkin.L("行会仓库", "Storage"), MirButtonVariant.Slim, () => LeftDialog(2));
            StorageButton.Visible = false;
            RankButton = UiKitSkin.CreateButton(this, new Point(c.X + 264, c.Y + 4), new Size(82, 23), UiKitSkin.L("职级权限", "Ranks"), MirButtonVariant.Slim, () => LeftDialog(3));
            RankButton.Visible = false;

            BuffButton = UiKitSkin.CreateButton(this, new Point(c.Right - 178, c.Y + 4), new Size(84, 23), UiKitSkin.L("行会增益", "Buffs"), MirButtonVariant.Slim, () => RightDialog(1));
            BuffButton.Visible = false;
            StatusButton = UiKitSkin.CreateButton(this, new Point(c.Right - 90, c.Y + 4), new Size(84, 23), UiKitSkin.L("行会总览", "Status"), MirButtonVariant.Slim, () => RightDialog(0));

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            // Left and right inset backdrops
            int panelY = c.Y + 32;
            int panelH = c.Height - 36;
            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 6, panelY), Size = new Size(346, panelH), NotControl = true };
            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 358, panelY), Size = new Size(c.Width - 364, panelH), NotControl = true };

            NoticeButton.UiKitSelected = true;
            StatusButton.UiKitSelected = true;

            #region NoticePageUI
            NoticePage = new MirImageControl()
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Size = new Size(342, panelH - 4),
                Location = new Point(c.X + 8, panelY + 2),
                Visible = true
            };
            Notice = new MirTextBox()
            {
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                Font = new Font(Settings.FontName, 8.5F),
                Enabled = false,
                Visible = true,
                Parent = NoticePage,
                Size = new Size(312, panelH - 44),
                Location = new Point(6, 6)
            };
            Notice.MultiLine();

            NoticeEditButton = UiKitSkin.CreateButton(NoticePage, new Point(8, panelH - 34), new Size(92, 22), UiKitSkin.L("编辑公告", "Edit Notice"), MirButtonVariant.Standard, () => EditNotice());
            NoticeEditButton.Visible = false;

            NoticeSaveButton = UiKitSkin.CreateButton(NoticePage, new Point(8, panelH - 34), new Size(92, 22), UiKitSkin.L("保存公告", "Save Notice"), MirButtonVariant.Accent, () => EditNotice());
            NoticeSaveButton.Visible = false;

            NoticeUpButton = UiKitSkin.CreateButton(NoticePage, new Point(322, 4), new Size(16, 16), "▲", MirButtonVariant.Slim, () =>
            {
                if (NoticeScrollIndex == 0) return;
                NoticeScrollIndex--;
                UpdateNotice();
                UpdateNoticeScrollPosition();
            });

            NoticeDownButton = UiKitSkin.CreateButton(NoticePage, new Point(322, panelH - 54), new Size(16, 16), "▼", MirButtonVariant.Slim, () =>
            {
                if (NoticeScrollIndex == Notice.MultiText.Length - 1) return;
                if (NoticeScrollIndex >= Notice.MultiText.Length - 25) NoticeScrollIndex--;
                NoticeScrollIndex++;
                UpdateNotice(true);
                UpdateNoticeScrollPosition();
            });

            NoticePositionBar = UiKitSkin.CreateButton(NoticePage, new Point(322, 22), new Size(16, 18), "", MirButtonVariant.Slim);
            NoticePositionBar.Movable = true;
            NoticePositionBar.Visible = true;
            NoticePositionBar.Sound = SoundList.None;
            NoticePositionBar.OnMoving += NoticePositionBar_OnMoving;

            NoticePage.KeyDown += NoticePanel_KeyDown;
            NoticePage.MouseWheel += NoticePanel_MouseWheel;
            #endregion

            #region MembersPageUI
            MembersPage = new MirImageControl()
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Size = new Size(342, panelH - 4),
                Location = new Point(c.X + 8, panelY + 2),
                Visible = false
            };
            MembersPageBase = new MirImageControl()
            {
                DrawImage = false,
                DrawControlTexture = false,
                Parent = MembersPage,
                Location = new Point(4, 2),
                Size = new Size(316, panelH - 36),
                Visible = true
            };
            MembersPageBase.MouseWheel += MembersPanel_MouseWheel;
            MembersPage.BeforeDraw += (o, e) => RequestUpdateMembers();

            _ = new MirSectionHeader
            {
                Parent = MembersPage,
                Location = new Point(4, 4),
                Size = new Size(314, 20),
                Text = UiKitSkin.L("职级           成员名称           状态", "Rank           Name               Status"),
            };

            MembersRanks = new MirDropDownBox[MemberPageRows];
            MembersName = new MirLabel[MemberPageRows];
            MembersStatus = new MirLabel[MemberPageRows];
            MembersDelete = new MirButton[MemberPageRows];

            for (int i = MembersRanks.Length - 1; i >= 0; i--)
            {
                int index = i;
                MembersRanks[i] = new MirDropDownBox()
                {
                    BackColour = i % 2 == 0 ? Color.FromArgb(200, 18, 16, 14) : Color.FromArgb(200, 24, 21, 18),
                    ForeColour = UiKitSkin.GoldTitleColour,
                    Parent = MembersPage,
                    Size = new Size(92, 16),
                    Location = new Point(6, 28 + (i * 16)),
                    Visible = false,
                    Enabled = false
                };
                MembersRanks[index].ValueChanged += (o, e) => OnNewRank(index, MembersRanks[index]._WantedIndex);
                MembersRanks[index].MouseWheel += MembersPanel_MouseWheel;
            }
            for (int i = 0; i < MembersName.Length; i++)
            {
                MembersName[i] = new MirLabel()
                {
                    BackColour = i % 2 == 0 ? Color.FromArgb(140, 18, 16, 14) : Color.FromArgb(140, 26, 22, 18),
                    ForeColour = UiKitSkin.WarmBodyColour,
                    OutLine = true,
                    Parent = MembersPage,
                    Size = new Size(106, 16),
                    Location = new Point(100, 28 + (i * 16)),
                    Visible = false,
                    Enabled = false,
                    Font = new Font(Settings.FontName, 7.5F)
                };
                MembersName[i].MouseWheel += MembersPanel_MouseWheel;
            }
            for (int i = 0; i < MembersStatus.Length; i++)
            {
                MembersStatus[i] = new MirLabel()
                {
                    BackColour = i % 2 == 0 ? Color.FromArgb(140, 18, 16, 14) : Color.FromArgb(140, 26, 22, 18),
                    ForeColour = UiKitSkin.PositiveColour,
                    OutLine = true,
                    Parent = MembersPage,
                    Size = new Size(90, 16),
                    Location = new Point(226, 28 + (i * 16)),
                    Visible = false,
                    Enabled = false,
                    Font = new Font(Settings.FontName, 7.5F)
                };
                MembersStatus[i].MouseWheel += MembersPanel_MouseWheel;
            }
            for (int i = 0; i < MembersDelete.Length; i++)
            {
                int index = i;
                MembersDelete[i] = UiKitSkin.CreateButton(MembersPage, new Point(208, 28 + (i * 16)), new Size(16, 16), "×", MirButtonVariant.Slim, () => DeleteMember(index));
                MembersDelete[index].Visible = false;
                MembersDelete[index].MouseWheel += MembersPanel_MouseWheel;
            }
            MembersUpButton = UiKitSkin.CreateButton(MembersPage, new Point(322, 4), new Size(16, 16), "▲", MirButtonVariant.Slim, () =>
            {
                if (MemberScrollIndex == 0) return;
                MemberScrollIndex--;
                UpdateMembers();
                UpdateMembersScrollPosition();
            });
            MembersDownButton = UiKitSkin.CreateButton(MembersPage, new Point(322, panelH - 54), new Size(16, 16), "▼", MirButtonVariant.Slim, () =>
            {
                if (MemberScrollIndex == MembersShowCount - MemberPageRows) return;
                MemberScrollIndex++;
                UpdateMembers();
                UpdateMembersScrollPosition();
            });

            MembersPositionBar = UiKitSkin.CreateButton(MembersPage, new Point(322, 22), new Size(16, 18), "", MirButtonVariant.Slim);
            MembersPositionBar.Movable = true;
            MembersPositionBar.Sound = SoundList.None;
            MembersPositionBar.OnMoving += MembersPositionBar_OnMoving;

            MembersShowOfflineButton = UiKitSkin.CreateButton(MembersPage, new Point(214, panelH - 32), new Size(106, 20),
                GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ShowOffline), MirButtonVariant.Slim, MembersShowOfflineSwitch);
            MembersShowOfflineButton.UiKitSelected = MembersShowOfflinesetting;
            MembersShowOfflineStatus = new MirImageControl { Parent = MembersPage, DrawImage = false, Visible = false, NotControl = true };
            MembersShowOffline = new MirLabel { Parent = MembersPage, Visible = false, NotControl = true };

            MembersPage.KeyDown += MembersPanel_KeyDown;
            MembersPage.MouseWheel += MembersPanel_MouseWheel;

            #endregion

            #region StatusDialogUI 
            int rightW = c.Width - 368;
            StatusPage = new MirImageControl()
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Size = new Size(rightW, panelH - 4),
                Location = new Point(c.X + 360, panelY + 2),
                Visible = true
            };
            StatusPageBase = new MirImageControl()
            {
                Parent = StatusPage,
                DrawImage = false,
                DrawControlTexture = false,
                Visible = true,
                Location = new Point(0, 0),
                Size = StatusPage.Size,
            };
            _ = new MirSectionHeader
            {
                Parent = StatusPage,
                Location = new Point(4, 4),
                Size = new Size(rightW - 8, 22),
                Text = UiKitSkin.L("行会档案与招新", "Guild Overview"),
            };

            StatusPage.BeforeDraw += (o, e) =>
            {
                if (MapControl.User == null || MapControl.User.GuildName == "")
                {
                    StatusGuildName.Text = UiKitSkin.L("未加入行会", "No Guild");
                    StatusLevel.Text = "-";
                    StatusMembers.Text = "0";
                }
                else
                {
                    StatusGuildName.Text = MapObject.User.GuildName;
                    StatusLevel.Text = $"Lv.{Level}";
                    StatusMembers.Text = string.Format("{0}{1}", MemberCount, MaxMembers == 0 ? "" : (" / " + MaxMembers.ToString()));
                }
                if (_statusExpProgress != null)
                {
                    float pct = MaxExperience > 0 ? Math.Clamp((float)(Experience / (double)MaxExperience), 0f, 1f) : 0f;
                    _statusExpProgress.Ratio = pct;
                    _statusExpProgress.LabelText = MaxExperience > 0 ? $"EXP {pct * 100f:0.0}%" : UiKitSkin.L("行会经验", "Guild EXP");
                }
                if (_storageGoldBadge != null)
                    _storageGoldBadge.Text = Gold.ToString("###,###,##0");
            };
            StatusHeaders = new MirLabel()
            {
                Location = new Point(8, 36),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Size = new Size(68, 20),
                Font = new Font(Settings.FontName, 8F),
                NotControl = true,
                Text = UiKitSkin.L("行会名称：", "Name:"),
                Visible = true,
                Parent = StatusPage,
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
            };
            _ = new MirLabel
            {
                Location = new Point(8, 64),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Size = new Size(68, 20),
                Font = new Font(Settings.FontName, 8F),
                NotControl = true,
                Text = UiKitSkin.L("行会等级：", "Level:"),
                Visible = true,
                Parent = StatusPage,
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
            };
            _ = new MirLabel
            {
                Location = new Point(8, 92),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Size = new Size(68, 20),
                Font = new Font(Settings.FontName, 8F),
                NotControl = true,
                Text = UiKitSkin.L("成员人数：", "Members:"),
                Visible = true,
                Parent = StatusPage,
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
            };
            StatusGuildName = new MirLabel()
            {
                Location = new Point(78, 36),
                Size = new Size(rightW - 86, 20),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                NotControl = true,
                Visible = true,
                Parent = StatusPage
            };
            StatusLevel = new MirLabel()
            {
                Location = new Point(78, 64),
                Size = new Size(rightW - 86, 20),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F),
                ForeColour = UiKitSkin.PositiveColour,
                OutLine = true,
                NotControl = true,
                Visible = true,
                Parent = StatusPage
            };
            StatusMembers = new MirLabel()
            {
                Location = new Point(78, 92),
                Size = new Size(rightW - 86, 20),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                Visible = true,
                Parent = StatusPage
            };

            _statusExpProgress = new MirSkinProgressBar
            {
                Parent = StatusPage,
                Style = MirProgressStyle.Standard,
                Tone = MirProgressTone.Gold,
                Location = new Point(8, 128),
                Size = new Size(rightW - 16, 18),
                Ratio = 0f,
                LabelText = "EXP 0%",
            };
            StatusExpBar = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            StatusExpLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };

            _storageGoldBadge = new MirStatBadge
            {
                Parent = StatusPage,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(8, 156),
                Size = new Size(rightW - 16, 22),
                PrimaryColour = UiKitSkin.GoldValueColour,
                Bold = true,
                Text = "0",
            };

            _ = new MirDivider { Parent = StatusPage, Location = new Point(8, 192), Size = new Size(rightW - 16, 6) };

            RecruitMemberLabel = new MirLabel()
            {
                Visible = true,
                Location = new Point(8, 206),
                NotControl = true,
                Parent = StatusPage,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Text = UiKitSkin.L("招收新成员：", "Recruit Member:"),
                Size = new Size(rightW - 16, 18)
            };
            var recruitInput = new MirSkinInput
            {
                Parent = StatusPage,
                Location = new Point(8, 228),
                Size = new Size(rightW - 16, 24),
                Placeholder = UiKitSkin.L("输入玩家名...", "Player name..."),
                MaxLength = 20,
            };
            MembersRecruitName = recruitInput.InnerTextBox;

            RecruitMemberButton = UiKitSkin.CreateButton(StatusPage, new Point(8, 258), new Size(rightW - 16, 24),
                UiKitSkin.L("发送行会邀请", "Invite to Guild"), MirButtonVariant.Accent, AddMember);

            #endregion

            #region StorageDialogUI 
            StoragePage = new MirImageControl()
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Size = new Size(342, panelH - 4),
                Location = new Point(c.X + 8, panelY + 2),
                Visible = false
            };
            StoragePageBase = new MirImageControl()
            {
                Visible = true,
                DrawImage = false,
                DrawControlTexture = false,
                Parent = StoragePage,
                Location = new Point(6, 6),
                Size = new Size(310, panelH - 44),
            };
            StoragePage.BeforeDraw += (o, e) =>
            {
                StorageGoldText.Text = UiKitSkin.L($"行会资金：{(Gold > 0 ? string.Format("{0:###,###,##0}", Gold) : "0")}", $"Guild Gold: {Gold:###,###,##0}");
                StorageGoldRemove.Visible = MyRankId == 0;
            };
            StorageGoldText = new MirLabel()
            {
                Parent = StoragePage,
                Size = new Size(180, 18),
                Location = new Point(8, panelH - 32),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldValueColour,
                OutLine = true,
                Visible = true,
                Text = "0",
                NotControl = true,
            };
            StorageGoldAdd = UiKitSkin.CreateButton(StoragePage, new Point(196, panelH - 34), new Size(58, 22), UiKitSkin.L("捐献", "Add"), MirButtonVariant.Slim, StorageAddGold);
            StorageGoldRemove = UiKitSkin.CreateButton(StoragePage, new Point(258, panelH - 34), new Size(58, 22), UiKitSkin.L("取出", "Take"), MirButtonVariant.Slim, StorageRemoveGold);

            StorageGrid = new MirItemCell[8 * 14];
            {
                for (int x = 0; x < 8; x++)
                {
                    for (int y = 0; y < 14; y++)
                    {
                        int idx = 8 * y + x;
                        StorageGrid[idx] = new MirItemCell
                        {
                            ItemSlot = idx,
                            GridType = MirGridType.GuildStorage,
                            Library = Libraries.Items,
                            Parent = StoragePage,
                            Size = new Size(36, 34),
                            Location = new Point(8 + x * 38, 8 + y * 36),
                        };
                        if (y > 7) StorageGrid[idx].Visible = false;
                        StorageGrid[idx].MouseWheel += StoragePanel_MouseWheel;
                    }
                }
            }

            StorageUpButton = UiKitSkin.CreateButton(StoragePage, new Point(322, 4), new Size(16, 16), "▲", MirButtonVariant.Slim, () =>
            {
                if (StorageIndex == 0) return;
                StorageIndex--;
                UpdateStorage();
                StorageUpdatePositionBar();
            });
            StorageDownButton = UiKitSkin.CreateButton(StoragePage, new Point(322, panelH - 54), new Size(16, 16), "▼", MirButtonVariant.Slim, () =>
            {
                if (StorageIndex >= 6) StorageIndex = 5;
                StorageIndex++;
                UpdateStorage();
                StorageUpdatePositionBar();
            });
            StoragePositionBar = UiKitSkin.CreateButton(StoragePage, new Point(322, 22), new Size(16, 18), "", MirButtonVariant.Slim);
            StoragePositionBar.Movable = true;
            StoragePositionBar.Visible = true;
            StoragePositionBar.Sound = SoundList.None;
            StoragePositionBar.OnMoving += StoragePositionBar_OnMoving;

            StoragePage.MouseWheel += StoragePanel_MouseWheel;
            StoragePageBase.MouseWheel += StoragePanel_MouseWheel;

            #endregion

            #region RankDialogUI
            RankPage = new MirImageControl()
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Size = new Size(342, panelH - 4),
                Location = new Point(c.X + 8, panelY + 2),
                Visible = false
            };
            RankPage.BeforeDraw += (o, e) => RequestUpdateMembers();
            RanksSelectTextL = new MirLabel()
            {
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EditRank),
                Location = new Point(16, 14),
                Size = new Size(140, 18),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Parent = RankPage,
                NotControl = true,
            };
            RanksSelectTextR = new MirLabel()
            {
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectRank),
                Location = new Point(176, 14),
                Size = new Size(140, 18),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Parent = RankPage,
                NotControl = true,
            };
            RanksSelectBox = new MirDropDownBox()
            {
                Parent = RankPage,
                Location = new Point(176, 36),
                Size = new Size(146, 20),
                ForeColour = UiKitSkin.WarmBodyColour,
                Visible = true,
                Enabled = true,
            };
            RanksSelectBox.ValueChanged += (o, e) => OnRankSelect(RanksSelectBox._WantedIndex);

            RanksName = UiKitSkin.CreateInputBox(RankPage, new Point(16, 36), new Size(146, 22), out _, maxLength: 20);
            RanksName.Enabled = false;
            RanksName.BeforeDraw += (o, e) => RanksName_BeforeDraw();
            RanksName.TextBox.KeyPress += RanksName_KeyPress;

            RanksSaveName = UiKitSkin.CreateButton(RankPage, new Point(108, panelH - 44), new Size(124, 24),
                UiKitSkin.L("保存职级名称", "Save Rank Name"), MirButtonVariant.Accent, RanksChangeName);
            RanksSaveName.Enabled = false;

            string[] Options = { "Edit ranks", "Recruit member", "Kick member", "Store item", "Retrieve item", "Alter alliance", "Change notice", "Activate Buff" };
            RanksOptionsButtons = new MirButton[8];
            RanksOptionsStatus = new MirImageControl[8];
            RanksOptionsTexts = new MirLabel[8];
            for (int i = 0; i < RanksOptionsButtons.Length; i++)
            {
                int index = i;
                int rx = i % 2 == 0 ? 16 : 176;
                int ry = 82 + (i / 2) * 38;
                RanksOptionsButtons[i] = UiKitSkin.CreateButton(RankPage, new Point(rx, ry), new Size(146, 24), Options[i], MirButtonVariant.Slim, () => SwitchRankOption(index));
                RanksOptionsButtons[i].Enabled = false;
                RanksOptionsStatus[i] = new MirImageControl { Parent = RankPage, DrawImage = false, Visible = false, NotControl = true };
                RanksOptionsTexts[i] = new MirLabel { Parent = RankPage, Visible = false, NotControl = true };
            }
            #endregion

            #region BuffDialogUI
            BuffPage = new MirImageControl()
            {
                Parent = this,
                DrawImage = false,
                DrawControlTexture = false,
                BackColour = Color.Transparent,
                Size = new Size(rightW, panelH - 4),
                Location = new Point(c.X + 360, panelY + 2),
                Visible = false
            };
            BuffPage.MouseWheel += BuffsPanel_MouseWheel;

            Buffs = new GuildBuffButton[8];
            for (byte i = 0; i < Buffs.Length; i++)
            {
                byte Id = i;
                Buffs[i] = new GuildBuffButton { Parent = BuffPage, Visible = true, Location = new Point(4, 27 + (i * 38)), Id = Id };
                Buffs[i].Click += (o, e) => RequestBuff(Id);
                Buffs[i].MouseWheel += BuffsPanel_MouseWheel;
            }

            PointsLeft = new MirLabel
            {
                DrawFormat = TextFormatFlags.HorizontalCenter,
                Parent = BuffPage,
                Location = new Point(10, 4),
                Size = new Size(rightW - 20, 18),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                NotControl = true
            };

            UpButton = UiKitSkin.CreateButton(BuffPage, new Point(rightW - 20, 24), new Size(16, 16), "▲", MirButtonVariant.Slim, () =>
            {
                if (StartIndex == 0) return;
                StartIndex--;
                UpdatePositionBar();
                RefreshInterface();
            });
            DownButton = UiKitSkin.CreateButton(BuffPage, new Point(rightW - 20, panelH - 36), new Size(16, 16), "▼", MirButtonVariant.Slim, () =>
            {
                if (GuildBuffInfos.Count < 8) return;
                if (StartIndex == GuildBuffInfos.Count - 8) return;
                StartIndex++;
                UpdatePositionBar();
                RefreshInterface();
            });
            PositionBar = UiKitSkin.CreateButton(BuffPage, new Point(rightW - 20, 42), new Size(16, 18), "", MirButtonVariant.Slim);
            PositionBar.Movable = true;
            PositionBar.Sound = SoundList.None;
            PositionBar.OnMoving += PositionBar_OnMoving;
            PositionBar.MouseUp += (o, e) => RefreshInterface();
            #endregion

            // Footer
            _ = UiKitSkin.CreateButton(this, new Point(f.Right - 86, f.Y + 1), new Size(82, 22),
                UiKitSkin.L("关 闭", "Close"), MirButtonVariant.Standard, Hide);
        }
        #endregion

        public void RequestBuff(byte Id)
        {
            if ((Id + StartIndex) > GuildBuffInfos.Count) return;
            GuildBuffInfo BuffInfo = GuildBuffInfos[Id + StartIndex];
            if (BuffInfo == null) return;
            GuildBuff Buff = FindGuildBuff(BuffInfo.Id);
            if (Buff == null)
            {
                string Error = "";
                if (GameScene.Scene.GuildDialog.SparePoints < BuffInfo.PointsRequirement)
                    Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InsufficientPointsAvailable);
                if (GameScene.Scene.GuildDialog.Level < BuffInfo.LevelRequirement)
                    Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildLevelTooLow);
                if (!GameScene.Scene.GuildDialog.GetMyOptions().HasFlag(GuildRankOptions.CanActivateBuff))
                    Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildRankNoBuffActivation);
                if (Error != "")
                {
                    MirMessageBox messageBox = new MirMessageBox(Error);
                    messageBox.Show();
                    return;
                }
                if (CMain.Time < LastRequest + 100) return;
                LastRequest = CMain.Time;
                Network.Enqueue(new C.GuildBuffUpdate { Action = 1, Id = BuffInfo.Id });
            }
            else
            {
                string Error = "";
                if (Buff.Active)
                    Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.BuffIsActive);
                if (GameScene.Scene.GuildDialog.Gold < BuffInfo.ActivationCost)
                    Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildFundsInsufficient);
                if (!GameScene.Scene.GuildDialog.GetMyOptions().HasFlag(GuildRankOptions.CanActivateBuff))
                    Error = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GuildRankNoBuffActivation);
                if (Error != "")
                {
                    MirMessageBox messageBox = new MirMessageBox(Error);
                    messageBox.Show();
                    return;
                }
                if (CMain.Time < LastRequest + 100) return;
                LastRequest = CMain.Time;
                Network.Enqueue(new C.GuildBuffUpdate { Action = 2, Id = BuffInfo.Id });
            }
        }

        public GuildBuff FindGuildBuff(int Index)
        {
            for (int i = 0; i < EnabledBuffs.Count; i++)
            {
                if ((EnabledBuffs[i] != null) && (EnabledBuffs[i].Id == Index))
                    return EnabledBuffs[i];
            }
            return null;
        }

        private void UpdatePositionBar()
        {
            int h = 277 - PositionBar.Size.Height;
            h = (int)((h / (float)(GuildBuffInfos.Count - 8)) * StartIndex);
            PositionBar.Location = new Point(203, 39 + h);
        }

        private void PositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            const int x = 203;
            int y = PositionBar.Location.Y;
            if (y >= 296) y = 296;
            if (y < 39) y = 39;

            int h = 277 - PositionBar.Size.Height;
            h = (int)Math.Round(((y - 39) / (h / (float)(GuildBuffInfos.Count - 8))));
            PositionBar.Location = new Point(x, y);
            if (h == StartIndex) return;
            StartIndex = h;
            RefreshInterface();
        }

        private void BuffsPanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (StartIndex == 0 && count >= 0) return;
            if (StartIndex == (GuildBuffInfos.Count - 8) && count <= 0) return;
            StartIndex -= count > 0 ? 1 : -1;
            if (GuildBuffInfos.Count <= 8) StartIndex = 0;
            UpdatePositionBar();
            RefreshInterface();
        }

        public void RefreshInterface()
        {
            if (StartIndex < 0) StartIndex = 0;

            if (GuildBuffInfos.Count == 0) BuffButton.Visible = false;
            else BuffButton.Visible = true;

            if (MapObject.User.GuildName == "")
            {
                Hide();
                return;
            }
            else
            {
                PointsLeft.Text = GameScene.Scene.GuildDialog.SparePoints.ToString();
                for (int i = 0; i < Buffs.Length; i++)
                {
                    if ((StartIndex + i) > GuildBuffInfos.Count - 1)
                    {
                        Buffs[i].Visible = false;
                        continue;
                    }
                    GuildBuffInfo BuffInfo = GuildBuffInfos[i + StartIndex];
                    if (BuffInfo == null)
                    {
                        Buffs[i].Visible = false;
                        continue;
                    }
                    Buffs[i].Visible = true;
                    GuildBuff Buff = FindGuildBuff(BuffInfo.Id);
                    Buffs[i].Name.Text = BuffInfo.Name;
                    Buffs[i].Icon.Index = BuffInfo.Icon;

                    if (Buff == null)
                    {
                        if (BuffInfo.LevelRequirement > GameScene.Scene.GuildDialog.Level)
                        {
                            Buffs[i].Info.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.InsufficientLevel);
                            Buffs[i].Info.ForeColour = Color.Red;
                            Buffs[i].Icon.Index += 2;
                        }
                        else
                        {
                            Buffs[i].Info.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Available);
                            Buffs[i].Info.ForeColour = Buffs[i].Name.ForeColour;
                            Buffs[i].Icon.Index += 2;
                        }
                        Buffs[i].Obtained.Text = "";
                    }
                    else
                    {
                        if (BuffInfo.TimeLimit > 0)
                        {
                            if (Buff.Active)
                                Buffs[i].Info.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CountingDown);
                            else
                                Buffs[i].Info.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Expired);
                        }
                        else
                            Buffs[i].Info.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Obtained);
                        Buffs[i].Info.ForeColour = Buffs[i].Name.ForeColour;
                        if (Buff.Active)
                        {
                            Buffs[i].Obtained.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Active);
                            Buffs[i].Icon.Index += 1;
                        }
                        else
                            Buffs[i].Obtained.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Inactive);
                    }
                }
            }
        }

        public GuildBuffInfo FindGuildBuffInfo(int Index)
        {
            if (!RequestedList)
            {
                RequestGuildBuffList();
            }
            for (int i = 0; i < GuildBuffInfos.Count; i++)
            {
                if (GuildBuffInfos[i].Id == Index)
                    return GuildBuffInfos[i];
            }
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
                if ((buff.Info == null) || (!buff.Active)) continue;

                stats.Add(buff.Info.Stats);
            }

            foreach (var val in stats.Values)
            {
                var c = val.Value < 0 ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Decreases) : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Increases);

                var txt = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ValueByOwnerPercent), c, val.Key, val.Value, val.Key.ToString().Contains("Percent") ? "%" : "");

                text += txt;
            }

            ActiveStats = text;
        }

        public void CreateHintLabel(byte Id)
        {
            GameScene.Scene.GuildBuffLabel = new Client.MirUi.MirUiKitTooltipBox
            {
                Parent = GameScene.Scene,
                BoxOpacity = 0.96f,
            };
            if (Id + StartIndex > GuildBuffInfos.Count) return;

            GuildBuffInfo Buff = GuildBuffInfos[Id + StartIndex];
            if (Buff == null) return;
            MirLabel HintName = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.White,
                Location = new Point(4, 4),
                OutLine = true,
                Parent = GameScene.Scene.GuildBuffLabel,
                Text = Buff.Name
            };

            GameScene.Scene.GuildBuffLabel.Size = new Size(Math.Max(GameScene.Scene.GuildBuffLabel.Size.Width, HintName.DisplayRectangle.Right + 4),
                Math.Max(GameScene.Scene.GuildBuffLabel.Size.Height, HintName.DisplayRectangle.Bottom));

            string ReqText = "";
            if (Buff.LevelRequirement > 0)
            {
                ReqText += GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MinimumGuildLevel) + Buff.LevelRequirement.ToString();
            }
            if (Buff.PointsRequirement > 0)
            {
                if (ReqText != "") ReqText += "\n";
                ReqText += GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PointsRequired) + Buff.PointsRequirement.ToString();
            }
            if (Buff.ActivationCost > 0)
            {
                if (ReqText != "") ReqText += "\n";
                ReqText += GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ActivationCostGold), Buff.ActivationCost.ToString());
                //if (ReqText != "") ReqText += "\n";
            }


            MirLabel RequiredLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.White,
                Location = new Point(4, GameScene.Scene.GuildBuffLabel.DisplayRectangle.Bottom),
                OutLine = true,
                Parent = GameScene.Scene.GuildBuffLabel,
                Text = ReqText
            };
            GameScene.Scene.GuildBuffLabel.Size = new Size(Math.Max(GameScene.Scene.GuildBuffLabel.Size.Width, RequiredLabel.DisplayRectangle.Right + 4),
                Math.Max(GameScene.Scene.GuildBuffLabel.Size.Height, RequiredLabel.DisplayRectangle.Bottom));

            //code to dispay the buffs duration
            if (Buff.TimeLimit > 0)
            {
                GuildBuff activeBuff = FindGuildBuff(Buff.Id);

                string text = "";

                if (activeBuff != null && activeBuff.Active)
                {
                    text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TimeRemainingMinutes), activeBuff.ActiveTimeRemaining);
                }
                else
                {
                    text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BuffLengthMinutes), Buff.TimeLimit.ToString());
                }
                MirLabel TimeLabel = new MirLabel
                {
                    AutoSize = true,
                    ForeColour = Color.White,
                    Location = new Point(4, GameScene.Scene.GuildBuffLabel.DisplayRectangle.Bottom),
                    OutLine = true,
                    Parent = GameScene.Scene.GuildBuffLabel,
                    Text = text
                };
                GameScene.Scene.GuildBuffLabel.Size = new Size(Math.Max(GameScene.Scene.GuildBuffLabel.Size.Width, TimeLabel.DisplayRectangle.Right + 4),
                    Math.Max(GameScene.Scene.GuildBuffLabel.Size.Height, TimeLabel.DisplayRectangle.Bottom));
            }


            //code to display the buff's effect
            MirLabel InfoLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.White,
                Location = new Point(4, GameScene.Scene.GuildBuffLabel.DisplayRectangle.Bottom),
                OutLine = true,
                Parent = GameScene.Scene.GuildBuffLabel,
                Text = Buff.ShowStats()
            };
            GameScene.Scene.GuildBuffLabel.Size = new Size(Math.Max(GameScene.Scene.GuildBuffLabel.Size.Width, InfoLabel.DisplayRectangle.Right + 4),
                Math.Max(GameScene.Scene.GuildBuffLabel.Size.Height, InfoLabel.DisplayRectangle.Bottom));

        }

        #region ButtonResets
        public void ResetButtonStats()
        {
            if (MyOptions.HasFlag(GuildRankOptions.CanRetrieveItem) || MyOptions.HasFlag(GuildRankOptions.CanStoreItem))
                StorageButton.Visible = true;
            else
                StorageButton.Visible = false;

            if (MyOptions.HasFlag(GuildRankOptions.CanChangeRank))
                RankButton.Visible = true;
            else
                RankButton.Visible = false;

            if (MyOptions.HasFlag(GuildRankOptions.CanChangeNotice))
                NoticeEditButton.Visible = true;
            else
                NoticeEditButton.Visible = false;

            BuffButton.Visible = true;
        }
        #endregion

        #region NoticeDialogCode
        #region NoticeButtonStates
        public void EditNotice()
        {
            if (Notice.Enabled == false)
            {
                Notice.Enabled = true;
                Notice.SetFocus();
                NoticeEditButton.Visible = false;
                NoticeSaveButton.Visible = true;
            }
            else
            {
                Notice.Enabled = false;
                NoticeEditButton.Index = 560;
                NoticeEditButton.Visible = true;
                NoticeSaveButton.Visible = false;
                Network.Enqueue(new C.EditGuildNotice() { notice = Notice.MultiText.ToList() });
            }
        }
        public void NoticeChange(List<string> newnotice)
        {
            NoticeEditButton.Index = 560;
            Notice.Enabled = false;
            NoticeScrollIndex = 0;
            Notice.Text = "";
            Notice.MultiText = newnotice.ToArray();
            NoticeChanged = false;
            UpdateNotice();
        }
        #endregion

        #region AssholeNoticeScroller
        public void UpdateNotice(bool forward = false)
        {
            int NoticeScrollerIndex = NoticeScrollIndex;

            if (forward) NoticeScrollerIndex += 24;

            if (NoticeScrollerIndex >= Notice.MultiText.Length) NoticeScrollerIndex = Notice.MultiText.Length - 24;
            if (NoticeScrollerIndex < 0) NoticeScrollerIndex = 0;
            if (Notice.MultiText.Length != 0)
            {
                Notice.TextBox.SelectionLength = 1;
                Notice.TextBox.SelectionStart = Notice.TextBox.GetFirstCharIndexFromLine(NoticeScrollerIndex);
                Notice.TextBox.ScrollToCaret();
            }
        }

        private void UpdateNoticeScrollPosition()
        {
            int interval = 289 / (Notice.MultiText.Length - 25);

            int x = 337;
            int y = 16 + (NoticeScrollIndex * interval);

            if (y >= NoticeDownButton.Location.Y - 20) y = NoticeDownButton.Location.Y - 20;
            if (y <= 16) y = 16;

            NoticePositionBar.Location = new Point(x, y);
        }

        void NoticePositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            //int x = 337;
            int y = NoticePositionBar.Location.Y;
            int TempIndex = 0;
            bool forward;

            if (y < 16) y = 16;

            int location = y - 16;
            int interval = 289 / (Notice.MultiText.Length - 25);

            double yPoint = location / interval;

            TempIndex = Convert.ToInt16(Math.Floor(yPoint));

            if (NoticeScrollIndex < TempIndex)
            {
                forward = true;
                NoticeScrollIndex = Convert.ToInt16(Math.Floor(yPoint));
            }
            else
            {
                forward = false;
                NoticeScrollIndex = Convert.ToInt16(Math.Floor(yPoint));
            }

            if (NoticeScrollIndex >= Notice.MultiText.Length - 25) NoticeScrollIndex = Notice.MultiText.Length - 25;
            if (NoticeScrollIndex <= 0) NoticeScrollIndex = 0;

            UpdateNotice(forward);

            UpdateNoticeScrollPosition();
        }
        private void NoticePanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (NoticeScrollIndex == 0 && count >= 0) return;
            if (NoticeScrollIndex == Notice.MultiText.Length - 25 && count <= 0) return;

            if (count > 0)
            {
                NoticeScrollIndex--;
                UpdateNotice();
            }
            else
            {
                NoticeScrollIndex++;
                UpdateNotice(true);
            }


            UpdateNoticeScrollPosition();
        }

        private void NoticePanel_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Up:
                    if (NoticeScrollIndex == 0) break;
                    if (NoticeScrollIndex >= 25) NoticeScrollIndex -= 24;
                    NoticeScrollIndex--;
                    break;
                case Keys.Home:
                    if (NoticeScrollIndex == 0) break;
                    NoticeScrollIndex = 0;
                    break;
                case Keys.Down:
                    if (NoticeScrollIndex == Notice.MultiText.Length - 1) break;
                    if (NoticeScrollIndex < 25) NoticeScrollIndex = 24;
                    NoticeScrollIndex++;
                    break;
                case Keys.End:
                    if (NoticeScrollIndex == Notice.MultiText.Length - 1) break;
                    NoticeScrollIndex = Notice.MultiText.Length - 1;
                    break;
                case Keys.PageUp:
                    if (NoticeScrollIndex == 0) break;
                    NoticeScrollIndex -= 25;
                    break;
                case Keys.PageDown:
                    if (NoticeScrollIndex == Notice.MultiText.Length - 25) break;
                    NoticeScrollIndex += 25;
                    break;
                default:
                    return;
            }
            UpdateNotice();
            e.Handled = true;
        }
        #endregion
        #endregion

        #region MembersDialogCode
        public void NewMembersList(List<GuildRank> NewRanks)
        {
            Ranks = NewRanks;
            MemberCount = CountMembers(Ranks);
            MembersChanged = false;
            RefreshMemberList();
        }
        private int CountMembers(List<GuildRank> ranks)
        {
            if (ranks == null) return 0;
            int total = 0;
            for (int i = 0; i < ranks.Count; i++)
            {
                if (ranks[i] != null && ranks[i].Members != null)
                    total += ranks[i].Members.Count;
            }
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
                    int index = i;
                    Ranks[i].Index = index;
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
            if (RankNames.Count < 255)
                RanksSelectBox.Items.Add("Add New");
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
            MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConfirmChangeRank), MembersName[Index].Text, Ranks[SelectedIndex].Name), MirMessageBoxButtons.YesNo);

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
            if (MembersName[Index].Text == MapControl.User.Name) return;
            if (LastGuildMsg > CMain.Time) return;
            MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConfirmKickPlayer), MembersName[Index].Text), MirMessageBoxButtons.YesNo);

            messageBox.YesButton.Click += (o, a) =>
            {
                Network.Enqueue(new C.EditGuildMember { ChangeType = 1, Name = MembersName[Index].Text });
                LastGuildMsg = CMain.Time + 5000;
            };
            messageBox.Show();
        }

        public void UpdateMembers()
        {
            MembersShowCount = 0;
            for (int i = 0; i < Ranks.Count; i++)
                for (int j = 0; j < Ranks[i].Members.Count; j++)
                {
                    if (MembersShowOfflinesetting || Ranks[i].Members[j].Online) MembersShowCount++;
                }
            if (MembersShowCount < MemberPageRows)
                MemberScrollIndex = 0;


            for (int i = 0; i < MembersRanks.Length; i++)
            {
                if (MembersShowCount > i)
                {
                    MembersRanks[i].Visible = true;
                }
                else
                    MembersRanks[i].Visible = false;
            }
            for (int i = 0; i < MembersName.Length; i++)
            {
                if (MembersShowCount > i)
                    MembersName[i].Visible = true;
                else
                    MembersName[i].Visible = false;
            }
            for (int i = 0; i < MembersStatus.Length; i++)
            {
                if (MembersShowCount > i)
                    MembersStatus[i].Visible = true;
                else
                    MembersStatus[i].Visible = false;
            }
            for (int i = 0; i < MembersDelete.Length; i++)
            {
                MembersDelete[i].Visible = false;
            }
            if (MyOptions.HasFlag(GuildRankOptions.CanRecruit))
            {
                RecruitMemberButton.Visible = true;
                MembersRecruitName.Visible = true;
                RecruitMemberLabel.Visible = true;
            }
            else
            {
                RecruitMemberButton.Visible = false;
                MembersRecruitName.Visible = false;
                RecruitMemberLabel.Visible = false;
            }

            int Offset = 0;
            int RowCount = 0;
            DateTime now = CMain.Now;
            for (int i = 0; i < Ranks.Count; i++)
                for (int j = 0; j < Ranks[i].Members.Count; j++)
                {
                    if (Offset < MemberScrollIndex)
                    {
                        if ((MembersShowOfflinesetting) || (Ranks[i].Members[j].Online))
                            Offset++;
                    }
                    else
                    {

                        if ((!MembersShowOfflinesetting) && (Ranks[i].Members[j].Online == false)) continue;
                        if ((MyOptions.HasFlag(GuildRankOptions.CanChangeRank)) && (Ranks[i].Index >= MyRankId))
                            MembersRanks[RowCount].Enabled = true;
                        else
                            MembersRanks[RowCount].Enabled = false;
                        if ((MyOptions.HasFlag(GuildRankOptions.CanKick)) && (Ranks[i].Index >= MyRankId) && (Ranks[i].Members[j].Name != MapControl.User.Name)/* && (Ranks[i].Index != 0)*/)
                            MembersDelete[RowCount].Visible = true;
                        else
                            MembersDelete[RowCount].Visible = false;
                        MembersRanks[RowCount].SelectedIndex = Ranks[i].Index;
                        MembersName[RowCount].Text = Ranks[i].Members[j].Name;
                        if (Ranks[i].Members[j].Online)
                            MembersStatus[RowCount].ForeColour = Color.LimeGreen;
                        else
                            MembersStatus[RowCount].ForeColour = Color.White;
                        TimeSpan Diff = now - Ranks[i].Members[j].LastLogin.ToLocalTime();
                        string text;
                        if (Ranks[i].Members[j].Online)
                            text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Online);
                        else
                        {
                            switch (Diff.Days)
                            {
                                case 0:
                                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Today);
                                    break;
                                case 1:
                                    text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Yesterday);
                                    break;
                                default:
                                    text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.DaysAgo), Diff.Days);
                                    break;
                            }
                        }
                        MembersStatus[RowCount].Text = text;
                        RowCount++;
                        if (RowCount > MemberPageRows - 1) return;
                    }
                }
        }
        public void MembersShowOfflineSwitch()
        {
            MembersShowOfflinesetting = !MembersShowOfflinesetting;
            MembersShowOfflineStatus.Visible = MembersShowOfflinesetting;
            if (MembersShowOfflineButton != null)
                MembersShowOfflineButton.UiKitSelected = MembersShowOfflinesetting;
            UpdateMembers();
        }
        public void MembersPositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int x = 337;
            int y = MembersPositionBar.Location.Y;

            if (y >= MembersDownButton.Location.Y - 20) y = MembersDownButton.Location.Y - 20;
            if (y < 16) y = 16;

            int location = y - 16;
            int interval = 289 / (MembersShowCount - MemberPageRows);

            double yPoint = location / interval;

            MemberScrollIndex = Convert.ToInt16(Math.Floor(yPoint));
            if (MemberScrollIndex > MembersShowCount - MemberPageRows) MemberScrollIndex = MembersShowCount - MemberPageRows;
            if (MemberScrollIndex <= 0) MemberScrollIndex = 0;

            UpdateMembers();

            MembersPositionBar.Location = new Point(x, y);
        }
        private void UpdateMembersScrollPosition()
        {
            int interval = 289 / (MembersShowCount - MemberPageRows);

            int x = 337;
            int y = 16 + (MemberScrollIndex * interval);

            if (y >= MembersDownButton.Location.Y - 20) y = MembersDownButton.Location.Y - 20;
            if (y <= 16) y = 16;

            MembersPositionBar.Location = new Point(x, y);
        }
        private void MembersPanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (MemberScrollIndex == 0 && count >= 0) return;
            if (MemberScrollIndex == MembersShowCount - MemberPageRows && count <= 0) return;
            MemberScrollIndex -= count > 0 ? 1 : -1;
            UpdateMembers();
            UpdateMembersScrollPosition();
        }

        private void MembersPanel_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Up:
                    if (MemberScrollIndex == 0) break;
                    MemberScrollIndex--;
                    break;
                case Keys.Home:
                    if (MemberScrollIndex == 0) break;
                    MemberScrollIndex = 0;
                    break;
                case Keys.Down:
                    if (MembersShowCount < MemberPageRows) break;
                    if (MemberScrollIndex == MembersShowCount - MemberPageRows) break;
                    MemberScrollIndex++;
                    break;
                case Keys.End:
                    if (MembersShowCount < MemberPageRows) break;
                    if (MemberScrollIndex == MembersShowCount - MemberPageRows) break;
                    MemberScrollIndex = MembersShowCount - MemberPageRows;
                    break;
                case Keys.PageUp:
                    if (MemberScrollIndex == 0) break;
                    MemberScrollIndex -= 25;
                    if (MemberScrollIndex < 0) MemberScrollIndex = 0;
                    break;
                case Keys.PageDown:
                    if (MembersShowCount < MemberPageRows) break;
                    if (MemberScrollIndex == MembersShowCount - 25) break;
                    MemberScrollIndex += 25;
                    if (MemberScrollIndex > (MembersShowCount - MemberPageRows)) MemberScrollIndex = MembersShowCount - MemberPageRows;
                    break;
                default:
                    return;
            }
            UpdateMembers();
            UpdateMembersScrollPosition();
            e.Handled = true;
        }
        #endregion

        #region StatusDialogCode
        private void StatusExpBar_BeforeDraw(object sender, EventArgs e)
        {
            if (GameScene.Scene.GuildDialog.MaxExperience == 0)
            {
                StatusExpLabel.Text = "";
                return;
            }
            if (StatusExpBar.Library == null) return;

            StatusExpBar.Library.Draw(424, StatusExpBar.DisplayLocation, new Size(260, 22), Color.White);

            double percent = GameScene.Scene.GuildDialog.Experience / (double)GameScene.Scene.GuildDialog.MaxExperience;
            StatusExpLabel.Text = string.Format("{0:#0.##%}", percent);
            if (percent > 1) percent = 1;
            if (percent <= 0) return;
            Rectangle section = new Rectangle
            {
                Size = new Size((int)((260 - 3) * percent), 22)
            };

            StatusExpBar.Library.Draw(StatusExpBar.Index, section, StatusExpBar.DisplayLocation, Color.White, false);

        }
        #endregion

        #region RankDialogCode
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
                    if (Ranks[i].Name == New.Name)
                    {
                        Ranks[i] = New;
                    }
                    else
                    {
                        Ranks[i] = New;
                        RefreshMemberList();
                    }
                }
            UpdateRanks();
        }
        public void UpdateRanks()
        {
            if ((RanksSelectBox.SelectedIndex == -1) || (Ranks[RanksSelectBox.SelectedIndex].Index < MyRankId))
            {
                for (int i = 0; i < RanksOptionsButtons.Length; i++)
                    RanksOptionsButtons[i].Enabled = false;
                for (int i = 0; i < RanksOptionsStatus.Length; i++)
                    RanksOptionsStatus[i].Enabled = false;
                if (RanksSelectBox.SelectedIndex == -1)
                    for (int i = 0; i < RanksOptionsStatus.Length; i++)
                        RanksOptionsStatus[i].Visible = false;
                LastRankNameChange = long.MaxValue;
                RanksName.Text = "";
                return;
            }
            RanksName.Text = Ranks[RanksSelectBox.SelectedIndex].Name;
            if (Ranks[RanksSelectBox.SelectedIndex].Index >= MyRankId)
                LastRankNameChange = 0;
            else
                LastRankNameChange = long.MaxValue;
            for (int i = 0; i < RanksOptionsStatus.Length; i++)
            {
                bool active = Ranks[RanksSelectBox.SelectedIndex].Options.HasFlag((GuildRankOptions)(1 << i));
                RanksOptionsStatus[i].Visible = active;
                RanksOptionsButtons[i].UiKitSelected = active;
                RanksOptionsButtons[i].UiKitActive = active;
                RanksOptionsButtons[i].Enabled = Ranks[RanksSelectBox.SelectedIndex].Index >= MyRankId;
            }
        }
        public void OnRankSelect(int Index)
        {
            if (Index < Ranks.Count)
                RanksSelectBox.SelectedIndex = Index;
            else
            {
                if (Ranks.Count == 255) return;
                if (LastGuildMsg > CMain.Time) return;
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ConfirmCreateNewRank), MirMessageBoxButtons.YesNo);
                messageBox.YesButton.Click += (o, a) =>
                {
                    Network.Enqueue(new C.EditGuildMember { ChangeType = 4, RankName = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.RankTitle), Ranks.Count - 1) });
                    LastGuildMsg = CMain.Time + 5000;
                };
                messageBox.Show();
            }
            UpdateRanks();
        }
        public void SwitchRankOption(int OptionIndex)
        {
            if ((RanksSelectBox.SelectedIndex == -1) || (RanksSelectBox.SelectedIndex >= Ranks.Count)) return;
            if (LastGuildMsg > CMain.Time) return;
            Network.Enqueue(new C.EditGuildMember { ChangeType = 5, RankIndex = (byte)Ranks[RanksSelectBox.SelectedIndex].Index, RankName = OptionIndex.ToString(), Name = RanksOptionsStatus[OptionIndex].Visible ? "false" : "true" });
            LastGuildMsg = CMain.Time + 300;
        }
        public void RanksChangeName()
        {
            if (!string.IsNullOrEmpty(RanksName.Text))
            {
                Network.Enqueue(new C.EditGuildMember { ChangeType = 3, RankIndex = (byte)Ranks[RanksSelectBox.SelectedIndex].Index, RankName = RanksName.Text });
                LastRankNameChange = CMain.Time + 5000;
                RanksName.Enabled = false;
            }
        }
        public void RanksName_KeyPress(object sender, KeyPressEventArgs e)
        {
            switch (e.KeyChar)
            {
                case (char)'\\':
                    e.Handled = true;
                    break;
                case (char)Keys.Enter:
                    e.Handled = true;
                    RanksChangeName();
                    break;
                case (char)Keys.Escape:
                    e.Handled = true;
                    UpdateRanks();
                    break;
            }
        }

        public void RanksName_BeforeDraw()
        {
            if (LastRankNameChange < CMain.Time)
            {
                RanksName.Enabled = true;
                RanksSaveName.Enabled = true;
            }
            else
            {
                RanksName.Enabled = false;
                RanksSaveName.Enabled = false;
            }
        }

        #endregion

        #region StorageCode

        public void StoragePositionBar_OnMoving(object sender, MouseEventArgs e)
        {
            int x = 337;
            int y = StoragePositionBar.Location.Y;

            if (y >= StorageDownButton.Location.Y - 20) y = StorageDownButton.Location.Y - 20;
            if (y < 16) y = 16;

            int location = y - 16;
            int interval = 289 / 8;

            double yPoint = location / interval;

            StorageIndex = Convert.ToInt16(Math.Floor(yPoint));
            if (StorageIndex > 6) StorageIndex = 6;
            if (StorageIndex <= 0) StorageIndex = 0;
            UpdateStorage();

            StoragePositionBar.Location = new Point(x, y);
        }

        private void StoragePanel_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (StorageIndex == 0 && count >= 0) return;
            if (StorageIndex == 6 && count <= 0) return;

            StorageIndex -= count;

            if (StorageIndex < 0) StorageIndex = 0;
            if (StorageIndex > 6) StorageIndex = 6;

            UpdateStorage();

            StorageUpdatePositionBar();
        }

        private void StorageUpdatePositionBar()
        {

            int interval = 289 / 6;

            int x = 337;
            int y = 16 + (StorageIndex * interval);

            if (y >= StorageDownButton.Location.Y - 20) y = StorageDownButton.Location.Y - 20;
            if (y <= 16) y = 16;

            StoragePositionBar.Location = new Point(x, y);
        }

        public void UpdateStorage()
        {
            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 14; y++)
                {
                    int idx = 8 * y + x;
                    if (StorageIndex <= y && (y < StorageIndex + 8))
                    {
                        StorageGrid[idx].Location = new Point(x * 35 + 31 + x, (y - StorageIndex) * 35 + 20 + (y - StorageIndex));
                        StorageGrid[idx].Visible = true;
                    }
                    else
                        StorageGrid[idx].Visible = false;
                }
            }
        }

        public void StorageAddGold()
        {
            if (LastGuildMsg > CMain.Time) return;
            MirAmountBox amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Deposit), 116, GameScene.Gold);

            amountBox.OKButton.Click += (o, a) =>
            {
                if (amountBox.Amount <= 0) return;
                LastGuildMsg = CMain.Time + 100;
                Network.Enqueue(new C.GuildStorageGoldChange
                {
                    Type = 0,
                    Amount = amountBox.Amount,
                });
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
                Network.Enqueue(new C.GuildStorageGoldChange
                {
                    Type = 1,
                    Amount = amountBox.Amount,
                });
            };

            amountBox.Show();
        }
        #endregion

        #region UpdateNotice
        public void RequestUpdateNotice()
        {
            if ((NoticeChanged) && (LastNoticeRequest < CMain.Time))
            {
                LastNoticeRequest = CMain.Time + 5000;
                Network.Enqueue(new C.RequestGuildInfo() { Type = 0 });
            }
        }
        public void RequestUpdateMembers()
        {
            if ((MembersChanged) && (LastMemberRequest < CMain.Time))
            {
                LastMemberRequest = CMain.Time + 5000;
                Network.Enqueue(new C.RequestGuildInfo() { Type = 1 });
            }
        }
        #endregion

        #region NoticeDialogPages
        public void RightDialog(byte Rpageid)
        {
            StatusPage.Visible = false;
            BuffPage.Visible = false;

            StatusButton.UiKitSelected = false;
            BuffButton.UiKitSelected = false;

            switch (Rpageid)
            {
                case 0:
                    StatusPage.Visible = true;
                    StatusButton.UiKitSelected = true;
                    break;
                case 1:
                    BuffPage.Visible = true;
                    BuffButton.UiKitSelected = true;
                    break;
            }
        }
        public void LeftDialog(byte Lpageid)
        {
            NoticePage.Visible = false;
            MembersPage.Visible = false;
            StoragePage.Visible = false;
            RankPage.Visible = false;

            NoticeButton.UiKitSelected = false;
            MembersButton.UiKitSelected = false;
            StorageButton.UiKitSelected = false;
            RankButton.UiKitSelected = false;

            switch (Lpageid)
            {
                case 0:
                    NoticePage.Visible = true;
                    NoticeButton.UiKitSelected = true;
                    RequestUpdateNotice();
                    break;
                case 1:
                    MembersPage.Visible = true;
                    MembersButton.UiKitSelected = true;
                    RequestUpdateMembers();
                    break;
                case 2:
                    StoragePage.Visible = true;
                    StorageButton.UiKitSelected = true;
                    Network.Enqueue(new C.GuildStorageItemChange() { Type = 3 });
                    break;
                case 3:
                    RankPage.Visible = true;
                    RankButton.UiKitSelected = true;
                    RequestUpdateMembers();
                    break;
            }
        }
        public void StatusChanged(GuildRankOptions status)
        {
            Notice.Enabled = false;
            NoticeEditButton.Index = 85;
            MyOptions = status;

            if (MyOptions.HasFlag(GuildRankOptions.CanChangeNotice))
                NoticeEditButton.Visible = true;
            else
                NoticeEditButton.Visible = false;

            if (MyOptions.HasFlag(GuildRankOptions.CanChangeRank))
                RankButton.Visible = true;
            else
                RankButton.Visible = false;

            if ((MyOptions.HasFlag(GuildRankOptions.CanStoreItem)) || (MyOptions.HasFlag(GuildRankOptions.CanRetrieveItem)))
                StorageButton.Visible = true;
            else
                StorageButton.Visible = false;

            if (GuildBuffInfos.Count == 0) BuffButton.Visible = false;
            else BuffButton.Visible = true;

        }
        #endregion

        #region GuildDialogChecks

        public override void Show()
        {
            if (Visible) return;

            if (MapControl.User.GuildName == "")
            {
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NotInGuild), MirMessageBoxButtons.OK);
                messageBox.Show();
                return;
            }
            Visible = true;

            if (NoticePage.Visible)
            {
                if ((NoticeChanged) && (LastNoticeRequest < CMain.Time))
                {
                    LastNoticeRequest = CMain.Time + 5000;
                    Network.Enqueue(new C.RequestGuildInfo() { Type = 0 });
                }
                NoticeButton.Index = 94;
            }
            if (StatusPage.Visible)
                StatusButton.Index = 104;


        }
        #endregion
    }
    public sealed class GuildBuffButton : MirControl
    {
        public byte Id;
        //public MirButton Icon;
        public MirImageControl Icon;
        public MirLabel Name, Info, Obtained;
        //public MirControl HintLabel;

        public GuildBuffButton()
        {
            BorderColour = Color.Orange;
            BackColour = Color.Transparent;
            DrawControlTexture = false;

            Size = new Size(192, 34);
            Icon = new MirImageControl
            {
                Index = 0,
                Library = Libraries.GuildSkill,
                Parent = this,
                Location = new Point(4, 2),
                NotControl = true
            };
            Name = new MirLabel
            {
                AutoSize = true,
                Parent = this,
                Location = new Point(38, 2),
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                NotControl = true
            };
            Info = new MirLabel
            {
                AutoSize = true,
                Parent = this,
                Location = new Point(38, 17),
                Font = new Font(Settings.FontName, 7.2F),
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                NotControl = true
            };
            Obtained = new MirLabel
            {
                DrawFormat = TextFormatFlags.Right,
                AutoSize = true,
                Parent = this,
                Location = new Point(142, 17),
                Font = new Font(Settings.FontName, 7.2F),
                ForeColour = UiKitSkin.PositiveColour,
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
            GameScene.Scene.GuildDialog.CreateHintLabel(Id);
            Border = true;
        }
        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            GameScene.Scene.DisposeGuildBuffLabel();
            Border = false;
        }
    }
}
