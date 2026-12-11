using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using SlimDX;
using Shared.Data;
using Client.MirUi;
using Font = System.Drawing.Font;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class BigMapDialog : MirImageControl
    {
        MirLabel CoordinateLabel, TitleLabel;
        public MirButton CloseButton, ScrollUpButton, ScrollDownButton, ScrollBar, WorldButton, MyLocationButton, TeleportToButton, SearchButton;
        public MirTextBox SearchTextBox;

        private float GapPerRow;
        const int MaximumRows = 18;
        public int TargetMapIndex;
        private DateTime NextSearchTime;

        public BigMapViewPort ViewPort;
        public WorldMapImage WorldMap;
        public WorldOverviewPanel WorldOverview;

        private int scrollOffset;
        private int ScrollOffset
        {
            get { return scrollOffset; }
            set
            {
                scrollOffset = value;
                ScrollBar.Location = new Point(ScrollUpButton.Location.X, (int)(ScrollUpButton.Location.Y + 13 + scrollOffset * GapPerRow));
            }
        }

        private Point mouseLocation = Point.Empty;
        public Point MouseLocation
        {
            get { return mouseLocation; }
            set
            {
                if (mouseLocation == value) return;

                mouseLocation = value;
                MakeCoordinateLabel();
            }
        }

        private BigMapNPCRow selectedNPC;
        public BigMapNPCRow SelectedNPC
        {
            get { return selectedNPC; }
            set
            {
                if (value == selectedNPC) return;

                if (selectedNPC != null)
                    selectedNPC.NameLabel.ForeColour = Color.White;

                selectedNPC = value;
                if (value != null)
                {
                    selectedNPC.NameLabel.ForeColour = Color.Brown;
                    ViewPort.SelectedNPCIcon.Index = selectedNPC.Info.Icon;
                    ViewPort.SelectedNPCIcon.Visible = true;
                    var map = GameScene.Scene.MapControl;
                    bool canTeleport = map != null && TargetMapIndex == map.Index && selectedNPC.Info.CanTeleportTo;
                    bool zh = string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);
                    TeleportToButton.Enabled = true;
                    TeleportToButton.Hint = canTeleport
                        ? (zh ? "传送或自动寻路至该NPC" : "Teleport or Auto-Path to NPC")
                        : (zh ? "自动寻路至该NPC" : "Auto-Path to selected NPC");
                }
                else
                {
                    ViewPort.SelectedNPCIcon.Visible = false;
                    TeleportToButton.Enabled = false;
                    TeleportToButton.Hint = string.Empty;
                }
            }
        }

        private BigMapRecord currentRecord;
        public BigMapRecord CurrentRecord
        {
            get { return currentRecord; }
            set
            {
                if (currentRecord == value) return;
                SetButtonsVisibility(false);
                currentRecord = value;
                TitleLabel.Text = currentRecord != null ? currentRecord.MapInfo.Title : string.Empty;
                ViewPort.UserRadarDot.Visible = currentRecord != null && currentRecord.Index == GameScene.Scene.MapControl.Index;
                SetButtonsVisibility(true);
            }
        }

        public BigMapDialog()
        {
            // code-drawn ornate container — replaces the Title#820 texture frame
            // (which baked the NPC list border, search box and vignette)
            Size = new Size(760, 500);
            Sort = true;
            Location = Center;
            NotControl = false;

            ScrollUpButton = new MirButton
            {
                Index = 197,
                HoverIndex = 198,
                PressedIndex = 199,
                Location = new Point(Size.Width - 21, 48),
                Library = Libraries.Prguse2,
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            ScrollUpButton.Click += (o, e) => ScrollUp();

            ScrollDownButton = new MirButton
            {
                Index = 207,
                HoverIndex = 208,
                PressedIndex = 209,
                Location = new Point(Size.Width - 21, 417),
                Library = Libraries.Prguse2,
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            ScrollDownButton.Click += (o, e) => ScrollDown();

            ScrollBar = new MirButton
            {
                Index = 205,
                HoverIndex = 206,
                PressedIndex = 206,
                Location = new Point(Size.Width - 21, ScrollUpButton.Location.Y + 13),
                Library = Libraries.Prguse2,
                Parent = this,
                Movable = true,
                Sound = SoundList.ButtonA,
            };
            ScrollBar.OnMoving += (o, e) =>
            {
                if (currentRecord == null || GapPerRow <= 0.0001f) return;

                var y = ScrollBar.Location.Y;
                if (y < 61)
                    y = 61;
                if (y > 398)
                    y = 398;

                int maxOffset = Math.Max(0, currentRecord.NPCButtons.Count - MaximumRows);
                var row = (int)Math.Round((y - (ScrollUpButton.Location.Y + 13)) / GapPerRow);
                ScrollOffset = Math.Clamp(row, 0, maxOffset);
                SetNPCButtonVisibility(true);
            };

            WorldButton = new MirButton
            {
                Index = 827,
                HoverIndex = 828,
                PressedIndex = 829,
                Location = new Point(250, Size.Height - 33),
                Library = Libraries.Title,
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            WorldButton.Click += (o, e) =>
            {
                if (WorldOverview != null && WorldOverview.Visible)
                {
                    WorldOverview.Visible = false;
                    SetTargetMap(TargetMapIndex);
                }
                else
                {
                    OpenWorldOverview();
                }
            };

            MyLocationButton = new MirButton
            {
                Index = 824,
                HoverIndex = 825,
                PressedIndex = 826,
                Location = new Point(400, Size.Height - 33),
                Library = Libraries.Title,
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            MyLocationButton.Click += (o, e) => TargetMyLocation();


            TeleportToButton = new MirButton
            {
                Index = 821,
                HoverIndex = 822,
                PressedIndex = 823,
                DisabledIndex = 823,
                Enabled = false,
                Location = new Point(Size.Width - 122, 432),
                Library = Libraries.Title,
                Parent = this,
                Sound = SoundList.ButtonA,
            };
            TeleportToButton.Click += (o, e) => TeleportToNPC();

            SearchButton = new MirButton
            {
                Index = 1340,
                HoverIndex = 1341,
                PressedIndex = 1342,
                Enabled = true,
                Location = new Point(23, Size.Height - 36),
                Library = Libraries.Prguse2,
                Parent = this,
                Sound = SoundList.ButtonA,
                Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SearchForNPCs)
            };
            SearchButton.Click += (o, e) => Search();

            SearchTextBox = new MirTextBox
            {
                Location = new Point(59, Size.Height - 27),
                Parent = this,
                Font = new Font(Settings.FontName, 8F),
                Size = new Size(130, 10),
                MaxLength = Globals.MaxChatLength
            };
            SearchTextBox.TextBox.KeyPress += SearchTextBox_KeyPress;

            ViewPort = new BigMapViewPort()
            {
                Parent = this
            };

            CoordinateLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.White,
                Location = new Point(519, 435),
                Parent = this,
            };

            TitleLabel = new MirLabel
            {
                ForeColour = Color.White,
                Parent = this,
                AutoSize = false,
                Size = new Size(699, 20),
                Location = new Point(19, 24),
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                DrawFormat = TextFormatFlags.HorizontalCenter
            };

            WorldMap = new WorldMapImage()
            {
                Parent = this,
                Location = new Point(10, 0)
            };

            WorldOverview = new WorldOverviewPanel()
            {
                Parent = this,
                Location = new Point(14, 44),
            };

            CloseButton = new MirButton
            {
                HoverIndex = 361,
                Index = 360,
                Location = new Point(Size.Width - 27, 24),
                Library = Libraries.Prguse2,
                Parent = this,
                PressedIndex = 362,
                Sound = SoundList.ButtonA,
            };
            CloseButton.Click += (o, e) => Hide();

            SearchTextBox.Enabled = false;
        }

        private void MakeCoordinateLabel()
        {
            CoordinateLabel.Text = $"[ {MouseLocation.X}, {MouseLocation.Y} ]";
        }

        public void ShowCoordinateLabel()
        {
            CoordinateLabel.Visible = true;
        }

        public void HideCoordinateLabel()
        {
            CoordinateLabel.Visible = false;
        }

        public void WorldMapSetup(WorldMapSetup setup)
        {
            // WORLD MAP always opens our chunked world overview; the legacy
            // server-side Enabled flag was removed with it.
            WorldMap.MakeButtons(setup.Icons);
        }

        protected internal override void DrawControl()
        {
            // shared code-drawn container — ornate frame + footer band hosting
            // the WORLD MAP / LOCATION buttons and the search box
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            OrnateFrame.Draw(x, y, Size.Width, Size.Height, 44, Libraries.Title, 820);

            // NPC list column on the right
            DXManager.FillRect(new Rectangle(x + 584, y + 44, 168, 404), Color.FromArgb(255, 16, 12, 0));
            DXManager.StrokeRect(new Rectangle(x + 582, y + 44, 172, 404), Color.FromArgb(255, 96, 78, 44), 1);

            // inner border around the map viewport
            DXManager.StrokeRect(new Rectangle(x + 12, y + 48, 572, 386), Color.FromArgb(255, 96, 78, 44), 1);
        }

        public void Toggle()
        {
            if (Visible)
                Hide();
            else
                Show();
        }

        public override void Show()
        {
            var map = GameScene.Scene.MapControl;

            SearchTextBox.Enabled = false;

            base.Show();

            // Maps without a big-map image (interiors) open straight on the
            // chunked world overview instead of showing nothing.
            if (map.BigMap <= 0)
                OpenWorldOverview();
            else
                TargetMyLocation();
        }

        private void TargetMyLocation()
        {
            var map = GameScene.Scene.MapControl;
            if (map == null) return;
            SetTargetMap(map.Index);
        }

        public void SetTargetMap(int MapIndex)
        {
            TargetMapIndex = MapIndex;
            CurrentRecord = null;
            ScrollOffset = 0;
            ScrollBar.Visible = false;
            WorldMap.Visible = false;
            if (WorldOverview != null) WorldOverview.Visible = false;
            if (ViewPort != null) ViewPort.Visible = true;
            SearchTextBox.Visible = true;
            SelectedNPC = null;
            if (!GameScene.MapInfoList.ContainsKey(MapIndex))
                Network.Enqueue(new C.RequestMapInfo() { MapIndex = MapIndex });
            else
                CurrentRecord = GameScene.MapInfoList[MapIndex];
            Redraw();
        }

        public void SetTargetNPC(uint NPCIndex)
        {
            if (CurrentRecord?.NPCButtons == null)
                return;

            foreach (BigMapNPCRow row in CurrentRecord.NPCButtons)
            {
                if (row.Info.ObjectID != NPCIndex) continue;

                SelectedNPC = row;
                return;
            }
        }

        private void SetButtonsVisibility(bool visible)
        {
            if (currentRecord == null) return;
            SetMovementButtonsVisibility(visible);
            SetNPCButtonVisibility(visible);
        }

        private void SetMovementButtonsVisibility(bool visible)
        {
            if (currentRecord == null) return;

            foreach (var button in currentRecord.MovementButtons.Values)
                button.Visible = visible;
        }
        private void SetNPCButtonVisibility(bool visible)
        {
            if (currentRecord == null) return;

            foreach (var row in currentRecord.NPCButtons)
                row.Visible = false;

            if (!visible) return;

            for (int i = ScrollOffset; i < ScrollOffset + MaximumRows; i++)
            {
                if (i >= currentRecord.NPCButtons.Count) return;
                currentRecord.NPCButtons[i].Location = new Point(590, 50 + (i - ScrollOffset) * 21);
                currentRecord.NPCButtons[i].Visible = true;
            }

            if (currentRecord.NPCButtons.Count <= MaximumRows) return;

            ScrollBar.Visible = true;
            var scrollHeight = ScrollDownButton.Location.Y - ScrollUpButton.Location.Y - 32;
            var extraRows = currentRecord.NPCButtons.Count - MaximumRows;
            GapPerRow = scrollHeight / (float)extraRows;
        }

        public void BigMap_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;

            if (count > 0)
                ScrollUp();
            else if (count < 0)
                ScrollDown();
        }

        private void ScrollUp()
        {
            if (ScrollOffset == 0) return;
            ScrollOffset--;
            SetNPCButtonVisibility(true);
        }

        private void ScrollDown()
        {
            if (ScrollOffset >= currentRecord.NPCButtons.Count - MaximumRows) return;
            ScrollOffset++;
            SetNPCButtonVisibility(true);
        }

        private void OpenWorldMap()
        {
            WorldMap.Visible = true;
            SearchTextBox.Visible = false;
            SetButtonsVisibility(false);
        }

        /// <summary>Chunked world overview: every map as a clickable tile.</summary>
        public void OpenWorldOverview()
        {
            WorldMap.Visible = false;
            if (ViewPort != null) ViewPort.Visible = false;
            SearchTextBox.Visible = false;
            SetButtonsVisibility(false);
            WorldOverview.Visible = true;
            WorldOverview.Rebuild();
        }

        public void GoToSelectedNPC()
        {
            TeleportToNPC();
        }

        private void TeleportToNPC()
        {
            if (SelectedNPC == null) return;

            var scene = GameScene.Scene;
            var map = scene?.MapControl;
            bool sameMap = map != null && TargetMapIndex == map.Index;

            if (sameMap && SelectedNPC.Info.CanTeleportTo && GameScene.Gold >= GameScene.TeleportToNPCCost)
            {
                uint targetObjId = SelectedNPC.Info.ObjectID;
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TeleportToNpcForGold), GameScene.TeleportToNPCCost), MirMessageBoxButtons.YesNo);
                messageBox.YesButton.Click += (o, e) =>
                {
                    if (GameScene.Gold < GameScene.TeleportToNPCCost)
                    {
                        MirMessageBox messageBox2 = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NotEnoughGold), MirMessageBoxButtons.OK);
                        messageBox2.Show();
                        return;
                    }
                    Network.Enqueue(new C.TeleportToNPC { ObjectID = targetObjId });
                    Hide();
                };

                messageBox.Show();
                return;
            }

            // Route directly to the selected NPC (same-map A* or cross-map Dijkstra via portals)
            if (scene?.AutoPilot != null &&
                scene.AutoPilot.StartRouteToNpcAt(TargetMapIndex, SelectedNPC.Info.Location, SelectedNPC.Info.ObjectID, SelectedNPC.Info.Name))
            {
                Hide();
            }
        }

        private void Search()
        {
            if (!SearchTextBox.Enabled)
            {
                SearchTextBox.Enabled = true;
                SearchTextBox.SetFocus();
                return;
            }

            if (string.IsNullOrWhiteSpace(SearchTextBox.Text)) return;

            if (CMain.Now < NextSearchTime) return;

            NextSearchTime = CMain.Now.AddSeconds(1);
            Network.Enqueue(new C.SearchMap { Text = SearchTextBox.Text.Trim() });
        }

        public void SearchTextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (sender == null || e.KeyChar != (char)Keys.Enter) return;

            e.Handled = true;

            if (SearchButton.Enabled)
                SearchButton.InvokeMouseClick(null);
        }

        #region Disposable
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CoordinateLabel = null;
                CloseButton = null;
                ScrollUpButton = null;
                ScrollDownButton = null;
                ScrollBar = null;
                WorldButton = null;
                MyLocationButton = null;
                TeleportToButton = null;
                SearchButton = null;
                SearchTextBox = null;
                TitleLabel = null;
            }

            base.Dispose(disposing);
        }

        #endregion
    }

    public class WorldMapImage : MirImageControl
    {
        private new MirImageControl Border;
        private MirImageControl Clouds;
        private List<MirButton> ButtonList = new List<MirButton>();
        private MirLabel TitleLabel;
        public WorldMapImage()
        {
            Library = Libraries.Prguse2;
            Index = 1360;
            NotControl = false;
            Visible = false;

            Clouds = new MirImageControl()
            {
                Parent = this,
                Library = Libraries.Prguse2,
                Index = 1365,
                NotControl = true,
                Visible = true,
                Blending = true

            };

            Border = new MirImageControl()
            {
                Parent = this,
                Library = Libraries.Prguse2,
                Index = 1366,
                NotControl = true,
                Visible = true
            };

            TitleLabel = new MirLabel()
            {
                AutoSize = true,
                BackColour = Color.Black,
                ForeColour = Color.White,
                Parent = this,
                Visible = true
            };
        }

        public void MakeButtons(List<WorldMapIcon> icons)
        {
            foreach (WorldMapIcon icon in icons)
            {
                MirButton button = new MirButton()
                {
                    Index = icon.ImageIndex,
                    UseOffSet = true,
                    Library = Libraries.MapLinkIcon,
                    Parent = this,
                    Sound = SoundList.ButtonA,
                    OnlyDrawWhenActive = true
                };

                button.Click += (o, e) =>
                {
                    GameScene.Scene.BigMapDialog.SetTargetMap(icon.MapIndex);
                };
                button.MouseEnter += (o, e) =>
                {
                    TitleLabel.Text = icon.Title;
                    TitleLabel.Location = new Point(Size.Width / 2 - TitleLabel.Size.Width / 2, 10);
                };
                button.MouseLeave += (o, e) =>
                {
                    TitleLabel.Text = string.Empty;
                };

                ButtonList.Add(button);
            }
        }
    }

    public sealed class BigMapViewPort : MirControl
    {
        BigMapDialog ParentDialog;
        float ScaleX;
        float ScaleY;
        public MirImageControl SelectedNPCIcon, UserRadarDot;

        // Pooled quest markers ("!" = can accept here, "?" = can turn in here).
        private readonly List<MirLabel> QuestMarkers = new List<MirLabel>();

        int BigMap_MouseCoordsProcessing_OffsetX, BigMap_MouseCoordsProcessing_OffsetY;

        public MirImageControl[] Players;
        public static Dictionary<string, Point> PlayerLocations = new Dictionary<string, Point>();

        public BigMapViewPort()
        {
            NotControl = false;
            Size = new Size(568, 380);

            SelectedNPCIcon = new MirImageControl
            {
                Library = Libraries.MapLinkIcon,
                NotControl = false,
                Parent = this,
                Visible = false
            };
            SelectedNPCIcon.MouseEnter += (o, e) => ParentDialog.MouseLocation = ParentDialog.SelectedNPC.Info.Location;

            UserRadarDot = new MirImageControl
            {
                Library = Libraries.Prguse2,
                Index = 1350,
                Parent = this,
                Visible = false,
                NotControl = true
            };

            Players = new MirImageControl[Globals.MaxGroup];
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i] = new MirImageControl
                {
                    Index = 1350,
                    Library = Libraries.Prguse2,
                    Parent = this,
                    NotControl = false,
                    Visible = false,
                };
            }

            BeforeDraw += (o, e) => OnBeforeDraw();
            MouseMove += UpdateBigMapCoordinates;
            ParentChanged += (o, e) => SetParent();
            MouseDown += OnMouseClick;
        }

        private void SetParent()
        {
            ParentDialog = (BigMapDialog)Parent;
        }

        private void UpdateBigMapCoordinates(object sender, MouseEventArgs e)
        {
            int MouseCoordsOnBigMap_MapValue_X = (int)((e.Location.X - BigMap_MouseCoordsProcessing_OffsetX) / ScaleX);
            int MouseCoordsOnBigMap_MapValue_Y = (int)((e.Location.Y - BigMap_MouseCoordsProcessing_OffsetY) / ScaleY);

            ParentDialog.MouseLocation = new Point(MouseCoordsOnBigMap_MapValue_X, MouseCoordsOnBigMap_MapValue_Y);
        }


        private void OnMouseClick(object sender, MouseEventArgs e)
        {
            if (ScaleX <= 0.0001f || ScaleY <= 0.0001f || ParentDialog == null) return;

            int X = (int)((e.Location.X - BigMap_MouseCoordsProcessing_OffsetX) / ScaleX);
            int Y = (int)((e.Location.Y - BigMap_MouseCoordsProcessing_OffsetY) / ScaleY);

            var scene = GameScene.Scene;
            if (scene?.AutoPilot != null)
            {
                string label = ParentDialog.CurrentRecord?.MapInfo?.Title ?? string.Empty;
                if (scene.AutoPilot.StartRouteToCoord(ParentDialog.TargetMapIndex, new Point(X, Y), label))
                    return;
            }

            if (ParentDialog.TargetMapIndex == GameScene.Scene.MapControl.Index)
            {
                var path = GameScene.Scene.MapControl.PathFinder.FindPath(MapObject.User.CurrentLocation, new Point(X, Y));
                if (path == null || path.Count == 0)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CouldNotFindPath), ChatType.System);
                }
                else
                {
                    GameScene.Scene.MapControl.CurrentPath = path;
                    GameScene.Scene.MapControl.AutoPath = true;
                }
            }
        }


        private void OnBeforeDraw()
        {
            if (!Parent.Visible) return;

            MouseMove -= UpdateBigMapCoordinates;

            BigMapRecord currentRecord;
            if (!GameScene.MapInfoList.TryGetValue(ParentDialog.TargetMapIndex, out currentRecord))
                return;

            ParentDialog.CurrentRecord = currentRecord;
            int index = currentRecord.MapInfo.BigMap;

            if (index <= 0)
                return;

            MouseMove += UpdateBigMapCoordinates;

            Size = Libraries.MiniMap.GetSize(index);
            Rectangle viewRect = new Rectangle(14, 52, Math.Min(568, Size.Width), Math.Min(380, Size.Height));

            viewRect.X = 14 + (568 - viewRect.Width) / 2;
            viewRect.Y = 52 + (380 - viewRect.Height) / 2;

            Location = viewRect.Location;
            Size = viewRect.Size;

            BigMap_MouseCoordsProcessing_OffsetX = DisplayLocation.X;
            BigMap_MouseCoordsProcessing_OffsetY = DisplayLocation.Y;

            ScaleX = Size.Width / (float)currentRecord.MapInfo.Width;
            ScaleY = Size.Height / (float)currentRecord.MapInfo.Height;

            viewRect.Location = new Point(
                (int)(ScaleX * MapObject.User.CurrentLocation.X) - viewRect.Width / 2,
                (int)(ScaleY * MapObject.User.CurrentLocation.Y) - viewRect.Height / 2);

            if (viewRect.Right >= Size.Width)
                viewRect.X = Size.Width - viewRect.Width;
            if (viewRect.Bottom >= Size.Height)
                viewRect.Y = Size.Height - viewRect.Height;

            if (viewRect.X < 0) viewRect.X = 0;
            if (viewRect.Y < 0) viewRect.Y = 0;

            Libraries.MiniMap.Draw(index, DisplayLocation, Size, Color.FromArgb(255, 255, 255));

            int startPointX = (int)(viewRect.X / ScaleX);
            int startPointY = (int)(viewRect.Y / ScaleY);

            var map = GameScene.Scene.MapControl;
            if (ParentDialog.TargetMapIndex == map.Index)
            {
                float x;
                float y;
                foreach (var ob in  MapControl.Objects.Values)
                {
                    if (ob.Race == ObjectType.Item || ob.Dead || ob.Race == ObjectType.Spell || ob.ObjectID == MapObject.User.ObjectID) continue;
                    x = ((ob.CurrentLocation.X - startPointX) * ScaleX) + DisplayLocation.X;
                    y = ((ob.CurrentLocation.Y - startPointY) * ScaleY) + DisplayLocation.Y;

                    Color colour;

                    if (GroupDialog.GroupList.Contains(ob.Name) || ob.Name.EndsWith(string.Format("({0})", MapObject.User.Name)))
                        colour = Color.FromArgb(0, 0, 255);
                    else
                        if (ob is PlayerObject)
                        colour = Color.FromArgb(255, 255, 255);
                    else if (ob is NPCObject || ob.AI == 6)
                        colour = Color.FromArgb(0, 255, 50);
                    else
                        colour = Color.FromArgb(255, 0, 0);

                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 2, 2), new Vector3((float)(x - 0.5), (float)(y - 0.5), 0.0F), colour);
                }

                x = MapObject.User.CurrentLocation.X * ScaleX;
                y = MapObject.User.CurrentLocation.Y * ScaleY;
                var s = UserRadarDot.Size;
                UserRadarDot.Location = new Point((int)x - s.Width / 2, (int)y - s.Height / 2);

                if (GroupDialog.GroupList.Count > 0)
                {
                    for (int i = 0; i < GameScene.Scene.GroupDialog.GroupMembers.Length; i++)
                    {
                        string groupMembersName = GameScene.Scene.GroupDialog.GroupMembers[i].Text;
                        Players[i].Visible = false;

                        foreach (var groupMembersMap in GroupDialog.GroupMembersMap.Where(x => x.Key == groupMembersName && x.Value == map.Title))
                        {
                            foreach (var groupMemberLocation in PlayerLocations.Where(x => x.Key == groupMembersMap.Key))
                            {

                                float alteredX = ((groupMemberLocation.Value.X - startPointX) * ScaleX);
                                float alteredY = ((groupMemberLocation.Value.Y - startPointY) * ScaleY);

                                if (groupMembersName != MapObject.User.Name)
                                    Players[i].Visible = true;

                                Players[i].Hint = groupMemberLocation.Key;
                                Players[i].Location = new Point((int)(alteredX - 0.5F) - 3, (int)(alteredY - 0.5F) - 3);
                            }
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < Players.Length; i++)
                    {
                        Players[i].Visible = false;
                    }
                }





            }
            else
            {
                for (int i = 0; i < Players.Length; i++)
                {
                    Players[i].Visible = false;
                }
            }

            foreach (var record in ParentDialog.CurrentRecord.MovementButtons)
            {
                var movementInfo = record.Key;
                var button = record.Value;

                float x = movementInfo.Location.X * ScaleX;
                float y = movementInfo.Location.Y * ScaleY;

                var s = Libraries.MapLinkIcon.GetSize(button.Index);

                button.Location = new Point((int)x - s.Width / 2, (int)y - s.Height / 2);
            }

            if (ParentDialog.SelectedNPC != null && SelectedNPCIcon.Visible)
            {
                float x = ParentDialog.SelectedNPC.Info.Location.X * ScaleX;
                float y = ParentDialog.SelectedNPC.Info.Location.Y * ScaleY;

                var s = Libraries.MapLinkIcon.GetSize(SelectedNPCIcon.Index);

                SelectedNPCIcon.Location = new Point((int)x - s.Width / 2, (int)y - s.Height / 2);
            }

            UpdateQuestMarkers();
        }

        private void UpdateQuestMarkers()
        {
            var record = ParentDialog?.CurrentRecord;
            if (record == null) return;

            var available = new HashSet<uint>();
            foreach (ClientQuestInfo info in QuestTrackingDialog.GetAvailableQuestInfos())
                available.Add(info.NPCIndex);

            var completable = new HashSet<uint>();
            var user = MapObject.User;
            if (user != null)
                foreach (ClientQuestProgress q in user.CurrentQuests)
                    if (q.Completed && q.QuestInfo != null && q.QuestInfo.FinishNPCIndex > 0)
                        completable.Add(q.QuestInfo.FinishNPCIndex);

            int count = 0;
            if (record.NPCButtons != null)
            {
                foreach (BigMapNPCRow row in record.NPCButtons)
                {
                    if (row?.Info == null) continue;

                    string text = null;
                    Color colour = Color.White;
                    if (available.Contains(row.Info.ObjectID)) { text = "!"; colour = Color.Yellow; }
                    else if (completable.Contains(row.Info.ObjectID)) { text = "?"; colour = Color.Yellow; }
                    if (text == null) continue;

                    float x = row.Info.Location.X * ScaleX;
                    float y = row.Info.Location.Y * ScaleY;

                    MirLabel marker;
                    if (QuestMarkers.Count > count)
                    {
                        marker = QuestMarkers[count];
                        marker.Text = text;
                        marker.ForeColour = colour;
                        marker.Location = new Point((int)x - 4, (int)y - 22);
                        marker.Visible = true;
                    }
                    else
                    {
                        marker = new MirLabel
                        {
                            AutoSize = true,
                            BackColour = Color.Transparent,
                            Font = new Font(Settings.FontName, 10f, FontStyle.Bold),
                            ForeColour = colour,
                            Location = new Point((int)x - 4, (int)y - 22),
                            NotControl = true,
                            OutLine = true,
                            Parent = this,
                            Visible = true,
                        };
                        QuestMarkers.Add(marker);
                    }
                    count++;
                }
            }

            for (int i = count; i < QuestMarkers.Count; i++)
                QuestMarkers[i].Visible = false;
        }
    }

    public class BigMapNPCRow : MirButton
    {
        BigMapDialog ParentDialog;
        public ClientNPCInfo Info;
        public MirImageControl Icon;
        public MirLabel NameLabel;

        public BigMapNPCRow(ClientNPCInfo info)
        {
            Info = info;
            NotControl = false;
            Size = new Size(140, 25);
            Visible = false;
            Sound = SoundList.ButtonA;

            string name = Info.Name;
            if (Info.Name.Contains("_"))
            {
                string[] splitName = name.Split('_');
                name=string.Empty;
                for (int s = 0; s < splitName.Count(); s++)
                {
                    if (splitName[s] == string.Empty) continue;
                    if (s == splitName.Count() - 1)
                        name += splitName[s];
                    else name += $"({splitName[s]})";
                }
            }

            Icon = new MirImageControl
            {
                Index = info.Icon,
                Library = Libraries.MapLinkIcon,
                Location = new Point(1, 1),
                NotControl = true,
                Parent = this,
                Sound = SoundList.ButtonA
            };

            NameLabel = new MirLabel
            {
                AutoSize = true,
                ForeColour = Color.White,
                Location = new Point(23, 2),
                Parent = this,
                NotControl = true,
                Text = name,
                Sound = SoundList.ButtonA
            };

            MouseWheel += (o, e) => ParentDialog.BigMap_MouseWheel(o, e);
            ParentChanged += (o, e) => SetParent();
            Click += (o, e) => Select();
            DoubleClick += (o, e) =>
            {
                ParentDialog.SelectedNPC = this;
                ParentDialog.GoToSelectedNPC();
            };
        }

        private void SetParent()
        {
            ParentDialog = (BigMapDialog)Parent;
        }

        private void Select()
        {
            ParentDialog.SelectedNPC = ParentDialog.SelectedNPC == this ? null : this;
        }
    }

    public class BigMapRecord
    {
        public int Index;
        public ClientMapInfo MapInfo;
        public Dictionary<ClientMovementInfo, MirButton> MovementButtons = new Dictionary<ClientMovementInfo, MirButton>();
        public List<BigMapNPCRow> NPCButtons = new List<BigMapNPCRow>();

        public BigMapRecord() { }
    }

    /// <summary>
    /// Extra zoom-out layer of the big map: a chunked world overview where every
    /// map with a big-map image appears as a clickable tile (thumbnail + title).
    /// Click a chunk to open that map's big map; scroll to page through.
    /// </summary>
    public sealed class WorldOverviewPanel : MirControl
    {
        private sealed class MapTile
        {
            public int MapIndex;
            public string Title;
            public int BigMap;
            public bool IsCurrent;
            public bool IsHub;
        }

        private abstract class Row
        {
            public abstract int Height { get; }
        }

        private sealed class GroupHeaderRow : Row
        {
            public string Text;
            public bool Highlight;
            public override int Height { get { return HeaderRowH; } }
        }

        private sealed class TileGridRow : Row
        {
            public readonly MapTile[] Tiles = new MapTile[Cols];
            public override int Height { get { return TileH + GapY; } }
        }

        private const int TileW = 126, TileH = 82, GapX = 8, GapY = 8, HeaderH = 20, HeaderRowH = 18;
        private const int Cols = 4, VisRows = 4;

        private readonly List<Row> _rows = new List<Row>();
        private int _rowsTotalHeight;
        private int _scrollPx;
        private readonly MirLabel[] _labels;
        private readonly MirLabel[] _headerLabels;
        private readonly MirLabel _headerLabel;

        private BigMapDialog ParentDialog;

        public WorldOverviewPanel()
        {
            Size = new Size(568, 380);
            NotControl = false;
            DrawControlTexture = false;
            BackColour = Color.FromArgb(216, 13, 15, 21);
            Visible = false;

            ParentChanged += (o, e) => ParentDialog = Parent as BigMapDialog;

            _headerLabel = new MirLabel
            {
                AutoSize = true,
                BackColour = Color.Transparent,
                Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                ForeColour = Color.FromArgb(222, 202, 146),
                Location = new Point(6, 2),
                OutLine = true,
                Parent = this,
                Visible = true,
            };

            _labels = new MirLabel[Cols * VisRows];
            for (int i = 0; i < _labels.Length; i++)
            {
                _labels[i] = new MirLabel
                {
                    AutoSize = false,
                    BackColour = Color.Transparent,
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.White,
                    NotControl = true,
                    OutLine = true,
                    Parent = this,
                    Visible = true,
                };
            }

            _headerLabels = new MirLabel[VisRows];
            for (int i = 0; i < _headerLabels.Length; i++)
            {
                _headerLabels[i] = new MirLabel
                {
                    AutoSize = true,
                    BackColour = Color.Transparent,
                    Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(222, 202, 146),
                    NotControl = true,
                    OutLine = true,
                    Parent = this,
                    Visible = false,
                };
            }

            MouseWheel += (o, e) => Scroll(e.Delta > 0 ? -(TileH + GapY) : (TileH + GapY));
            MouseDown += (o, e) => { if (e.Button == MouseButtons.Left) ClickTile(e.Location); };
        }

        private static Rectangle TileRect(int col)
        {
            return new Rectangle(col * (TileW + GapX), 0, TileW, TileH);
        }

        private static MapTile MakeTile(WorldNavMapNode m, int curMap)
        {
            return new MapTile
            {
                MapIndex = m.MapIndex,
                Title = string.IsNullOrEmpty(m.Title) ? $"Map {m.MapIndex}" : m.Title,
                BigMap = m.BigMap,
                IsCurrent = m.MapIndex == curMap,
            };
        }

        private void EmitTileRow(IEnumerable<MapTile> tiles)
        {
            TileGridRow current = null;
            int filled = 0;
            foreach (var tile in tiles)
            {
                if (current == null || filled >= Cols)
                {
                    current = new TileGridRow();
                    filled = 0;
                    _rows.Add(current);
                }
                current.Tiles[filled++] = tile;
            }
        }

        public void Rebuild()
        {
            _rows.Clear();
            _rowsTotalHeight = 0;
            _scrollPx = 0;

            int curMap = GameScene.Scene?.MapControl?.Index ?? -1;
            var graph = GameScene.Scene?.WorldNavGraph;

            List<MapTile> leftovers = new List<MapTile>();
            int mapCount = 0;

            if (graph?.Maps != null && graph?.Portals != null)
            {
                var bigMaps = graph.Maps.Where(m => m.BigMap > 0).ToList();
                var npcMaps = new HashSet<int>(graph.Npcs != null
                    ? graph.Npcs.Select(n => n.MapIndex)
                    : Enumerable.Empty<int>());

                // Hubs = outdoor big-map regions that contain NPCs (cities, towns, villages).
                var hubByIndex = new Dictionary<int, WorldNavMapNode>();
                foreach (var m in bigMaps.Where(m => npcMaps.Contains(m.MapIndex)))
                    hubByIndex[m.MapIndex] = m;

                // Bidirectional portal adjacency.
                var adj = new Dictionary<int, List<int>>();
                foreach (var p in graph.Portals)
                {
                    if (!adj.TryGetValue(p.SourceMapIndex, out var srcList)) adj[p.SourceMapIndex] = srcList = new List<int>();
                    if (!srcList.Contains(p.DestMapIndex)) srcList.Add(p.DestMapIndex);
                    if (!adj.TryGetValue(p.DestMapIndex, out var dstList)) adj[p.DestMapIndex] = dstList = new List<int>();
                    if (!dstList.Contains(p.SourceMapIndex)) dstList.Add(p.SourceMapIndex);
                }

                // Multi-source BFS from every hub: each non-hub big map belongs
                // to the first hub that reaches it (its surrounding dungeons).
                var owner = new Dictionary<int, WorldNavMapNode>();
                var queue = new Queue<int>();
                foreach (var hubIndex in hubByIndex.Keys)
                {
                    owner[hubIndex] = hubByIndex[hubIndex];
                    queue.Enqueue(hubIndex);
                }
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    if (!adj.TryGetValue(cur, out var nexts)) continue;
                    foreach (var next in nexts)
                    {
                        if (owner.ContainsKey(next) || hubByIndex.ContainsKey(next)) continue;
                        if (!bigMaps.Any(m => m.MapIndex == next)) continue;
                        owner[next] = owner[cur];
                        queue.Enqueue(next);
                    }
                }

                var dungeonsByHub = hubByIndex.Keys.ToDictionary(k => k, _ => new List<MapTile>());
                foreach (var m in bigMaps)
                {
                    mapCount++;
                    if (hubByIndex.ContainsKey(m.MapIndex)) continue;
                    if (owner.TryGetValue(m.MapIndex, out var hub)) dungeonsByHub[hub.MapIndex].Add(MakeTile(m, curMap));
                    else leftovers.Add(MakeTile(m, curMap));
                }

                // The current map's hub cluster leads, then the rest by map index.
                int currentHub = owner.TryGetValue(curMap, out var curOwner) ? curOwner.MapIndex
                    : hubByIndex.ContainsKey(curMap) ? curMap : -1;

                bool zh = string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);
                foreach (var hub in hubByIndex.Values
                             .OrderBy(h => h.MapIndex == currentHub ? 0 : 1)
                             .ThenBy(h => h.MapIndex))
                {
                    var hubTile = MakeTile(hub, curMap);
                    hubTile.IsHub = true;
                    var dungeons = dungeonsByHub[hub.MapIndex].OrderBy(t => t.MapIndex).ToList();

                    _rows.Add(new GroupHeaderRow
                    {
                        Text = zh
                            ? $"{hubTile.Title} · 周边 {dungeons.Count} 处"
                            : $"{hubTile.Title} · {dungeons.Count} nearby",
                        Highlight = hubTile.IsCurrent,
                    });
                    EmitTileRow(new[] { hubTile }.Concat(dungeons));
                }

                if (leftovers.Count > 0)
                {
                    mapCount += leftovers.Count;
                    _rows.Add(new GroupHeaderRow
                    {
                        Text = zh ? "其他区域" : "Other Regions",
                        Highlight = false,
                    });
                    EmitTileRow(leftovers);
                }

                bool zhHeader = string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);
                _headerLabel.Text = zhHeader
                    ? $"世界总览 · {hubByIndex.Count} 城市群 · {mapCount} 地图（点击进入，滚轮翻页）"
                    : $"World Overview · {hubByIndex.Count} regions · {mapCount} maps (click to open, scroll to page)";
            }
            else
            {
                // No nav graph: fall back to a flat list of big-map records.
                var tiles = GameScene.MapInfoList.Values
                    .Where(r => r?.MapInfo != null && r.MapInfo.BigMap > 0)
                    .OrderBy(r => r.Index)
                    .Select(r => new MapTile
                    {
                        MapIndex = r.Index,
                        Title = string.IsNullOrEmpty(r.MapInfo.Title) ? $"Map {r.Index}" : r.MapInfo.Title,
                        BigMap = r.MapInfo.BigMap,
                        IsCurrent = r.Index == curMap,
                    })
                    .ToList();
                mapCount = tiles.Count;
                EmitTileRow(tiles);

                bool zhHeader = string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);
                _headerLabel.Text = zhHeader
                    ? $"世界总览 · {mapCount} 张地图（点击进入，滚轮翻页）"
                    : $"World Overview · {mapCount} maps (click to open, scroll to page)";
            }

            foreach (var row in _rows) _rowsTotalHeight += row.Height;
        }

        private void Scroll(int px)
        {
            int viewH = Size.Height - HeaderH;
            int maxPx = Math.Max(0, _rowsTotalHeight - viewH);
            _scrollPx = Math.Max(0, Math.Min(maxPx, _scrollPx + px));
        }

        private void ClickTile(Point p)
        {
            // MouseDown args carry GLOBAL screen coords — convert to panel-relative.
            p = new Point(p.X - DisplayLocation.X, p.Y - DisplayLocation.Y);

            int col = p.X / (TileW + GapX);
            if (col < 0 || col >= Cols) return;

            int y = p.Y - HeaderH + _scrollPx;
            foreach (var row in _rows)
            {
                if (y >= row.Height) { y -= row.Height; continue; }
                if (y < 0) return;

                if (row is TileGridRow grid)
                {
                    MapTile tile = grid.Tiles[col];
                    if (tile == null) return;
                    Visible = false;
                    ParentDialog?.SetTargetMap(tile.MapIndex);
                }
                return;
            }
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;

            int ox = DisplayLocation.X;
            int oy = DisplayLocation.Y;
            int viewH = Size.Height - HeaderH;

            DXManager.FillRect(new Rectangle(ox, oy, Size.Width, Size.Height), Color.FromArgb(216, 13, 15, 21));

            foreach (var label in _labels) label.Visible = false;
            foreach (var label in _headerLabels) label.Visible = false;

            int y = HeaderH - _scrollPx;
            int headerSlot = 0, tileSlot = 0;

            foreach (var row in _rows)
            {
                bool intersects = y + row.Height > HeaderH && y < HeaderH + viewH;

                if (intersects && row is GroupHeaderRow header && headerSlot < _headerLabels.Length)
                {
                    var label = _headerLabels[headerSlot++];
                    label.Text = header.Text;
                    label.ForeColour = header.Highlight ? Color.Gold : Color.FromArgb(222, 202, 146);
                    label.Location = new Point(6, y + 1);
                    label.Visible = true;
                }
                else if (intersects && row is TileGridRow grid)
                {
                    for (int col = 0; col < Cols; col++)
                    {
                        MapTile tile = grid.Tiles[col];
                        if (tile == null) continue;

                        Rectangle rect = TileRect(col);
                        Rectangle thumb = new Rectangle(ox + rect.X, oy + y, TileW, TileH - 18);
                        if (tile.BigMap > 0)
                            Libraries.MiniMap.Draw(tile.BigMap, thumb.Location, thumb.Size, Color.FromArgb(255, 255, 255));
                        else
                            DXManager.FillRect(thumb, Color.FromArgb(180, 24, 26, 34));

                        Color border = tile.IsCurrent ? Color.FromArgb(255, 216, 132)
                            : tile.IsHub ? Color.FromArgb(220, 180, 100)
                            : Color.FromArgb(150, 130, 118, 84);
                        DXManager.StrokeRect(thumb, border, 1);

                        if (tileSlot < _labels.Length)
                        {
                            var label = _labels[tileSlot++];
                            label.Text = tile.Title;
                            label.ForeColour = tile.IsCurrent ? Color.Gold : tile.IsHub ? Color.FromArgb(255, 216, 132) : Color.White;
                            label.Size = new Size(TileW, 16);
                            label.Location = new Point(rect.X, y + TileH - 18);
                            label.Visible = true;
                        }
                    }
                }

                y += row.Height;
            }

            base.DrawControl();
        }
    }

}
