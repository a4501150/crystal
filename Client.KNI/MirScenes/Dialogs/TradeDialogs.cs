using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class TradeDialog : MirWindowFrame
    {
        public MirItemCell[] Grid;
        public MirItemCell[] PartnerGrid;
        public MirLabel NameLabel, GoldLabel;
        public MirSkinButton ConfirmButton;

        private MirSectionHeader _partnerHeader, _myHeader;
        private MirLabel _partnerGoldLabel, _partnerStatusLabel, _myGoldStatusLabel;
        private MirSkinInput _goldInput;
        private MirSkinButton _lockButton, _putGoldButton;

        public TradeDialog()
        {
            const int w = 486, h = 514;
            Movable = true;
            Sort = true;
            Visible = false;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowWatermark = true;
            ShowHeader = true;
            ShowCloseButton = true;
            Title = UiKit.L("安全交易", "Secure Trade");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2 - 20);
            CloseClicked += (o, e) =>
            {
                Hide();
                GameScene.Scene?.GuestTradeDialog?.Hide();
                TradeCancel();
            };

            NameLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            var c = ContentBounds;
            var f = FooterBounds;

            const int slotW = 38, slotH = 34;

            // --- TOP SECTION: Partner Offer (exact BuildTradeDialog layout) ---
            int y = c.Y + 6;
            _partnerHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, y),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L("对方物品", "Partner Offer"),
            };
            y += 28;

            var topGrid = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, y),
                Size = new Size(256, 94),
                NotControl = true,
            };

            PartnerGrid = new MirItemCell[5 * 2];
            for (int r = 0; r < 2; r++)
            for (int col = 0; col < 5; col++)
            {
                int idx = r * 5 + col;
                PartnerGrid[idx] = new MirItemCell
                {
                    ItemSlot = idx,
                    GridType = MirGridType.GuestTrade,
                    Parent = this,
                    Size = new Size(slotW, slotH),
                    Location = new Point(topGrid.Location.X + 12 + col * 48, topGrid.Location.Y + 10 + r * 38),
                };
            }

            var topInfo = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 266, y),
                Size = new Size(c.Width - 270, 94),
                NotControl = true,
            };
            _ = new MirLabel
            {
                Parent = topInfo, AutoSize = false, Location = new Point(10, 10), Size = new Size(topInfo.Size.Width - 20, 18),
                Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.MutedLabelColour, OutLine = true, NotControl = true,
                Text = UiKit.L("对方出价金币", "Partner Gold Offer"),
            };
            _partnerGoldLabel = new MirLabel
            {
                Parent = topInfo, AutoSize = false, Location = new Point(10, 32), Size = new Size(topInfo.Size.Width - 20, 22),
                Font = new Font(Settings.FontName, 10F, FontStyle.Bold), ForeColour = UiKit.GoldValueColour, OutLine = true, NotControl = true,
                Text = UiKit.L("0 金币", "0 Gold"),
            };
            _partnerStatusLabel = new MirLabel
            {
                Parent = topInfo, AutoSize = false, Location = new Point(10, 64), Size = new Size(topInfo.Size.Width - 20, 18),
                Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.PositiveColour, OutLine = true, NotControl = true,
                Text = UiKit.L("请仔细核对物品与金币", "Verify items & gold"),
            };

            y += 108;
            _ = new MirDivider { Parent = this, Location = new Point(c.X + 4, y), Size = new Size(c.Width - 8, 6) };
            y += 16;

            // --- BOTTOM SECTION: Local Player Offer ---
            _myHeader = new MirSectionHeader
            {
                Parent = this,
                Location = new Point(c.X + 4, y),
                Size = new Size(c.Width - 8, 22),
                Text = UiKit.L("己方物品   [编辑中]", "Your Offer   [Editing]"),
            };
            y += 28;

            var botGrid = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, y),
                Size = new Size(256, 94),
                NotControl = true,
            };

            Grid = new MirItemCell[5 * 2];
            for (int r = 0; r < 2; r++)
            for (int col = 0; col < 5; col++)
            {
                int idx = r * 5 + col;
                Grid[idx] = new MirItemCell
                {
                    ItemSlot = idx,
                    GridType = MirGridType.Trade,
                    Parent = this,
                    Size = new Size(slotW, slotH),
                    Location = new Point(botGrid.Location.X + 12 + col * 48, botGrid.Location.Y + 10 + r * 38),
                };
            }

            var botInfo = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 266, y),
                Size = new Size(c.Width - 270, 94),
                NotControl = true,
            };
            _myGoldStatusLabel = new MirLabel
            {
                Parent = botInfo, AutoSize = false, Location = new Point(10, 7), Size = new Size(botInfo.Size.Width - 20, 18),
                Font = new Font(Settings.FontName, 8F), ForeColour = UiKit.GoldValueColour, OutLine = true, NotControl = true,
                Text = UiKit.L("已放金币：0", "Offered: 0"),
            };
            _goldInput = new MirSkinInput
            {
                Parent = botInfo,
                Location = new Point(10, 28),
                Size = new Size(botInfo.Size.Width - 20, 24),
                Placeholder = UiKit.L("输入金币金额...", "Gold amount..."),
                MaxLength = 12,
            };
            _putGoldButton = new MirSkinButton
            {
                Parent = botInfo,
                Location = new Point(10, 60),
                Size = new Size(botInfo.Size.Width - 20, 22),
                Text = UiKit.L("放入金币", "Offer Gold"),
                Variant = MirButtonVariant.Slim,
            };
            _putGoldButton.Click += (o, e) => PutTradeGold();

            // Preserve GoldLabel public field (clicking opens MirAmountBox if needed)
            GoldLabel = new MirLabel
            {
                Parent = botInfo,
                Visible = false,
                NotControl = true,
            };

            y += 108;
            var tipBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, y),
                Size = new Size(c.Width - 8, 44),
                NotControl = true,
            };
            _ = new MirLabel
            {
                Parent = tipBox,
                AutoSize = false,
                Location = new Point(10, 6),
                Size = new Size(tipBox.Size.Width - 20, 32),
                DrawFormat = TextFormatFlags.WordBreak,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(218, 204, 166),
                OutLine = true,
                NotControl = true,
                Text = UiKit.L(
                    "安全提示：双方锁定物品后才可点击“确认完成交易”，\n修改物品或金币将自动解除双方锁定状态。",
                    "Tip: Both players must lock before completing trade.\nModifying items or gold resets locks automatically."),
            };

            // Footer buttons
            _lockButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 4, f.Y + 1),
                Size = new Size(106, 22),
                Text = UiKit.L("锁定物品", "Lock Items"),
                Variant = MirButtonVariant.Standard,
            };
            _lockButton.Click += (o, e) =>
            {
                if (GameScene.User == null) return;
                ChangeLockState(!GameScene.User.TradeLocked);
                Network.Enqueue(new C.TradeConfirm { Locked = GameScene.User.TradeLocked });
            };

            ConfirmButton = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.X + 118, f.Y + 1),
                Size = new Size(134, 22),
                Text = UiKit.L("确认完成交易", "Confirm Trade"),
                Variant = MirButtonVariant.Accent,
            };
            ConfirmButton.Click += (o, e) =>
            {
                if (GameScene.User == null) return;
                if (!GameScene.User.TradeLocked)
                    ChangeLockState(true);
                Network.Enqueue(new C.TradeConfirm { Locked = true });
            };

            var cancelTradeBtn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(f.Right - 96, f.Y + 1),
                Size = new Size(92, 22),
                Text = UiKit.L("取消交易", "Cancel"),
                Variant = MirButtonVariant.Standard,
            };
            cancelTradeBtn.Click += (o, e) =>
            {
                Hide();
                GameScene.Scene?.GuestTradeDialog?.Hide();
                TradeCancel();
            };
        }

        public void ApplyPreviewData(string partnerName, uint partnerGold, UserItem[] partnerItems, string myName, uint myGold, UserItem[] myItems, string typedGold = "80000")
        {
            for (int i = 0; i < PartnerGrid.Length; i++)
                PartnerGrid[i].CustomItemArray = partnerItems;
            for (int i = 0; i < Grid.Length; i++)
                Grid[i].CustomItemArray = myItems;

            Title = UiKit.L($"安全交易 · 与 {partnerName}", $"Secure Trade · {partnerName}");
            _partnerHeader.Text = UiKit.L($"对方物品：{partnerName}   [✓ 对方已锁定]", $"Partner: {partnerName}   [✓ Locked]");
            _partnerGoldLabel.Text = UiKit.L($"{partnerGold:###,###,##0} 金币", $"{partnerGold:###,###,##0} Gold");
            _partnerStatusLabel.Text = UiKit.L("✓ 物品与金币已锁定", "✓ Items & gold locked");

            _myHeader.Text = UiKit.L($"己方物品：{myName}   [编辑中]", $"You: {myName}   [Editing]");
            _myGoldStatusLabel.Text = UiKit.L($"已放金币：{myGold:###,###,##0}", $"Offered: {myGold:###,###,##0}");
            _goldInput.Text = typedGold;
            _goldInput.ForceFocusedPreview = true;
            _lockButton.Selected = true;
        }

        private void PutTradeGold()
        {
            if (GameScene.SelectedCell != null || GameScene.Gold <= 0) return;

            string raw = (_goldInput?.Text ?? string.Empty).Replace(",", "").Trim();
            if (uint.TryParse(raw, out uint typed) && typed > 0)
            {
                uint amt = Math.Min(typed, GameScene.Gold);
                GameScene.User.TradeGoldAmount += amt;
                Network.Enqueue(new C.TradeGold { Amount = amt });
                _goldInput.Text = string.Empty;
                GameScene.PickedUpGold = false;
                RefreshInterface();
                return;
            }

            MirAmountBox amountBox = new MirAmountBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.TradeAmount), 116, GameScene.Gold);
            amountBox.OKButton.Click += (c2, a) =>
            {
                if (amountBox.Amount > 0)
                {
                    GameScene.User.TradeGoldAmount += amountBox.Amount;
                    Network.Enqueue(new C.TradeGold { Amount = amountBox.Amount });
                    RefreshInterface();
                }
            };
            amountBox.Show();
            GameScene.PickedUpGold = false;
        }

        public void ChangeLockState(bool lockState, bool cancelled = false)
        {
            if (GameScene.User != null)
                GameScene.User.TradeLocked = lockState;
            _lockButton.Selected = lockState;
            _lockButton.Text = lockState
                ? UiKit.L("✓ 已锁定", "✓ Locked")
                : UiKit.L("锁定物品", "Lock Items");
            ConfirmButton.Active = lockState;
            UpdateHeaders();
        }

        private void UpdateHeaders()
        {
            var guest = GameScene.Scene?.GuestTradeDialog;
            string partnerName = string.IsNullOrWhiteSpace(guest?.GuestName)
                ? UiKit.L("交易伙伴", "Partner")
                : guest.GuestName;
            string myName = GameScene.User?.Name ?? UiKit.L("己方", "You");
            bool locked = GameScene.User?.TradeLocked ?? false;

            Title = UiKit.L($"安全交易 · 与 {partnerName}", $"Secure Trade · {partnerName}");
            NameLabel.Text = Title;
            _partnerHeader.Text = UiKit.L($"对方物品：{partnerName}", $"Partner: {partnerName}");
            _myHeader.Text = locked
                ? UiKit.L($"己方物品：{myName}   [✓ 已锁定]", $"You: {myName}   [✓ Locked]")
                : UiKit.L($"己方物品：{myName}   [编辑中]", $"You: {myName}   [Editing]");
        }

        public void RefreshInterface()
        {
            UpdateHeaders();
            var guest = GameScene.Scene?.GuestTradeDialog;
            uint partnerGold = guest?.GuestGold ?? 0;
            _partnerGoldLabel.Text = UiKit.L($"{partnerGold:###,###,##0} 金币", $"{partnerGold:###,###,##0} Gold");
            _partnerStatusLabel.Text = partnerGold > 0 || HasGuestItems()
                ? UiKit.L("✓ 对方已放入交易物", "✓ Partner offer ready")
                : UiKit.L("等待对方放入物品...", "Waiting for partner...");

            uint myGold = GameScene.User?.TradeGoldAmount ?? 0;
            _myGoldStatusLabel.Text = UiKit.L($"已放金币：{myGold:###,###,##0}", $"Offered: {myGold:###,###,##0}");
            GoldLabel.Text = myGold.ToString("###,###,##0");

            for (int i = 0; i < GuestTradeDialog.GuestItems.Length; i++)
            {
                if (GuestTradeDialog.GuestItems[i] != null)
                    GameScene.Bind(GuestTradeDialog.GuestItems[i]);
            }

            guest?.RefreshInterface();
            Redraw();
        }

        private static bool HasGuestItems()
        {
            for (int i = 0; i < GuestTradeDialog.GuestItems.Length; i++)
                if (GuestTradeDialog.GuestItems[i] != null) return true;
            return false;
        }

        public void TradeAccept()
        {
            GameScene.Scene.InventoryDialog.Location = new Point(Settings.ScreenWidth - GameScene.Scene.InventoryDialog.Size.Width - 10, 40);
            GameScene.Scene.InventoryDialog.Show();

            RefreshInterface();

            Show();
            // Unified single window — keep legacy GuestTradeDialog hidden
            GameScene.Scene.GuestTradeDialog.Hide();
        }

        public void TradeReset()
        {
            GameScene.Scene.GuestTradeDialog.TradeReset();

            for (int i = 0; i < GameScene.User.Trade.Length; i++)
                GameScene.User.Trade[i] = null;

            GameScene.User.TradeGoldAmount = 0;
            ChangeLockState(false, true);

            RefreshInterface();

            Hide();
            GameScene.Scene.GuestTradeDialog.Hide();
        }

        public void TradeCancel()
        {
            Network.Enqueue(new C.TradeCancel());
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

    public sealed class GuestTradeDialog : MirWindowFrame
    {
        public MirItemCell[] GuestGrid;
        public static UserItem[] GuestItems = new UserItem[10];
        public string GuestName;
        public uint GuestGold;

        public MirLabel GuestNameLabel, GuestGoldLabel;
        public MirSkinButton ConfirmButton;

        private MirStatBadge _goldBadge;

        public GuestTradeDialog()
        {
            const int w = 276, h = 216;
            Movable = true;
            Sort = true;
            Visible = false;
            FooterStyle = WindowFooterStyle.HeavyBarClean;
            ShowWatermark = true;
            ShowHeader = true;
            ShowCloseButton = false;
            Title = UiKit.L("对方交易栏", "Partner Offer");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth / 2) + 10, Settings.ScreenHeight / 2 - h / 2 - 40);
            GuestNameLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            var c = ContentBounds;
            var f = FooterBounds;

            var gridBox = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 6, c.Y + 6),
                Size = new Size(c.Width - 12, 88),
                NotControl = true,
            };

            GuestGrid = new MirItemCell[5 * 2];
            const int slotW = 42, slotH = 34;
            int gx = gridBox.Location.X + (gridBox.Size.Width - 5 * 46) / 2 + 2;
            int gy = gridBox.Location.Y + 8;

            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    GuestGrid[2 * x + y] = new MirItemCell
                    {
                        ItemSlot = 2 * x + y,
                        GridType = MirGridType.GuestTrade,
                        Parent = this,
                        Size = new Size(slotW, slotH),
                        Location = new Point(gx + x * 46, gy + y * 38),
                    };
                }
            }

            _goldBadge = new MirStatBadge
            {
                Parent = this,
                Kind = MirStatBadgeKind.Gold,
                Location = new Point(c.X + 6, c.Y + 102),
                Size = new Size(c.Width - 12, 22),
                PrimaryColour = UiKit.GoldValueColour,
                Bold = true,
                Text = "0",
            };

            GuestGoldLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = _goldBadge.Location,
                Size = _goldBadge.Size,
                BackColour = Color.Transparent,
                ForeColour = Color.Transparent,
                OutLine = false,
                NotControl = true,
            };

            _ = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(f.X + 6, f.Y + 3),
                Size = new Size(f.Width - 12, 18),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("请仔细核对对方物品与金币金额", "Verify partner items & gold carefully"),
            };
        }

        public void RefreshInterface()
        {
            Title = string.IsNullOrEmpty(GuestName)
                ? UiKit.L("对方交易栏", "Partner Offer")
                : UiKit.L($"对方：{GuestName}", $"Partner: {GuestName}");
            GuestNameLabel.Text = Title;
            _goldBadge.Text = UiKit.L($"对方出价  {GuestGold:###,###,##0}", $"Offer  {GuestGold:###,###,##0}");
            GuestGoldLabel.Text = string.Empty;

            for (int i = 0; i < GuestItems.Length; i++)
            {
                if (GuestItems[i] == null) continue;
                GameScene.Bind(GuestItems[i]);
            }

            Redraw();
        }

        public void TradeReset()
        {
            for (int i = 0; i < GuestItems.Length; i++)
                GuestItems[i] = null;

            GuestName = string.Empty;
            GuestGold = 0;

            Hide();
        }
    }
}
