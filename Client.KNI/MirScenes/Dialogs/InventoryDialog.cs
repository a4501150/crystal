using System;
using System.Drawing;
using System.Linq;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class InventoryDialog : MirImageControl
    {
        public MirImageControl WeightBar;
        public MirImageControl[] LockBar = new MirImageControl[10];
        public MirItemCell[] Grid;
        public MirItemCell[] QuestGrid;
        public MirItemCell[] BeltGrid;

        public MirButton CloseButton, ItemButton, ItemButton2, QuestButton, AddButton, DelItemButton, SortButton;
        public MirLabel GoldLabel, WeightLabel;
        public MirTextBox SearchTextBox;

        private MirLabel _titleLabel;
        private MirSkinTabBar _tabBar;
        private MirSkinInput _searchInput;
        private MirSkinProgressBar _weightProgressBar;
        private MirStatBadge _goldBadge;
        private MirLabel _slotSummaryLabel;
        private int _activeTab; // 0 = Bag1, 1 = Bag2, 2 = Quest
        private bool _suppressTabEvent;

        private bool _deleteMode;
        private Size _binSize;
        private MirImageControl _deleteCursorIcon;
        public bool DeleteMode => _deleteMode;

        public InventoryDialog()
        {
            const int w = 486, h = 562;
            Movable = true;
            Sort = true;
            Visible = false;
            Location = new Point(Settings.ScreenWidth - w - 16, 24);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("随身背包 · 40格", "Inventory · 40 Slots"), out _titleLabel, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            var c = layout.Content;
            var f = layout.Footer;

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            // Top 3 tabs via shared MirSkinTabBar (exact blueprint parity)
            _tabBar = new MirSkinTabBar
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, 23),
            };
            _tabBar.SetTabs(
                UiKitSkin.L("普通包裹 (1/2)", "Bag 1 (1/2)"),
                UiKitSkin.L("扩展包裹 (2/2)", "Bag 2 (2/2)"),
                UiKitSkin.L("任务物品栏", "Quest Bag"));
            _tabBar.SelectedIndex = 0;

            // Hidden proxy MirButtons so legacy public fields stay non-null & functional
            ItemButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            ItemButton2 = new MirButton { Parent = this, Visible = false, NotControl = true };
            QuestButton = new MirButton { Parent = this, Visible = false, NotControl = true };
            ItemButton.Click += (o, e) => OnTabSelected(0, e);
            ItemButton2.Click += (o, e) => OnTabSelected(1, e);
            QuestButton.Click += (o, e) => OnTabSelected(2, e);

            _tabBar.Tabs[0].Click += (o, e) => OnTabSelected(0, e);
            _tabBar.Tabs[1].Click += (o, e) => OnTabSelected(1, e);
            _tabBar.Tabs[2].Click += (o, e) => OnTabSelected(2, e);

            // Main 8x5 item grid frame (exact 44x40 pitch, 38x34 slots)
            int gridBoxY = c.Y + 33;
            int gridBoxH = 224;
            var gridBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, gridBoxY),
                Size = new Size(c.Width - 8, gridBoxH),
                NotControl = true,
            };

            const int cellW = 44, cellH = 40;
            const int slotW = 38, slotH = 34;
            int startX = gridBox.Location.X + (gridBox.Size.Width - 8 * cellW) / 2 + 3;
            int startY = gridBox.Location.Y + (gridBoxH - 5 * cellH) / 2 + 3;

            Grid = new MirItemCell[8 * 10];
            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 10; y++)
                {
                    int idx = 8 * y + x;
                    Grid[idx] = new MirItemCell
                    {
                        ItemSlot = 6 + idx,
                        GridType = MirGridType.Inventory,
                        Library = Libraries.Items,
                        Parent = this,
                        Size = new Size(slotW, slotH),
                        Location = new Point(startX + x * cellW, startY + (y % 5) * cellH),
                    };

                    if (idx >= 40)
                        Grid[idx].Visible = false;
                }
            }

            QuestGrid = new MirItemCell[8 * 5];
            for (int x = 0; x < 8; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    QuestGrid[8 * y + x] = new MirItemCell
                    {
                        ItemSlot = 8 * y + x,
                        GridType = MirGridType.QuestInventory,
                        Library = Libraries.Items,
                        Parent = this,
                        Size = new Size(slotW, slotH),
                        Location = new Point(startX + x * cellW, startY + y * cellH),
                        Visible = false,
                    };
                }
            }

            // Locked expansion rows (4 slots each) rendered cleanly in UiKit style
            for (int i = 0; i < LockBar.Length; i++)
            {
                int lx = startX + (i % 2) * (4 * cellW);
                int ly = startY + (i / 2) * cellH;
                int lw = 4 * cellW - (cellW - slotW);
                LockBar[i] = new MirImageControl
                {
                    Parent = this,
                    DrawImage = false,
                    DrawControlTexture = false,
                    Location = new Point(lx, ly),
                    Size = new Size(lw, slotH),
                    NotControl = true,
                    Visible = false,
                };
                int capturedIdx = i;
                LockBar[i].BeforeDraw += (o, e) =>
                {
                    if (!LockBar[capturedIdx].Visible) return;
                    var r = new Rectangle(LockBar[capturedIdx].DisplayLocation, LockBar[capturedIdx].Size);
                    DXManager.FillRect(r, Color.FromArgb(180, 18, 16, 14));
                    DXManager.StrokeRect(r, Color.FromArgb(180, 112, 92, 54), 1);
                };
                _ = new MirLabel
                {
                    Parent = LockBar[i],
                    AutoSize = false,
                    Location = new Point(0, 0),
                    Size = new Size(lw, slotH),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    ForeColour = UiKitSkin.MutedLabelColour,
                    Font = new Font(Settings.FontName, 7.5F),
                    OutLine = true,
                    NotControl = true,
                    Text = UiKitSkin.L("未解锁 (+4格)", "Locked (+4)"),
                };
            }

            // Embedded Quick-belt 6-slot strip (live MirItemCells bound to Inventory[0..5])
            int beltY = gridBoxY + gridBoxH + 8;
            _ = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, beltY),
                Size = new Size(c.Width - 8, 22),
                Text = UiKitSkin.L("快捷腰带栏 (1 - 6)", "Quick Belt (1 - 6)"),
            };
            var beltBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, beltY + 25),
                Size = new Size(c.Width - 8, 48),
                NotControl = true,
            };
            BeltGrid = new MirItemCell[6];
            for (int i = 0; i < 6; i++)
            {
                int bx = beltBox.Location.X + 18 + i * 54;
                int by = beltBox.Location.Y + 7;
                BeltGrid[i] = new MirItemCell
                {
                    ItemSlot = i,
                    GridType = MirGridType.Inventory,
                    Library = Libraries.Items,
                    Parent = this,
                    Size = new Size(slotW, slotH),
                    Location = new Point(bx, by),
                };
                _ = new MirLabel
                {
                    Parent = BeltGrid[i],
                    AutoSize = false,
                    Location = new Point(2, 1),
                    Size = new Size(16, 13),
                    Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(255, 224, 134),
                    OutLine = true,
                    NotControl = true,
                    Text = (i + 1).ToString(),
                };
            }
            _ = new MirLabel
            {
                Parent = beltBox,
                AutoSize = false,
                Location = new Point(beltBox.Size.Width - 110, 15),
                Size = new Size(100, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F),
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                Text = UiKitSkin.L("右键快速放入", "Right-click equip"),
            };

            // Divider + Weight & Gold row (character gold ONLY — 元宝 lives in GameShop/Market)
            int infoY = beltY + 80;
            _ = new MirDivider
            {
                Parent = this,
                Location = new Point(c.X + 4, infoY),
                Size = new Size(c.Width - 8, 6),
            };

            _ = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(c.X + 6, infoY + 14),
                Size = new Size(62, 18),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                ForeColour = UiKitSkin.WarmBodyColour,
                Font = new Font(Settings.FontName, 8F),
                OutLine = true,
                NotControl = true,
                Text = UiKitSkin.L("背包负重", "Weight"),
            };

            _weightProgressBar = new MirSkinProgressBar
            {
                Parent = this,
                Style = MirProgressStyle.Standard,
                Tone = MirProgressTone.Gold,
                Location = new Point(c.X + 68, infoY + 12),
                Size = new Size(212, 18),
                Ratio = 0f,
                LabelText = "0 / 0 (0%)",
            };

            // Keep WeightBar public field alive (invisible proxy for legacy callers)
            WeightBar = new MirImageControl
            {
                Parent = this,
                Location = _weightProgressBar.Location,
                Size = _weightProgressBar.Size,
                DrawImage = false,
                Visible = false,
                NotControl = true,
            };

            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(c.X + 288, infoY + 10),
                Size = new Size(c.Width - 292, 22),
                PrimaryColour = UiKitSkin.GoldValueColour,
                Bold = true,
                Text = "0",
            };

            // Transparent click overlay over gold badge so picking up gold works identically
            GoldLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = _goldBadge.Location,
                Size = _goldBadge.Size,
                BackColour = Color.Transparent,
                ForeColour = Color.Transparent,
                OutLine = false,
                Sound = SoundList.Gold,
                Hint = UiKitSkin.L("点击拾取/放下金币", "Click to pick up gold"),
            };
            GoldLabel.Click += (o, e) =>
            {
                if (GameScene.SelectedCell == null)
                    GameScene.PickedUpGold = !GameScene.PickedUpGold && GameScene.Gold > 0;
            };

            // Slot summary pill + Live item search input with placeholder
            int searchY = infoY + 42;
            var slotPill = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, searchY),
                Size = new Size(132, 24),
                NotControl = true,
            };
            _slotSummaryLabel = new MirLabel
            {
                Parent = slotPill,
                AutoSize = false,
                Location = new Point(4, 2),
                Size = new Size(124, 20),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                ForeColour = UiKitSkin.WarmBodyColour,
                Font = new Font(Settings.FontName, 8F),
                OutLine = true,
                NotControl = true,
                Text = "0 / 40",
            };
            WeightLabel = _slotSummaryLabel;

            _searchInput = new MirSkinInput
            {
                Parent = this,
                Location = new Point(c.X + 142, searchY),
                Size = new Size(c.Width - 146, 24),
                Placeholder = UiKitSkin.L("搜索背包物品...", "Search inventory..."),
                MaxLength = 30,
            };
            SearchTextBox = _searchInput.InnerTextBox;
            SearchTextBox.TextBox.TextChanged += (o, e) => ApplySearchFilter();

            // Footer action buttons
            SortButton = UiKitSkin.CreateButton(this, new Point(f.X + 4, f.Y + 1), new Size(88, 22),
                UiKitSkin.L("一键整理", "Sort"), MirButtonVariant.Standard, () =>
                {
                    if (GameScene.User == null || GameScene.User.Dead) return;
                    Network.Enqueue(new C.SortInventory());
                });

            AddButton = UiKitSkin.CreateButton(this, new Point(f.X + 98, f.Y + 1), new Size(88, 22),
                UiKitSkin.L("扩充包裹", "Expand"), MirButtonVariant.Standard, () =>
                {
                    if (GameScene.User.Inventory.Length >= 86) return;
                    int openLevel = (GameScene.User.Inventory.Length - 46) / 4;
                    int openGold = (1000000 + openLevel * 1000000);
                    MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExtraSlots4, openGold), MirMessageBoxButtons.OKCancel);
                    messageBox.OKButton.Click += (o, a) =>
                    {
                        Network.Enqueue(new C.Chat { Message = "@ADDINVENTORY" });
                    };
                    messageBox.Show();
                });

            DelItemButton = UiKitSkin.CreateButton(this, new Point(f.X + 192, f.Y + 1), new Size(88, 22),
                UiKitSkin.L("回收/丢弃", "Delete"), MirButtonVariant.Accent);
            DelItemButton.Click += DelItemButton_Click;

            _ = UiKitSkin.CreateButton(this, new Point(f.Right - 84, f.Y + 1), new Size(80, 22),
                UiKitSkin.L("关 闭", "Close"), MirButtonVariant.Standard, Hide);

            _deleteCursorIcon = new MirImageControl
            {
                Parent = GameScene.Scene,
                Library = Libraries.Prguse2,
                Index = 366,
                NotControl = true,
                Visible = false
            };

            UpdateTabSelection();
        }

        private void UpdateTabSelection()
        {
            _suppressTabEvent = true;
            if (_tabBar != null)
                _tabBar.SelectedIndex = _activeTab;
            _suppressTabEvent = false;
        }

        private void ApplySearchFilter()
        {
            string q = (SearchTextBox?.Text ?? string.Empty).Trim();
            bool filtering = q.Length > 0;

            void ApplyCells(MirItemCell[] cells)
            {
                if (cells == null) return;
                for (int i = 0; i < cells.Length; i++)
                {
                    var cell = cells[i];
                    if (cell == null) continue;
                    if (!filtering || cell.Item == null)
                    {
                        cell.SearchDimmed = false;
                        cell.SearchHighlighted = false;
                    }
                    else
                    {
                        string name = cell.Item.FriendlyName ?? cell.Item.Info?.Name ?? string.Empty;
                        bool match = name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                        cell.SearchDimmed = !match;
                        cell.SearchHighlighted = match;
                    }
                }
            }

            ApplyCells(Grid);
            ApplyCells(QuestGrid);
            ApplyCells(BeltGrid);
        }

        private void OnTabSelected(int tabIndex, EventArgs e)
        {
            if (_suppressTabEvent) return;

            if (GameScene.SelectedCell != null &&
                e is MouseEventArgs me &&
                me.Button == MouseButtons.Left &&
                (Control.ModifierKeys & Keys.Control) == Keys.Control)
            {
                if (tabIndex == 0)
                    TryMoveSelectedInventoryItem(false);
                else if (tabIndex == 1)
                    TryMoveSelectedInventoryItem(true);
                UpdateTabSelection();
                return;
            }

            if (GameScene.User != null && GameScene.User.Inventory.Length == 46 && tabIndex == 1)
            {
                UpdateTabSelection();
                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ExtraSlots8), MirMessageBoxButtons.OKCancel);
                messageBox.OKButton.Click += (o, a) =>
                {
                    Network.Enqueue(new C.Chat { Message = "@ADDINVENTORY" });
                };
                messageBox.Show();
                return;
            }

            if (tabIndex == 0)
                RefreshInventory();
            else if (tabIndex == 1)
                RefreshInventory2();
            else if (tabIndex == 2)
            {
                Reset();
                _activeTab = 2;
                UpdateTabSelection();
                foreach (var grid in QuestGrid)
                    grid.Visible = true;
                ApplySearchFilter();
            }
        }

        private bool TryMoveSelectedInventoryItem(bool toSecondBag)
        {
            var selected = GameScene.SelectedCell;
            if (selected == null || selected.Item == null || selected.Locked || selected.GridType != MirGridType.Inventory)
                return false;

            const int firstBagVisibleSlots = 40;
            int firstBagStart = GameScene.User.BeltIdx;
            int secondBagStart = firstBagStart + firstBagVisibleSlots;
            int inventoryLength = GameScene.User.Inventory.Length;

            bool targetIsSecond = toSecondBag;
            if (targetIsSecond && inventoryLength <= secondBagStart) return false;
            if (targetIsSecond && selected.ItemSlot >= secondBagStart) return false;
            if (!targetIsSecond && selected.ItemSlot >= firstBagStart && selected.ItemSlot < secondBagStart) return false;

            int start = targetIsSecond ? secondBagStart : firstBagStart;
            int end = targetIsSecond ? inventoryLength : secondBagStart;

            int? targetSlot = FindFirstEmptySlot(start, end, GameScene.User.Inventory);
            if (targetSlot == null) return false;

            Network.Enqueue(new C.MoveItem { Grid = MirGridType.Inventory, From = selected.ItemSlot, To = targetSlot.Value });

            selected.Locked = true;
            MirItemCell targetCell = Grid.FirstOrDefault(c => c.ItemSlot == targetSlot.Value);
            if (targetCell != null)
                targetCell.Locked = true;

            GameScene.SelectedCell = null;
            return true;
        }

        private static int? FindFirstEmptySlot(int start, int end, UserItem[] items)
        {
            for (int i = start; i < end; i++)
            {
                if (items[i] == null)
                    return i;
            }
            return null;
        }

        void Reset()
        {
            foreach (MirItemCell grid in QuestGrid)
                grid.Visible = false;

            foreach (MirItemCell grid in Grid)
                grid.Visible = false;

            for (int i = 0; i < LockBar.Length; i++)
                LockBar[i].Visible = false;
        }

        public void RefreshInventory()
        {
            Reset();
            _activeTab = 0;
            UpdateTabSelection();

            foreach (var grid in Grid)
                grid.Visible = grid.ItemSlot < 46;

            AddButton.Enabled = GameScene.User != null && GameScene.User.Inventory.Length < 86;
            ApplySearchFilter();
        }

        public void RefreshInventory2()
        {
            Reset();
            _activeTab = 1;
            UpdateTabSelection();

            foreach (var grid in Grid)
                grid.Visible = grid.ItemSlot >= 46 && grid.ItemSlot < GameScene.User.Inventory.Length;

            int openLevel = (GameScene.User.Inventory.Length - 46) / 4;
            for (int i = 0; i < LockBar.Length; i++)
                LockBar[i].Visible = i >= openLevel;

            AddButton.Enabled = openLevel < 10;
            ApplySearchFilter();
        }

        public void Process()
        {
            if (GameScene.User == null) return;

            int bagCapacity = Math.Max(0, GameScene.User.Inventory.Length - GameScene.User.BeltIdx);
            int used = 0;
            for (int i = GameScene.User.BeltIdx; i < GameScene.User.Inventory.Length; i++)
            {
                if (GameScene.User.Inventory[i] != null) used++;
            }

            if (_titleLabel != null)
                _titleLabel.Text = UiKitSkin.L($"随身背包 · {bagCapacity}格", $"Inventory · {bagCapacity} Slots");

            _slotSummaryLabel.Text = UiKitSkin.L($"已用 {used} / {bagCapacity} 格", $"Used {used} / {bagCapacity}");

            int curW = MapObject.User.CurrentBagWeight;
            int maxW = Math.Max(1, MapObject.User.Stats[Stat.BagWeight]);
            float pct = Math.Clamp(curW / (float)maxW, 0f, 1f);
            _weightProgressBar.Ratio = pct;
            _weightProgressBar.Tone = pct > 0.85f ? MirProgressTone.Hp : MirProgressTone.Gold;
            _weightProgressBar.LabelText = $"{curW} / {maxW} ({(int)(pct * 100)}%)";

            string goldStr = GameScene.Gold.ToString("###,###,##0");
            _goldBadge.Text = UiKitSkin.L($"金币  {goldStr}", $"Gold  {goldStr}");
            GoldLabel.Text = string.Empty;

            if (_deleteMode && _deleteCursorIcon != null && _deleteCursorIcon.Visible)
                UpdateDeleteCursorPos();
        }

        public MirItemCell GetCell(ulong id)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].Item == null || Grid[i].Item.UniqueID != id) continue;
                return Grid[i];
            }
            return null;
        }

        public MirItemCell GetQuestCell(ulong id)
        {
            return QuestGrid.FirstOrDefault(t => t.Item != null && t.Item.UniqueID == id);
        }

        public void DisplayItemGridEffect(ulong id, int type = 0)
        {
            MirItemCell cell = GetCell(id);
            if (cell == null || cell.Item == null) return;

            switch (type)
            {
                case 0:
                    var animEffect = new MirAnimatedControl
                    {
                        Animated = true,
                        AnimationCount = 9,
                        AnimationDelay = 150,
                        Index = 410,
                        Library = Libraries.Prguse,
                        Location = cell.Location,
                        Parent = this,
                        Loop = false,
                        NotControl = true,
                        UseOffSet = true,
                        Blending = true,
                        BlendingRate = 1F
                    };
                    animEffect.AfterAnimation += (o, e) => animEffect.Dispose();
                    SoundManager.PlaySound(20000 + (ushort)Spell.MagicShield * 10);
                    break;
            }
        }

        public override void OnMouseMove(MouseEventArgs e)
        {
            if (_deleteMode) UpdateDeleteCursorPos();
            base.OnMouseMove(e);
        }

        private void DelItemButton_Click(object sender, EventArgs e)
        {
            if (GameScene.SelectedCell != null &&
                GameScene.SelectedCell.GridType == MirGridType.Inventory &&
                GameScene.SelectedCell.Item != null)
            {
                PromptDelete(GameScene.SelectedCell);
                return;
            }
            ToggleDeleteMode(!_deleteMode);
        }

        public override void OnMouseClick(MouseEventArgs e)
        {
            if (_deleteMode && e.Button == MouseButtons.Right)
            {
                ToggleDeleteMode(false);
                return;
            }

            base.OnMouseClick(e);
        }

        public void ToggleDeleteMode(bool on)
        {
            _deleteMode = on;
            DelItemButton.UiKitActive = on;
            DelItemButton.Text = on ? UiKitSkin.L("退出丢弃", "Exit Del") : UiKitSkin.L("回收/丢弃", "Delete");

            if (_deleteCursorIcon != null)
            {
                _deleteCursorIcon.Visible = on;
                if (on)
                {
                    _deleteCursorIcon.Index = 366;
                    _binSize = _deleteCursorIcon.Library != null
                        ? _deleteCursorIcon.Library.GetSize(366)
                        : Size.Empty;
                    UpdateDeleteCursorPos();
                }
            }

            SoundManager.PlaySound(on ? SoundList.ButtonA : SoundList.ButtonB);
        }

        private void UpdateDeleteCursorPos()
        {
            if (!_deleteMode || _deleteCursorIcon == null || !_deleteCursorIcon.Visible) return;
            int x = CMain.MPoint.X - (_binSize.Width / 2);
            int y = CMain.MPoint.Y - _binSize.Height;
            _deleteCursorIcon.Location = new Point(x, y);
            _deleteCursorIcon.BringToFront();
        }

        public void PromptDelete(MirItemCell cell)
        {
            if (cell == null || cell.Item == null) return;

            var item = cell.Item;
            var name = item.FriendlyName;

            void CancelDelete()
            {
                GameScene.SelectedCell = null;
                cell.Locked = false;
                cell.Opacity = 1F;
                cell.Redraw();
                ToggleDeleteMode(false);
            }

            void DoDelete(ushort amt)
            {
                SendDeleteItem(item.UniqueID, amt, false);
                CancelDelete();
            }

            if (item.Count > 1)
            {
                var amountPrompt = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.DeleteItemAmountPrompt, name);
                var amountBox = new MirAmountBox(amountPrompt, item.Image, item.Count);

                amountBox.OKButton.Click += (o, a) =>
                {
                    var amt = (ushort)Math.Max(1, Math.Min(amountBox.Amount, item.Count));
                    DoDelete(amt);
                };

                if (amountBox.CancelButton != null)
                    amountBox.CancelButton.Click += (o, a) => CancelDelete();

                amountBox.Show();
            }
            else
            {
                var confirmPrompt = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.DeleteItemConfirmPrompt, name);
                var mb = new MirMessageBox(confirmPrompt, MirMessageBoxButtons.YesNo);
                mb.YesButton.Click += (o, a) => { DoDelete(1); };
                mb.NoButton.Click += (o, a) => { CancelDelete(); };
                mb.Show();
            }
        }

        private void SendDeleteItem(ulong uniqueId, ushort count, bool heroInventory)
        {
            Network.Enqueue(new C.DeleteItem { UniqueID = uniqueId, Count = count, HeroInventory = heroInventory });
        }
    }

    public sealed class BeltDialog : MirImageControl
    {
        public MirLabel[] Key = new MirLabel[6];
        public MirButton CloseButton, RotateButton;
        public MirItemCell[] Grid;
        private bool _vertical;

        public BeltDialog()
        {
            DrawImage = false;
            DrawControlTexture = false;
            BackColour = Color.Transparent;
            Movable = true;
            Sort = true;
            Visible = true;
            Size = new Size(308, 46);
            Location = GetDockedLocation();

            BeforeDraw += BeltPanel_BeforeDraw;

            Grid = new MirItemCell[6];
            for (int x = 0; x < 6; x++)
            {
                Grid[x] = new MirItemCell
                {
                    ItemSlot = x,
                    Size = new Size(38, 36),
                    GridType = MirGridType.Inventory,
                    Library = Libraries.Items,
                    Parent = this,
                    Location = new Point(8 + x * 44, 5),
                };

                Key[x] = new MirLabel
                {
                    Parent = this,
                    Size = new Size(18, 13),
                    Location = new Point(10 + x * 44, 6),
                    Font = new Font(Settings.FontName, 7F, FontStyle.Bold),
                    ForeColour = UiKitSkin.GoldTitleColour,
                    OutLine = true,
                    NotControl = true,
                    Text = (x + 1).ToString()
                };
            }

            RotateButton = UiKitSkin.CreateButton(this, new Point(274, 5), new Size(26, 17), "↻", MirButtonVariant.Slim, Flip);
            RotateButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Rotate);

            CloseButton = UiKitSkin.CreateButton(this, new Point(274, 24), new Size(26, 17), "×", MirButtonVariant.Slim, Hide);
            CloseButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CloseKey, CMain.InputKeys.GetKey(KeybindOptions.Belt));
        }

        public Point GetDockedLocation()
        {
            int mainX = GameScene.Scene?.MainDialog?.Location.X ?? 0;
            int mainW = GameScene.Scene?.MainDialog?.Size.Width ?? Settings.ScreenWidth;
            int rightEdge = mainX + mainW - 174;
            return new Point(rightEdge - Size.Width, Settings.ScreenHeight - 74);
        }

        private void BeltPanel_BeforeDraw(object sender, EventArgs e)
        {
            if (!Visible) return;
            UiKit.DrawNineSlice(UiKit.DefaultTheme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: 0.94f);
        }

        public void Flip()
        {
            _vertical = !_vertical;
            if (_vertical)
            {
                Size = new Size(50, 304);
                Location = new Point(6, 200);
                for (int x = 0; x < 6; x++)
                {
                    Grid[x].Location = new Point(6, 8 + x * 44);
                    Key[x].Location = new Point(8, 9 + x * 44);
                }
                RotateButton.Size = new Size(18, 22);
                RotateButton.Location = new Point(6, 274);
                CloseButton.Size = new Size(18, 22);
                CloseButton.Location = new Point(26, 274);
            }
            else
            {
                Size = new Size(308, 46);
                Location = GetDockedLocation();
                for (int x = 0; x < 6; x++)
                {
                    Grid[x].Location = new Point(8 + x * 44, 5);
                    Key[x].Location = new Point(10 + x * 44, 6);
                }
                RotateButton.Size = new Size(26, 17);
                RotateButton.Location = new Point(274, 5);
                CloseButton.Size = new Size(26, 17);
                CloseButton.Location = new Point(274, 24);
            }
        }

        public MirItemCell GetCell(ulong id)
        {
            for (int i = 0; i < Grid.Length; i++)
            {
                if (Grid[i].Item == null || Grid[i].Item.UniqueID != id) continue;
                return Grid[i];
            }
            return null;
        }
    }
}
