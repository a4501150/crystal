using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public class RankingDialog : MirImageControl
    {
        public MirButton AllButton, WarButton, WizButton, TaoButton, SinButton, ArchButton, Tab7, NextButton, PrevButton, ScrollBar;
        public MirButton CloseButton;
        public MirLabel MyRank;
        public MirCheckBox OnlineOnlyButton;

        public byte RankType = 0;
        private int rowOffset;
        private int _scrollMinY, _scrollMaxY;

        private int RowOffset
        {
            get { return rowOffset; }
            set
            {
                rowOffset = value;
                if (ScrollBar != null && PrevButton != null)
                {
                    int y = (int)(_scrollMinY + rowOffset * GapPerRow);
                    y = Math.Clamp(y, _scrollMinY, Math.Max(_scrollMinY, _scrollMaxY));
                    ScrollBar.Location = new Point(PrevButton.Location.X, y);
                }
            }
        }

        public int RankCount;
        public RankingRow[] Rows = new RankingRow[20];
        public List<RankCharacterInfo>[] RankList = new List<RankCharacterInfo>[6];
        public int[] Rank = new int[6];
        private bool OnlineOnly;

        public long[] LastRequest = new long[6];
        private float GapPerRow;
        private int ScrollHeight;
        private DateTime NextRequestTime = DateTime.MinValue;

        public RankingDialog()
        {
            const int w = 368, h = 472;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("玛法排行榜", "Rankings"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            // Class tabs row
            int tx = c.X + 4, ty = c.Y + 4;
            AllButton = UiKitSkin.CreateButton(this, new Point(tx, ty), new Size(52, 22), UiKitSkin.L("总榜", "All"), MirButtonVariant.Slim, () => SelectRank(0));
            AllButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.OverallTop20);
            WarButton = UiKitSkin.CreateButton(this, new Point(tx + 56, ty), new Size(52, 22), UiKitSkin.L("战士", "War"), MirButtonVariant.Slim, () => SelectRank(1));
            WarButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Top20Warriors);
            WizButton = UiKitSkin.CreateButton(this, new Point(tx + 112, ty), new Size(52, 22), UiKitSkin.L("法师", "Wiz"), MirButtonVariant.Slim, () => SelectRank(2));
            WizButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Top20Wizards);
            TaoButton = UiKitSkin.CreateButton(this, new Point(tx + 168, ty), new Size(52, 22), UiKitSkin.L("道士", "Tao"), MirButtonVariant.Slim, () => SelectRank(3));
            TaoButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Top20Taoists);
            SinButton = UiKitSkin.CreateButton(this, new Point(tx + 224, ty), new Size(52, 22), UiKitSkin.L("刺客", "Sin"), MirButtonVariant.Slim, () => SelectRank(4));
            SinButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Top20Assasins);
            ArchButton = UiKitSkin.CreateButton(this, new Point(tx + 280, ty), new Size(52, 22), UiKitSkin.L("弓手", "Arch"), MirButtonVariant.Slim, () => SelectRank(5));
            ArchButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Top20Archers);

            // Column headers
            int hdrY = c.Y + 30;
            _ = new MirLabel { Parent = this, Location = new Point(c.X + 10, hdrY), Size = new Size(44, 18), Text = UiKitSkin.L("排名", "Rank"), ForeColour = UiKitSkin.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, NotControl = true };
            _ = new MirLabel { Parent = this, Location = new Point(c.X + 60, hdrY), Size = new Size(120, 18), Text = UiKitSkin.L("角色名称", "Name"), ForeColour = UiKitSkin.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, NotControl = true };
            _ = new MirLabel { Parent = this, Location = new Point(c.X + 186, hdrY), Size = new Size(64, 18), Text = UiKitSkin.L("职业", "Class"), ForeColour = UiKitSkin.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, NotControl = true };
            _ = new MirLabel { Parent = this, Location = new Point(c.X + 256, hdrY), Size = new Size(54, 18), Text = UiKitSkin.L("等级", "Level"), ForeColour = UiKitSkin.GoldTitleColour, Font = new Font(Settings.FontName, 8F, FontStyle.Bold), OutLine = true, NotControl = true };

            // List inset
            int listY = c.Y + 50;
            int listH = c.Height - 54;
            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, listY),
                Size = new Size(c.Width - 26, listH),
                NotControl = true
            };

            int sbX = c.Right - 18;
            PrevButton = UiKitSkin.CreateButton(this, new Point(sbX, listY), new Size(16, 16), "▲", MirButtonVariant.Slim, () => Move(-1));
            NextButton = UiKitSkin.CreateButton(this, new Point(sbX, listY + listH - 16), new Size(16, 16), "▼", MirButtonVariant.Slim, () => Move(1));

            _scrollMinY = listY + 18;
            _scrollMaxY = listY + listH - 36;
            ScrollHeight = Math.Max(1, _scrollMaxY - _scrollMinY);

            ScrollBar = UiKitSkin.CreateButton(this, new Point(sbX, _scrollMinY), new Size(16, 18), "", MirButtonVariant.Slim);
            ScrollBar.Movable = true;
            ScrollBar.OnMoving += (o, e) =>
            {
                var y = Math.Clamp(ScrollBar.Location.Y, _scrollMinY, _scrollMaxY);
                ScrollBar.Location = new Point(sbX, y);
                if (GapPerRow > 0f && RankCount > 20)
                {
                    var row = Math.Max(0, Math.Min(RankCount - 20, (y - _scrollMinY) / GapPerRow));
                    RowOffset = (int)row;
                    NextRequestTime = CMain.Now + TimeSpan.FromSeconds(0.5);
                }
            };

            // Footer: MyRank left, OnlineOnly right
            MyRank = new MirLabel
            {
                Text = "",
                Parent = this,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Location = new Point(f.X + 8, f.Y + 2),
                Size = new Size(160, 20),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
            };
            MyRank.Click += (o, e) => GoToMyRank();

            OnlineOnlyButton = UiKitSkin.CreateCheckBox(this, new Point(f.Right - 118, f.Y + 3), new Size(112, 18),
                GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.OnlineOnly), false);
            OnlineOnlyButton.Click += (o, e) =>
            {
                OnlineOnly = OnlineOnlyButton.Checked;
                RowOffset = 0;
                NextRequestTime = CMain.Now;
            };

            for (int i = 0; i < Rows.Count(); i++)
            {
                Rows[i] = new RankingRow()
                {
                    Parent = this,
                    Location = new Point(c.X + 8, listY + 4 + i * 16),
                    Size = new Size(c.Width - 34, 16),
                };
                Rows[i].MouseWheel += (o, e) => Ranking_MouseWheel(o, e);
            }

            for (int i = 0; i < RankList.Length; i++)
            {
                RankList[i] = new List<RankCharacterInfo>();
            }
            UpdateTabSelection();
        }

        private void UpdateTabSelection()
        {
            AllButton.UiKitSelected = RankType == 0;
            WarButton.UiKitSelected = RankType == 1;
            WizButton.UiKitSelected = RankType == 2;
            TaoButton.UiKitSelected = RankType == 3;
            SinButton.UiKitSelected = RankType == 4;
            ArchButton.UiKitSelected = RankType == 5;
        }

        public void Process()
        {
            if (NextRequestTime != DateTime.MinValue && CMain.Now > NextRequestTime)
            {
                NextRequestTime = DateTime.MinValue;
                RequestRanks(RankType);
            }
        }

        public override void Show()
        {
            if (Visible) return;
            Visible = true;
            RequestRanks(RankType);
        }

        public override void Hide()
        {
            if (!Visible) return;
            Visible = false;
        }

        public void Ranking_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;
            Move(-count);
        }

        public void Toggle()
        {
            if (!Visible)
                Show();
            else
                Hide();
        }

        public void GoToMyRank()
        {
        }

        public void Move(int distance)
        {
            if (distance > 0)
            {
                //go down
                RowOffset = RowOffset < RankCount - 20 ? ++RowOffset : RowOffset;
            }
            else
            {
                //go up
                RowOffset = RowOffset > 0 ? --RowOffset : RowOffset;
            }

            NextRequestTime = CMain.Now + TimeSpan.FromSeconds(0.5);
        }

        public void RequestRanks(byte RankType)
        {
            if (RankType > 6) return;
            MirNetwork.Network.Enqueue(new ClientPackets.GetRanking { RankType = RankType, RankIndex = RowOffset, OnlineOnly = OnlineOnly });
        }

        public void RecieveRanks(List<RankCharacterInfo> Ranking, byte rankType, int MyRank, int Count)
        {
            RankList[rankType].Clear();
            RankList[rankType] = Ranking;
            Rank[rankType] = MyRank;
            RankCount = Count;
            UpdateRanks();
            var extraRows = Count - 20;
            GapPerRow = extraRows > 0 ? ScrollHeight / (float)extraRows : 0f;
        }

        public void SelectRank(byte rankType)
        {
            RankType = rankType;
            UpdateTabSelection();
            for (int i = 0; i < Rows.Count(); i++)
            {
                Rows[i].Clear();
            }

            RowOffset = 0;
            RequestRanks(RankType);
        }

        public void UpdateRanks()
        {
            for (int i = 0; i < Rows.Count(); i++)
            {
                if (i >= RankCount)
                    Rows[i].Clear();
                else
                    Rows[i].Update(RankList[RankType][i], RowOffset + i + 1);
            }

            if (Rank[RankType] == 0)
                MyRank.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NotListed);
            else
                MyRank.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.Ranked), Rank[RankType]);
        }

        public sealed class RankingRow : MirControl
        {
            public RankCharacterInfo Listing;
            public MirLabel RankLabel, NameLabel, LevelLabel, ClassLabel;
            public long Index;

            public RankingRow()
            {
                Sound = SoundList.ButtonA;
                BorderColour = Color.Lime;
                Visible = false;
                Click += (o, e) => Inspect();

                RankLabel = new MirLabel
                {
                    Location = new Point(2, 0),
                    Size = new Size(42, 16),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    Parent = this,
                    NotControl = true,
                };
                NameLabel = new MirLabel
                {
                    Location = new Point(52, 0),
                    Size = new Size(122, 16),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    Parent = this,
                    NotControl = true,
                };

                ClassLabel = new MirLabel
                {
                    Location = new Point(178, 0),
                    Size = new Size(66, 16),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    Parent = this,
                    NotControl = true,
                };

                LevelLabel = new MirLabel
                {
                    Location = new Point(248, 0),
                    Size = new Size(56, 16),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    Parent = this,
                    NotControl = true,
                };
            }

            protected internal override void DrawControl()
            {
                if (MouseControl == this)
                    UiKitSkin.DrawListRow(DisplayRectangle, false, true);
            }

            public void Inspect()
            {
                if (CMain.Time <= GameScene.InspectTime /* && Index == InspectDialog.InspectID*/) return;

                GameScene.InspectTime = CMain.Time + 500;
                InspectDialog.InspectID = (uint)Index;
                MirNetwork.Network.Enqueue(new ClientPackets.Inspect { ObjectID = (uint)Index, Ranking = true });
            }

            public void Clear()
            {
                Visible = false;
                NameLabel.Text = string.Empty;
                RankLabel.Text = string.Empty;
                LevelLabel.Text = string.Empty;
                ClassLabel.Text = string.Empty;
            }

            public void Update(RankCharacterInfo listing, int RankIndex)
            {
                Listing = listing;
                RankLabel.Text = RankIndex.ToString();
                LevelLabel.Text = Listing.level.ToString();
                ClassLabel.Text = Listing.Class.ToLocalizedString();
                NameLabel.Text = listing.Name;
                Index = listing.PlayerId;
                if (RankLabel.Text == "1")
                {
                    RankLabel.ForeColour = Color.Gold;
                    NameLabel.ForeColour = Color.Gold;
                    LevelLabel.ForeColour = Color.Gold;
                    ClassLabel.ForeColour = Color.Gold;
                }

                if (RankLabel.Text == "2")
                {
                    RankLabel.ForeColour = Color.Silver;
                    NameLabel.ForeColour = Color.Silver;
                    LevelLabel.ForeColour = Color.Silver;
                    ClassLabel.ForeColour = Color.Silver;
                }

                if (RankLabel.Text == "3")
                {
                    RankLabel.ForeColour = Color.RosyBrown;
                    NameLabel.ForeColour = Color.RosyBrown;
                    LevelLabel.ForeColour = Color.RosyBrown;
                    ClassLabel.ForeColour = Color.RosyBrown;
                }
                else if (NameLabel.Text == GameScene.User.Name)
                {
                    RankLabel.ForeColour = Color.Green;
                    NameLabel.ForeColour = Color.Green;
                    LevelLabel.ForeColour = Color.Green;
                    ClassLabel.ForeColour = Color.Green;
                }
                else if (Convert.ToInt32(RankLabel.Text) > 3)
                {
                    RankLabel.ForeColour = Color.White;
                    NameLabel.ForeColour = Color.White;
                    LevelLabel.ForeColour = Color.White;
                    ClassLabel.ForeColour = Color.White;
                }

                Visible = true;
            }
        }
    }
}