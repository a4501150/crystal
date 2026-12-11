using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class SocketDialog : MirImageControl
    {
        public MirItemCell[] Grid;
        public MirButton CloseButton;
        private MirLabel _titleLabel;
        private MirInsetBox _gridInset;

        public SocketDialog()
        {
            const int w = 264, h = 128;
            Movable = true;
            Sort = true;
            Location = new Point(0, 0);

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("装备镶嵌槽", "Item Sockets"), out _titleLabel, WindowFooterStyle.Slim, showWatermark: false, showHeader: true);
            var c = layout.Content;

            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _gridInset = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 4, c.Y + 4),
                Size = new Size(c.Width - 8, c.Height - 8),
                NotControl = true
            };

            Grid = new MirItemCell[6 * 2];

            for (int x = 0; x < 6; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    int idx = 6 * y + x;

                    Grid[idx] = new MirItemCell
                    {
                        ItemSlot = idx,
                        GridType = MirGridType.Socket,
                        Library = Libraries.Items,
                        Parent = this,
                        Size = new Size(36, 34),
                        Location = new Point(c.X + 10 + x * 38, c.Y + 10 + y * 36),
                    };
                }
            }
        }

        private void BindGrid()
        {
            int count = 0;

            if (GameScene.SelectedItem != null)
            {
                count = GameScene.SelectedItem.Slots.Length;
                if (_titleLabel != null)
                    _titleLabel.Text = $"{GameScene.SelectedItem.FriendlyName} ({count})";
            }

            int rows = count > 6 ? 2 : 1;
            int cols = Math.Max(1, Math.Min(6, count));
            int newW = Math.Max(164, cols * 38 + 40);
            int newH = rows == 2 ? 128 : 92;
            Size = new Size(newW, newH);

            var layout = UiKit.GetWindowLayout(UiThemeKind.OrnateBronze, newW, newH, WindowFooterStyle.Slim, true);
            var c = layout.Content;
            if (_titleLabel != null) _titleLabel.Size = new Size(Math.Max(40, newW - 64), Math.Max(18, layout.Header.Height));
            CloseButton.Location = new Point(newW - 28, 7);
            if (_gridInset != null)
            {
                _gridInset.Location = new Point(c.X + 4, c.Y + 4);
                _gridInset.Size = new Size(c.Width - 8, c.Height - 8);
            }

            int startX = c.X + Math.Max(8, (c.Width - cols * 38) / 2);
            for (int x = 0; x < 6; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    int idx = 6 * y + x;
                    Grid[idx].Location = new Point(startX + x * 38, c.Y + 8 + y * 36);
                    Grid[idx].Visible = idx < count;
                }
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

        public override void Hide()
        {
            GameScene.SelectedItem = null;
            base.Hide();
        }

        public void Show(MirGridType grid, UserItem item)
        {
            if (item.Slots.Length == 0)
            {
                GameScene.SelectedItem = null;
                Visible = false;
                return;
            }

            GameScene.SelectedItem = item;

            BindGrid();

            switch (grid)
            {
                case MirGridType.Inventory:
                    Location = new Point(
                        GameScene.Scene.InventoryDialog.Location.X + ((GameScene.Scene.InventoryDialog.Size.Width - Size.Width) / 2),
                        GameScene.Scene.InventoryDialog.Location.Y + GameScene.Scene.InventoryDialog.Size.Height + 5);
                    break;
                case MirGridType.Equipment:
                    Location = new Point(
                        GameScene.Scene.CharacterDialog.Location.X + ((GameScene.Scene.CharacterDialog.Size.Width - Size.Width) / 2),
                        GameScene.Scene.CharacterDialog.Location.Y + GameScene.Scene.CharacterDialog.Size.Height + 5);
                    break;
            }

            Visible = true;
        }
    }

}
