using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class SocketDialog : MirWindowFrame
    {
        public MirItemCell[] Grid;
        public MirSkinButton CloseButton;
        private MirInsetBox _gridInset;

        public SocketDialog()
        {
            const int w = 264, h = 128;
            FooterStyle = WindowFooterStyle.Slim;
            ShowHeader = true;
            ShowWatermark = false;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Location = new Point(0, 0);
            Title = UiKit.L("装备镶嵌槽", "Item Sockets");
            Size = new Size(w, h);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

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
                Title = $"{GameScene.SelectedItem.FriendlyName} ({count})";
            }

            int rows = count > 6 ? 2 : 1;
            int cols = Math.Max(1, Math.Min(6, count));
            int newW = Math.Max(164, cols * 38 + 40);
            int newH = rows == 2 ? 128 : 92;
            Size = new Size(newW, newH);

            var c = ContentBounds;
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
