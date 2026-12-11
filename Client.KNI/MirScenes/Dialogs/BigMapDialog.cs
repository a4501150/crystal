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
using Shared.Data;
using SlimDX;
using Font = System.Drawing.Font;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class BigMapDialog : MirWindowFrame
    {
        private sealed class PoiEntry
        {
            public string Label;
            public int MapIndex;
            public Point Location;
            public BigMapNPCRow NpcRow;
            public ClientMovementInfo Movement;
            public bool IsPortal;
            public bool IsBoss;
        }

        private const int DirVisibleRows = 9;
        private const int DirRowPitch = 28;

        public MirLabel CoordinateLabel;
        public MirSkinButton CloseButton, WorldButton, MyLocationButton, TeleportToButton, SearchButton;
        public MirTextBox SearchTextBox => _searchInput?.InnerTextBox;

        public int TargetMapIndex;
        private DateTime NextSearchTime;

        public BigMapViewPort ViewPort;
        public WorldMapImage WorldMap;
        public WorldOverviewPanel WorldOverview;

        private MirSkinTabBar _tabBar;
        private MirInsetBox _mapFrameBox;
        private MirInsetBox _dirBox;
        private MirSkinScrollBar _dirScroll;
        private MirSkinInput _searchInput;
        private MirSkinInput _coordXInput;
        private MirSkinInput _coordYInput;
        private MirSkinButton _goCoordButton;
        private MirLabel _coordCaptionLabel;
        private MirLabel[] _dirRowLabels = new MirLabel[DirVisibleRows];
        private MirControl[] _dirRowHits = new MirControl[DirVisibleRows];

        private readonly List<PoiEntry> _poiEntries = new List<PoiEntry>();
        private int _selectedPoiIndex = -1;
        private int _scrollOffset;
        private int _activeTab;
        private bool _previewMode;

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
                    selectedNPC.NameLabel.ForeColour = UiKit.GoldValueColour;
                    if (ViewPort?.SelectedNPCIcon != null)
                    {
                        ViewPort.SelectedNPCIcon.Index = selectedNPC.Info.Icon;
                        ViewPort.SelectedNPCIcon.Visible = true;
                    }
                    var map = GameScene.Scene?.MapControl;
                    bool canTeleport = map != null && TargetMapIndex == map.Index && selectedNPC.Info.CanTeleportTo;
                    if (TeleportToButton != null)
                    {
                        TeleportToButton.Enabled = true;
                        TeleportToButton.Hint = canTeleport
                            ? UiKit.L("传送或自动寻路至该NPC", "Teleport or Auto-Path to NPC")
                            : UiKit.L("自动寻路至该NPC", "Auto-Path to selected NPC");
                    }
                    // Highlight matching POI row
                    for (int i = 0; i < _poiEntries.Count; i++)
                    {
                        if (_poiEntries[i].NpcRow == selectedNPC)
                        {
                            _selectedPoiIndex = i;
                            break;
                        }
                    }
                    RefreshPoiRows();
                }
                else
                {
                    if (ViewPort?.SelectedNPCIcon != null)
                        ViewPort.SelectedNPCIcon.Visible = false;
                    if (TeleportToButton != null)
                    {
                        TeleportToButton.Enabled = _selectedPoiIndex >= 0 || _previewMode;
                        TeleportToButton.Hint = string.Empty;
                    }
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
                if (!_previewMode)
                {
                    string mapTitle = currentRecord?.MapInfo?.Title ?? string.Empty;
                    Title = string.IsNullOrEmpty(mapTitle)
                        ? UiKit.L("玛法大地图 · 跨图自动寻路", "World Big Map · Auto-Nav")
                        : UiKit.L($"玛法大地图 · {mapTitle} (跨图自动寻路)", $"Big Map · {mapTitle} (Auto-Nav)");
                }
                if (ViewPort?.UserRadarDot != null)
                    ViewPort.UserRadarDot.Visible = currentRecord != null && GameScene.Scene?.MapControl != null && currentRecord.Index == GameScene.Scene.MapControl.Index;
                SetButtonsVisibility(true);
                RebuildPoiDirectory();
            }
        }

        public BigMapDialog()
        {
            const int w = 486, h = 520;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            NotControl = false;
            Visible = false;
            Title = UiKit.L("玛法大地图 · 比奇省 (跨图自动寻路)", "World Big Map (Cross-Map Auto-Nav)");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            SearchButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            SearchButton.Click += (o, e) => Search();

            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKit.L("当前地图", "Current Map"),
                UiKit.L("玛法全图总览", "World Overview"),
                UiKit.L("传送点目录", "Portals"),
                UiKit.L("世界首领", "World Bosses"));
            _tabBar.SelectedIndex = 0;
            _tabBar.SelectedChanged += (o, idx) => SwitchTab(idx);

            int topY = c.Y + 33;
            int mapW = 266;
            int bodyH = c.Height - 40;
            int mapPanelH = bodyH - 42;

            // Left: Map viewport frame
            _mapFrameBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, topY),
                Size = new Size(mapW, mapPanelH),
                NotControl = true,
            };

            ViewPort = new BigMapViewPort(new Rectangle(c.X + 10, topY + 6, mapW - 12, mapPanelH - 12))
            {
                Parent = this,
            };

            CoordinateLabel = new MirLabel
            {
                AutoSize = false,
                BackColour = Color.FromArgb(165, 16, 14, 12),
                ForeColour = UiKit.GoldValueColour,
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                OutLine = true,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Location = new Point(c.X + 12, topY + mapPanelH - 24),
                Size = new Size(92, 16),
                Parent = this,
                NotControl = true,
                Visible = false,
            };

            // Coordinate quick-go bar under map (exact blueprint layout)
            int cy = topY + bodyH - 34;
            _coordCaptionLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(c.X + 6, cy + 4),
                Size = new Size(38, 16),
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(204, 200, 190),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("坐标:", "Pos:"),
            };

            _coordXInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 46, cy),
                Size = new Size(56, 24),
                MaxLength = 4,
                Placeholder = "X",
            };
            _coordYInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 108, cy),
                Size = new Size(56, 24),
                MaxLength = 4,
                Placeholder = "Y",
            };
            _coordXInput.KeyPress += CoordInput_KeyPress;
            _coordYInput.KeyPress += CoordInput_KeyPress;

            _goCoordButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(c.X + 170, cy),
                Size = new Size(100, 24),
                Text = UiKit.L("定点寻路", "Auto-Route"),
            };
            _goCoordButton.Click += (o, e) => RouteToEnteredCoords();

            // Right: Searchable Directory (exact blueprint layout)
            int rx = c.X + mapW + 12;
            int rw = c.Right - rx - 4;
            _searchInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(rx, topY),
                Size = new Size(rw, 24),
                Placeholder = UiKit.L("搜索 NPC / 传送 / 怪物", "Search NPC / Portal"),
                MaxLength = Globals.MaxChatLength,
            };
            _searchInput.TextChanged += (o, e) =>
            {
                if (_previewMode) return;
                _scrollOffset = 0;
                RebuildPoiDirectory();
            };
            _searchInput.KeyPress += SearchTextBox_KeyPress;

            _dirBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(rx, topY + 30),
                Size = new Size(rw - 14, bodyH - 72),
                NotControl = true,
            };

            _dirScroll = new MirSkinScrollBar
            {
                Parent = this,
                Location = new Point(rx + rw - 12, topY + 30),
                Size = new Size(12, bodyH - 72),
                Maximum = 0,
                Value = 0,
            };
            _dirScroll.ValueChanged += (o, v) =>
            {
                _scrollOffset = v;
                RefreshPoiRows();
            };

            for (int i = 0; i < DirVisibleRows; i++)
            {
                int slot = i;
                var hit = new MirControl
                {
                    Parent = _dirBox,
                    Location = new Point(4, 5 + i * DirRowPitch),
                    Size = new Size(_dirBox.Size.Width - 8, 24),
                    BackColour = Color.Transparent,
                    DrawControlTexture = false,
                    Visible = false,
                    Sound = SoundList.ButtonA,
                };
                var lbl = new MirLabel
                {
                    Parent = hit,
                    AutoSize = false,
                    Location = new Point(4, 3),
                    Size = new Size(hit.Size.Width - 8, 18),
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.FromArgb(222, 220, 212),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    OutLine = true,
                    NotControl = true,
                };
                hit.Click += (o, e) => SelectPoiSlot(slot);
                hit.DoubleClick += (o, e) =>
                {
                    SelectPoiSlot(slot);
                    GoToSelectedPoi();
                };
                hit.MouseWheel += BigMap_MouseWheel;
                _dirRowHits[i] = hit;
                _dirRowLabels[i] = lbl;
            }

            TeleportToButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Hero,
                Location = new Point(rx, topY + bodyH - 36),
                Size = new Size(rw, 33),
                Text = UiKit.L("开始跨图寻路", "Start Auto-Route"),
            };
            TeleportToButton.Click += (o, e) => GoToSelectedPoi();

            // World overview & legacy world map overlay (Tab 1)
            WorldOverview = new WorldOverviewPanel(new Size(c.Width - 8, bodyH))
            {
                Parent = this,
                Location = new Point(c.X + 4, topY),
                Visible = false,
            };

            WorldMap = new WorldMapImage
            {
                Parent = this,
                Location = new Point(c.X + 4, topY),
                Visible = false,
            };

            // Footer buttons (exact blueprint coordinates)
            WorldButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 4, f.Y + 1),
                Size = new Size(110, 22),
                Text = UiKit.L("世界地图总览", "World Overview"),
            };
            WorldButton.Click += (o, e) =>
            {
                if (_activeTab == 1)
                {
                    SwitchTab(0);
                    if (TargetMapIndex > 0) SetTargetMap(TargetMapIndex);
                    else TargetMyLocation();
                }
                else
                {
                    OpenWorldOverview();
                }
            };

            MyLocationButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 120, f.Y + 1),
                Size = new Size(92, 22),
                Text = UiKit.L("定位自己", "My Position"),
            };
            MyLocationButton.Click += (o, e) =>
            {
                SwitchTab(0);
                TargetMyLocation();
            };

            var footerClose = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.Right - 86, f.Y + 1),
                Size = new Size(82, 22),
                Text = UiKit.L("关 闭", "Close"),
            };
            footerClose.Click += (o, e) => Hide();
        }

        private void SwitchTab(int idx)
        {
            _activeTab = Math.Clamp(idx, 0, 3);
            if (_tabBar != null && _tabBar.SelectedIndex != _activeTab)
                _tabBar.SelectedIndex = _activeTab;

            bool overview = _activeTab == 1;
            _mapFrameBox.Visible = !overview;
            ViewPort.Visible = !overview;
            _coordCaptionLabel.Visible = !overview;
            _coordXInput.Visible = !overview;
            _coordYInput.Visible = !overview;
            _goCoordButton.Visible = !overview;
            _searchInput.Visible = !overview;
            _dirBox.Visible = !overview;
            _dirScroll.Visible = !overview;
            TeleportToButton.Visible = !overview;
            WorldMap.Visible = false;
            WorldOverview.Visible = overview;

            if (overview)
            {
                SetButtonsVisibility(false);
                WorldOverview.Rebuild();
            }
            else
            {
                SetMovementButtonsVisibility(true);
                if (!_previewMode)
                {
                    _scrollOffset = 0;
                    RebuildPoiDirectory();
                }
            }
        }

        private void CoordInput_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == (char)Keys.Enter)
            {
                e.Handled = true;
                RouteToEnteredCoords();
            }
        }

        private void RouteToEnteredCoords()
        {
            if (!int.TryParse(_coordXInput.Text?.Trim(), out int tx) ||
                !int.TryParse(_coordYInput.Text?.Trim(), out int ty))
                return;

            var scene = GameScene.Scene;
            if (scene == null) return;
            int destMap = TargetMapIndex > 0 ? TargetMapIndex : (scene.MapControl?.Index ?? 0);
            string label = currentRecord?.MapInfo?.Title ?? scene.MapControl?.Title ?? string.Empty;

            if (scene.AutoPilot != null && scene.AutoPilot.StartRouteToCoord(destMap, new Point(tx, ty), label))
            {
                Hide();
                return;
            }

            if (scene.MapControl != null && destMap == scene.MapControl.Index && MapObject.User != null)
            {
                var path = scene.MapControl.PathFinder.FindPath(MapObject.User.CurrentLocation, new Point(tx, ty));
                if (path == null || path.Count == 0)
                {
                    scene.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CouldNotFindPath), ChatType.System);
                }
                else
                {
                    scene.MapControl.CurrentPath = path;
                    scene.MapControl.AutoPath = true;
                    Hide();
                }
            }
        }

        private void RebuildPoiDirectory()
        {
            _poiEntries.Clear();
            string query = (_searchInput?.Text ?? string.Empty).Trim();

            if (_activeTab == 0)
            {
                if (currentRecord != null)
                {
                    // Portals first, then NPCs on this map
                    foreach (var kv in currentRecord.MovementButtons)
                    {
                        var m = kv.Key;
                        string title = string.IsNullOrWhiteSpace(m.Title) ? UiKit.L("地图传送点", "Map Portal") : m.Title;
                        if (!MatchesQuery(title, query)) continue;
                        _poiEntries.Add(new PoiEntry
                        {
                            Label = title,
                            MapIndex = TargetMapIndex,
                            Location = m.Location,
                            Movement = m,
                            IsPortal = true,
                        });
                    }
                    foreach (var row in currentRecord.NPCButtons)
                    {
                        string name = row?.NameLabel?.Text ?? row?.Info?.Name ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(name) || !MatchesQuery(name, query)) continue;
                        _poiEntries.Add(new PoiEntry
                        {
                            Label = name,
                            MapIndex = TargetMapIndex,
                            Location = row.Info.Location,
                            NpcRow = row,
                        });
                    }
                }
            }
            else if (_activeTab == 2)
            {
                var graph = GameScene.Scene?.WorldNavGraph;
                if (currentRecord != null)
                {
                    foreach (var kv in currentRecord.MovementButtons)
                    {
                        var m = kv.Key;
                        string title = string.IsNullOrWhiteSpace(m.Title) ? UiKit.L("传送入口", "Portal") : m.Title;
                        if (!MatchesQuery(title, query)) continue;
                        _poiEntries.Add(new PoiEntry
                        {
                            Label = title,
                            MapIndex = TargetMapIndex,
                            Location = m.Location,
                            Movement = m,
                            IsPortal = true,
                        });
                    }
                }
                if (graph?.Portals != null && graph.Maps != null)
                {
                    var mapTitles = new Dictionary<int, string>();
                    foreach (var m in graph.Maps) mapTitles[m.MapIndex] = m.Title;
                    var seenDest = new HashSet<int>();
                    foreach (var p in graph.Portals)
                    {
                        if (p.SourceMapIndex != TargetMapIndex) continue;
                        if (!seenDest.Add(p.DestMapIndex)) continue;
                        string destName = mapTitles.TryGetValue(p.DestMapIndex, out var t) && !string.IsNullOrWhiteSpace(t) ? t : $"Map {p.DestMapIndex}";
                        if (!MatchesQuery(destName, query)) continue;
                        if (_poiEntries.Any(e => e.IsPortal && e.Movement?.Destination == p.DestMapIndex)) continue;
                        _poiEntries.Add(new PoiEntry
                        {
                            Label = destName,
                            MapIndex = p.SourceMapIndex,
                            Location = new Point(p.SourceX, p.SourceY),
                            IsPortal = true,
                        });
                    }
                }
            }
            else if (_activeTab == 3)
            {
                var graph = GameScene.Scene?.WorldNavGraph;
                if (graph?.Maps != null)
                {
                    string[] bossKeys = { "教主", "尸王", "赤月", "魔龙", "牛魔", "祖玛", "沃玛", "黄泉", "触龙", "藏宝", "Boss", "Temple", "Lair", "Hall", "Tomb", "Cavern" };
                    foreach (var m in graph.Maps)
                    {
                        if (string.IsNullOrWhiteSpace(m.Title)) continue;
                        bool isBossMap = bossKeys.Any(k => m.Title.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
                        if (!isBossMap) continue;
                        if (!MatchesQuery(m.Title, query)) continue;
                        Point entryPt = new Point(50, 50);
                        if (graph.Portals != null)
                        {
                            var portal = graph.Portals.FirstOrDefault(p => p.DestMapIndex == m.MapIndex);
                            if (portal != null)
                                entryPt = new Point(portal.DestX, portal.DestY);
                        }
                        _poiEntries.Add(new PoiEntry
                        {
                            Label = m.Title,
                            MapIndex = m.MapIndex,
                            Location = entryPt,
                            IsBoss = true,
                        });
                    }
                }
            }

            if (_poiEntries.Count == 0)
                _selectedPoiIndex = -1;
            else if (_selectedPoiIndex < 0 || _selectedPoiIndex >= _poiEntries.Count)
                _selectedPoiIndex = 0;

            int maxScroll = Math.Max(0, _poiEntries.Count - DirVisibleRows);
            _scrollOffset = Math.Clamp(_scrollOffset, 0, maxScroll);
            if (_dirScroll != null)
            {
                _dirScroll.Maximum = maxScroll;
                _dirScroll.Value = _scrollOffset;
            }
            if (TeleportToButton != null)
                TeleportToButton.Enabled = _selectedPoiIndex >= 0 || _previewMode;
            RefreshPoiRows();
        }

        private static bool MatchesQuery(string text, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            return text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void SelectPoiSlot(int slot)
        {
            int idx = _scrollOffset + slot;
            if (idx < 0 || idx >= _poiEntries.Count) return;
            _selectedPoiIndex = idx;
            var entry = _poiEntries[idx];
            if (!_previewMode)
            {
                _coordXInput.Text = entry.Location.X.ToString();
                _coordYInput.Text = entry.Location.Y.ToString();
                if (entry.NpcRow != null)
                    SelectedNPC = entry.NpcRow;
                else
                    SelectedNPC = null;
            }
            if (TeleportToButton != null) TeleportToButton.Enabled = true;
            RefreshPoiRows();
        }

        private void RefreshPoiRows()
        {
            for (int i = 0; i < DirVisibleRows; i++)
            {
                int idx = _scrollOffset + i;
                if (idx >= _poiEntries.Count)
                {
                    _dirRowHits[i].Visible = false;
                    continue;
                }
                bool sel = idx == _selectedPoiIndex;
                var entry = _poiEntries[idx];
                _dirRowHits[i].Visible = true;
                _dirRowLabels[i].Text = (sel ? "▶ " : "  ") + entry.Label;
                _dirRowLabels[i].ForeColour = sel
                    ? Color.FromArgb(255, 228, 134)
                    : (entry.IsBoss ? Color.FromArgb(255, 168, 138) : Color.FromArgb(222, 220, 212));
                _dirRowLabels[i].Font = sel
                    ? new Font(Settings.FontName, 8F, FontStyle.Bold)
                    : new Font(Settings.FontName, 8F);
            }
        }

        private void GoToSelectedPoi()
        {
            if (_previewMode) return;
            if (_selectedPoiIndex >= 0 && _selectedPoiIndex < _poiEntries.Count)
            {
                var entry = _poiEntries[_selectedPoiIndex];
                if (entry.NpcRow != null)
                {
                    SelectedNPC = entry.NpcRow;
                    TeleportToNPC();
                    return;
                }
                var scene = GameScene.Scene;
                if (scene?.AutoPilot != null)
                {
                    int targetMap = entry.IsPortal && entry.Movement != null ? entry.Movement.Destination : entry.MapIndex;
                    if (entry.IsPortal && entry.Movement != null)
                    {
                        if (scene.AutoPilot.StartRouteToCoord(entry.MapIndex, entry.Location, entry.Label))
                        {
                            Hide();
                            return;
                        }
                    }
                    else if (scene.AutoPilot.StartRouteToCoord(targetMap, entry.Location, entry.Label))
                    {
                        Hide();
                        return;
                    }
                }
            }
            if (SelectedNPC != null)
            {
                TeleportToNPC();
                return;
            }
            RouteToEnteredCoords();
        }

        private void MakeCoordinateLabel()
        {
            if (CoordinateLabel != null)
                CoordinateLabel.Text = $"[ {MouseLocation.X}, {MouseLocation.Y} ]";
        }

        public void ShowCoordinateLabel()
        {
            if (CoordinateLabel != null) CoordinateLabel.Visible = true;
        }

        public void HideCoordinateLabel()
        {
            if (CoordinateLabel != null) CoordinateLabel.Visible = false;
        }

        public void WorldMapSetup(WorldMapSetup setup)
        {
            WorldMap.MakeButtons(setup.Icons);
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
            _previewMode = false;
            if (ViewPort != null) ViewPort.PreviewMode = false;

            var map = GameScene.Scene?.MapControl;
            if (MapObject.User != null)
            {
                _coordXInput.Text = MapObject.User.CurrentLocation.X.ToString();
                _coordYInput.Text = MapObject.User.CurrentLocation.Y.ToString();
            }

            base.Show();

            if (map == null || map.BigMap <= 0)
                OpenWorldOverview();
            else
            {
                SwitchTab(0);
                TargetMyLocation();
            }
        }

        private void TargetMyLocation()
        {
            var map = GameScene.Scene?.MapControl;
            if (map == null) return;
            SetTargetMap(map.Index);
        }

        public void SetTargetMap(int MapIndex)
        {
            TargetMapIndex = MapIndex;
            CurrentRecord = null;
            _scrollOffset = 0;
            WorldMap.Visible = false;
            if (_activeTab == 1) SwitchTab(0);
            if (WorldOverview != null) WorldOverview.Visible = false;
            if (ViewPort != null) ViewPort.Visible = true;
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
            // Legacy BigMapNPCRows remain hidden; unified directory renders them inside _dirBox.
            foreach (var row in currentRecord.NPCButtons)
                row.Visible = false;
        }

        private void SetMovementButtonsVisibility(bool visible)
        {
            if (currentRecord == null) return;
            foreach (var button in currentRecord.MovementButtons.Values)
                button.Visible = visible && _activeTab != 1;
        }

        public void BigMap_MouseWheel(object sender, MouseEventArgs e)
        {
            int count = e.Delta / SystemInformation.MouseWheelScrollDelta;
            int maxScroll = Math.Max(0, _poiEntries.Count - DirVisibleRows);
            if (count > 0 && _scrollOffset > 0)
            {
                _scrollOffset--;
                _dirScroll.Value = _scrollOffset;
                RefreshPoiRows();
            }
            else if (count < 0 && _scrollOffset < maxScroll)
            {
                _scrollOffset++;
                _dirScroll.Value = _scrollOffset;
                RefreshPoiRows();
            }
        }

        /// <summary>Chunked world overview: every map as a clickable tile.</summary>
        public void OpenWorldOverview()
        {
            SwitchTab(1);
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

            if (scene?.AutoPilot != null &&
                scene.AutoPilot.StartRouteToNpcAt(TargetMapIndex, SelectedNPC.Info.Location, SelectedNPC.Info.ObjectID, SelectedNPC.Info.Name))
            {
                Hide();
            }
        }

        private void Search()
        {
            string query = (_searchInput?.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(query)) return;
            if (CMain.Now < NextSearchTime) return;

            NextSearchTime = CMain.Now.AddSeconds(1);
            Network.Enqueue(new C.SearchMap { Text = query });
        }

        public void SearchTextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (sender == null || e.KeyChar != (char)Keys.Enter) return;
            e.Handled = true;
            Search();
        }

        /// <summary>Populates this live BigMapDialog with blueprint preview state for /ui/components.</summary>
        public void ApplyPreviewData()
        {
            _previewMode = true;
            Movable = false;
            Visible = true;
            Title = "玛法大地图 · 比奇省 (跨图自动寻路)";
            SwitchTab(0);
            _coordXInput.Text = "332";
            _coordYInput.Text = "268";
            if (ViewPort != null) ViewPort.PreviewMode = true;

            _poiEntries.Clear();
            string[] pois =
            {
                "沃玛森林入口", "比奇城主府", "铁匠铺老板", "药店掌柜",
                "仓库保管员", "毒蛇山谷传送", "兽人古墓一层", "比奇矿区入口",
            };
            for (int i = 0; i < pois.Length; i++)
                _poiEntries.Add(new PoiEntry { Label = pois[i], MapIndex = 1, Location = new Point(332, 268) });

            _selectedPoiIndex = 0;
            _scrollOffset = 0;
            _dirScroll.Maximum = 14;
            _dirScroll.Value = 0;
            TeleportToButton.Enabled = true;
            RefreshPoiRows();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CoordinateLabel = null;
                CloseButton = null;
                WorldButton = null;
                MyLocationButton = null;
                TeleportToButton = null;
                SearchButton = null;
            }
            base.Dispose(disposing);
        }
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

                button.Click += (o, e) => GameScene.Scene?.BigMapDialog?.SetTargetMap(icon.MapIndex);
                button.MouseEnter += (o, e) =>
                {
                    TitleLabel.Text = icon.Title;
                    TitleLabel.Location = new Point(Size.Width / 2 - TitleLabel.Size.Width / 2, 10);
                };
                button.MouseLeave += (o, e) => TitleLabel.Text = string.Empty;

                ButtonList.Add(button);
            }
        }
    }

    public sealed class BigMapViewPort : MirControl
    {
        private readonly Rectangle _boundsRect;
        BigMapDialog ParentDialog;
        float ScaleX;
        float ScaleY;
        public MirImageControl SelectedNPCIcon, UserRadarDot;
        public bool PreviewMode;

        private readonly List<MirLabel> QuestMarkers = new List<MirLabel>();
        private readonly MirLabel _previewPortalLabel, _previewCityLabel, _previewBossLabel;

        int BigMap_MouseCoordsProcessing_OffsetX, BigMap_MouseCoordsProcessing_OffsetY;

        public MirImageControl[] Players;
        public static Dictionary<string, Point> PlayerLocations = new Dictionary<string, Point>();

        public BigMapViewPort(Rectangle boundsRect)
        {
            _boundsRect = boundsRect;
            NotControl = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Location = boundsRect.Location;
            Size = boundsRect.Size;

            SelectedNPCIcon = new MirImageControl
            {
                Library = Libraries.MapLinkIcon,
                NotControl = false,
                Parent = this,
                Visible = false
            };
            SelectedNPCIcon.MouseEnter += (o, e) =>
            {
                if (ParentDialog?.SelectedNPC != null)
                    ParentDialog.MouseLocation = ParentDialog.SelectedNPC.Info.Location;
            };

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

            _previewPortalLabel = new MirLabel
            {
                Parent = this, AutoSize = false, Location = new Point(12, 12), Size = new Size(104, 15),
                Font = new Font(Settings.FontName, 7F), ForeColour = Color.FromArgb(148, 226, 255),
                OutLine = true, NotControl = true, Visible = false, Text = "沃玛森林传送门",
            };
            _previewCityLabel = new MirLabel
            {
                Parent = this, AutoSize = false, Location = new Point(82, 180), Size = new Size(122, 16),
                Font = new Font(Settings.FontName, 7F, FontStyle.Bold), ForeColour = Color.FromArgb(255, 228, 146),
                OutLine = true, NotControl = true, Visible = false, Text = "比奇主城 (332,268)",
            };
            _previewBossLabel = new MirLabel
            {
                Parent = this, AutoSize = false, Location = new Point(154, 154), Size = new Size(92, 15),
                Font = new Font(Settings.FontName, 7F), ForeColour = Color.FromArgb(255, 138, 118),
                OutLine = true, NotControl = true, Visible = false, Text = "◆尸王殿入口",
            };

            BeforeDraw += (o, e) => OnBeforeDraw();
            MouseMove += UpdateBigMapCoordinates;
            MouseEnter += (o, e) => ParentDialog?.ShowCoordinateLabel();
            MouseLeave += (o, e) => ParentDialog?.HideCoordinateLabel();
            ParentChanged += (o, e) => SetParent();
            MouseDown += OnMouseClick;
        }

        private void SetParent()
        {
            ParentDialog = Parent as BigMapDialog;
        }

        private void UpdateBigMapCoordinates(object sender, MouseEventArgs e)
        {
            if (ScaleX <= 0.0001f || ScaleY <= 0.0001f || ParentDialog == null) return;
            int mx = (int)((e.Location.X - BigMap_MouseCoordsProcessing_OffsetX) / ScaleX);
            int my = (int)((e.Location.Y - BigMap_MouseCoordsProcessing_OffsetY) / ScaleY);
            ParentDialog.MouseLocation = new Point(mx, my);
        }

        private void OnMouseClick(object sender, MouseEventArgs e)
        {
            if (PreviewMode || ScaleX <= 0.0001f || ScaleY <= 0.0001f || ParentDialog == null) return;

            int X = (int)((e.Location.X - BigMap_MouseCoordsProcessing_OffsetX) / ScaleX);
            int Y = (int)((e.Location.Y - BigMap_MouseCoordsProcessing_OffsetY) / ScaleY);

            var scene = GameScene.Scene;
            if (scene?.AutoPilot != null)
            {
                string label = ParentDialog.CurrentRecord?.MapInfo?.Title ?? string.Empty;
                if (scene.AutoPilot.StartRouteToCoord(ParentDialog.TargetMapIndex, new Point(X, Y), label))
                    return;
            }

            if (scene?.MapControl != null && ParentDialog.TargetMapIndex == scene.MapControl.Index && MapObject.User != null)
            {
                var path = scene.MapControl.PathFinder.FindPath(MapObject.User.CurrentLocation, new Point(X, Y));
                if (path == null || path.Count == 0)
                {
                    scene.ChatDialog?.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CouldNotFindPath), ChatType.System);
                }
                else
                {
                    scene.MapControl.CurrentPath = path;
                    scene.MapControl.AutoPath = true;
                }
            }
        }

        private void DrawStylizedFallback()
        {
            Location = _boundsRect.Location;
            Size = _boundsRect.Size;
            var inner = new Rectangle(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            DXManager.FillRect(inner, Color.FromArgb(245, 24, 30, 22));
            DXManager.FillRect(new Rectangle(inner.X, inner.Y + 210, inner.Width, Math.Min(34, Math.Max(0, inner.Height - 210))), Color.FromArgb(180, 24, 52, 74));
            DXManager.FillRect(new Rectangle(inner.X + 18, inner.Y + 20, 96, 86), Color.FromArgb(145, 36, 48, 30));
            DXManager.StrokeRect(new Rectangle(inner.X + 86, inner.Y + 92, 92, 88), Color.FromArgb(220, 152, 128, 78), 2);
            for (int k = 0; k < 12; k++)
                DXManager.FillRect(new Rectangle(inner.X + 126 - k * 7, inner.Y + 132 - k * 8, 5, 5), Color.FromArgb(240, 255, 214, 82));
            DXManager.FillRect(new Rectangle(inner.X + 124, inner.Y + 130, 7, 7), Color.White);
            DXManager.FillRect(new Rectangle(inner.X + 42, inner.Y + 36, 8, 8), Color.FromArgb(255, 118, 220, 255));
            DXManager.FillRect(new Rectangle(inner.X + 150, inner.Y + 114, 6, 6), Color.FromArgb(255, 92, 232, 118));
            DXManager.FillRect(new Rectangle(inner.X + 204, inner.Y + 178, 7, 7), Color.FromArgb(255, 242, 84, 72));
        }

        private void OnBeforeDraw()
        {
            if (Parent == null || !Parent.Visible) return;

            if (PreviewMode)
            {
                _previewPortalLabel.Visible = true;
                _previewCityLabel.Visible = true;
                _previewBossLabel.Visible = true;
                DrawStylizedFallback();
                return;
            }

            _previewPortalLabel.Visible = false;
            _previewCityLabel.Visible = false;
            _previewBossLabel.Visible = false;

            if (ParentDialog == null || !GameScene.MapInfoList.TryGetValue(ParentDialog.TargetMapIndex, out BigMapRecord currentRecord))
            {
                Location = _boundsRect.Location;
                Size = _boundsRect.Size;
                DXManager.FillRect(new Rectangle(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height), Color.FromArgb(240, 20, 22, 20));
                return;
            }

            ParentDialog.CurrentRecord = currentRecord;
            int index = currentRecord.MapInfo.BigMap;
            if (index <= 0)
            {
                Location = _boundsRect.Location;
                Size = _boundsRect.Size;
                DXManager.FillRect(new Rectangle(DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height), Color.FromArgb(240, 20, 22, 20));
                return;
            }

            Size rawSize = Libraries.MiniMap.GetSize(index);
            if (rawSize.Width <= 0 || rawSize.Height <= 0)
                rawSize = _boundsRect.Size;

            // Fit proportionally within _boundsRect
            float fit = Math.Min(_boundsRect.Width / (float)rawSize.Width, _boundsRect.Height / (float)rawSize.Height);
            int drawW = Math.Max(1, (int)Math.Round(rawSize.Width * fit));
            int drawH = Math.Max(1, (int)Math.Round(rawSize.Height * fit));
            Location = new Point(_boundsRect.X + (_boundsRect.Width - drawW) / 2, _boundsRect.Y + (_boundsRect.Height - drawH) / 2);
            Size = new Size(drawW, drawH);

            BigMap_MouseCoordsProcessing_OffsetX = DisplayLocation.X;
            BigMap_MouseCoordsProcessing_OffsetY = DisplayLocation.Y;

            ScaleX = Size.Width / (float)Math.Max(1, currentRecord.MapInfo.Width);
            ScaleY = Size.Height / (float)Math.Max(1, currentRecord.MapInfo.Height);

            DXManager.FillRect(new Rectangle(Parent.DisplayLocation.X + _boundsRect.X, Parent.DisplayLocation.Y + _boundsRect.Y, _boundsRect.Width, _boundsRect.Height), Color.FromArgb(240, 18, 20, 18));
            Libraries.MiniMap.Draw(index, DisplayLocation, Size, Color.FromArgb(255, 255, 255));

            var map = GameScene.Scene?.MapControl;
            if (map != null && ParentDialog.TargetMapIndex == map.Index && MapObject.User != null)
            {
                // Draw active AutoPath / Dijkstra route breadcrumb trail
                if (map.CurrentPath != null && map.CurrentPath.Count > 1)
                {
                    int step = Math.Max(1, map.CurrentPath.Count / 40);
                    for (int i = 0; i < map.CurrentPath.Count; i += step)
                    {
                        var pt = map.CurrentPath[i].Location;
                        int px = DisplayLocation.X + (int)(pt.X * ScaleX);
                        int py = DisplayLocation.Y + (int)(pt.Y * ScaleY);
                        DXManager.FillRect(new Rectangle(px - 1, py - 1, 3, 3), Color.FromArgb(240, 255, 214, 82));
                    }
                }

                foreach (var ob in MapControl.Objects.Values)
                {
                    if (ob.Race == ObjectType.Item || ob.Dead || ob.Race == ObjectType.Spell || ob.ObjectID == MapObject.User.ObjectID) continue;
                    float x = (ob.CurrentLocation.X * ScaleX) + DisplayLocation.X;
                    float y = (ob.CurrentLocation.Y * ScaleY) + DisplayLocation.Y;

                    Color colour;
                    if (GroupDialog.GroupList.Contains(ob.Name) || ob.Name.EndsWith(string.Format("({0})", MapObject.User.Name)))
                        colour = Color.FromArgb(90, 170, 255);
                    else if (ob is PlayerObject)
                        colour = Color.White;
                    else if (ob is NPCObject || ob.AI == 6)
                        colour = Color.FromArgb(92, 232, 118);
                    else
                        colour = Color.FromArgb(242, 84, 72);

                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 2, 2), new Vector3(x - 0.5f, y - 0.5f, 0.0F), colour);
                }

                float ux = MapObject.User.CurrentLocation.X * ScaleX;
                float uy = MapObject.User.CurrentLocation.Y * ScaleY;
                var s = UserRadarDot.Size;
                UserRadarDot.Location = new Point((int)ux - s.Width / 2, (int)uy - s.Height / 2);

                if (GroupDialog.GroupList.Count > 0 && GameScene.Scene.GroupDialog?.GroupMembers != null)
                {
                    for (int i = 0; i < Math.Min(Players.Length, GameScene.Scene.GroupDialog.GroupMembers.Length); i++)
                    {
                        string groupMembersName = GameScene.Scene.GroupDialog.GroupMembers[i].Text;
                        Players[i].Visible = false;

                        foreach (var groupMembersMap in GroupDialog.GroupMembersMap.Where(x => x.Key == groupMembersName && x.Value == map.Title))
                        {
                            foreach (var groupMemberLocation in PlayerLocations.Where(x => x.Key == groupMembersMap.Key))
                            {
                                float alteredX = groupMemberLocation.Value.X * ScaleX;
                                float alteredY = groupMemberLocation.Value.Y * ScaleY;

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
                        Players[i].Visible = false;
                }
            }
            else
            {
                for (int i = 0; i < Players.Length; i++)
                    Players[i].Visible = false;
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
                        marker.Location = new Point((int)x - 4, (int)y - 18);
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
                            Location = new Point((int)x - 4, (int)y - 18),
                            NotControl = true,
                            OutLine = true,
                            Parent = this,
                            Visible = true,
                            Text = text,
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
                name = string.Empty;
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

            MouseWheel += (o, e) => ParentDialog?.BigMap_MouseWheel(o, e);
            ParentChanged += (o, e) => SetParent();
            Click += (o, e) => Select();
            DoubleClick += (o, e) =>
            {
                if (ParentDialog == null) return;
                ParentDialog.SelectedNPC = this;
                ParentDialog.GoToSelectedNPC();
            };
        }

        private void SetParent()
        {
            ParentDialog = Parent as BigMapDialog;
        }

        private void Select()
        {
            if (ParentDialog == null) return;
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

        private const int TileW = 140, TileH = 82, GapX = 8, GapY = 8, HeaderH = 22, HeaderRowH = 18;
        private const int Cols = 3, VisRows = 5;

        private readonly List<Row> _rows = new List<Row>();
        private int _rowsTotalHeight;
        private int _scrollPx;
        private readonly MirLabel[] _labels;
        private readonly MirLabel[] _headerLabels;
        private readonly MirLabel _headerLabel;

        private BigMapDialog ParentDialog;

        public WorldOverviewPanel(Size size)
        {
            Size = size;
            NotControl = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Visible = false;

            ParentChanged += (o, e) => ParentDialog = Parent as BigMapDialog;

            _headerLabel = new MirLabel
            {
                AutoSize = false,
                BackColour = Color.Transparent,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                ForeColour = UiKit.GoldValueColour,
                Location = new Point(8, 3),
                Size = new Size(size.Width - 16, 18),
                OutLine = true,
                NotControl = true,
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
                    Font = new Font(Settings.FontName, 7.5F),
                    ForeColour = Color.White,
                    NotControl = true,
                    OutLine = true,
                    Parent = this,
                    Visible = false,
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
            return new Rectangle(8 + col * (TileW + GapX), 0, TileW, TileH);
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

                var hubByIndex = new Dictionary<int, WorldNavMapNode>();
                foreach (var m in bigMaps.Where(m => npcMaps.Contains(m.MapIndex)))
                    hubByIndex[m.MapIndex] = m;

                var adj = new Dictionary<int, List<int>>();
                foreach (var p in graph.Portals)
                {
                    if (!adj.TryGetValue(p.SourceMapIndex, out var srcList)) adj[p.SourceMapIndex] = srcList = new List<int>();
                    if (!srcList.Contains(p.DestMapIndex)) srcList.Add(p.DestMapIndex);
                    if (!adj.TryGetValue(p.DestMapIndex, out var dstList)) adj[p.DestMapIndex] = dstList = new List<int>();
                    if (!dstList.Contains(p.SourceMapIndex)) dstList.Add(p.SourceMapIndex);
                }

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

                int currentHub = owner.TryGetValue(curMap, out var curOwner) ? curOwner.MapIndex
                    : hubByIndex.ContainsKey(curMap) ? curMap : -1;

                bool zh = UiKit.IsChinese();
                foreach (var hub in hubByIndex.Values
                             .OrderBy(h => h.MapIndex == currentHub ? 0 : 1)
                             .ThenBy(h => h.MapIndex))
                {
                    var hubTile = MakeTile(hub, curMap);
                    hubTile.IsHub = true;
                    var dungeons = dungeonsByHub[hub.MapIndex].OrderBy(t => t.MapIndex).ToList();

                    _rows.Add(new GroupHeaderRow
                    {
                        Text = zh ? $"{hubTile.Title} · 周边 {dungeons.Count} 处" : $"{hubTile.Title} · {dungeons.Count} nearby",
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

                _headerLabel.Text = zh
                    ? $"世界总览 · {hubByIndex.Count} 城市群 · {mapCount} 地图（点击进入，滚轮翻页）"
                    : $"World Overview · {hubByIndex.Count} regions · {mapCount} maps (click to open, scroll)";
            }
            else
            {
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

                _headerLabel.Text = UiKit.L($"世界总览 · {mapCount} 张地图（点击进入，滚轮翻页）", $"World Overview · {mapCount} maps");
            }

            foreach (var row in _rows) _rowsTotalHeight += row.Height;
        }

        private void Scroll(int px)
        {
            int viewH = Size.Height - HeaderH - 8;
            int maxPx = Math.Max(0, _rowsTotalHeight - viewH);
            _scrollPx = Math.Max(0, Math.Min(maxPx, _scrollPx + px));
        }

        private void ClickTile(Point p)
        {
            p = new Point(p.X - DisplayLocation.X, p.Y - DisplayLocation.Y);
            int col = (p.X - 8) / (TileW + GapX);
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
            int viewH = Size.Height - HeaderH - 6;

            UiKit.DrawNineSlice(UiKit.DefaultTheme, "inset", ox, oy, Size.Width, Size.Height);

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
                    label.Location = new Point(8, y + 1);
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
