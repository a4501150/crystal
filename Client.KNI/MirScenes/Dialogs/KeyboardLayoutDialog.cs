using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class KeyboardLayoutDialog : MirWindowFrame
    {
        public MirImageControl TitleLabel, EnforceButtonChecked;
        public MirLabel PageLabel, EnforceButtonLabel;
        public MirSkinButton CloseButton;

        public MirSkinButton ScrollUpButton, ScrollDownButton, PositionBar;
        public MirSkinButton ResetButton, EnforceButton;

        public List<MirControl> Rows = new List<MirControl>();

        public bool Enforce = true;

        public int TopLine;
        public int LineCount = 16;

        public int PosX = 491, PosMinY = 101, PosMaxY = 344;

        public KeyBind WaitingForBind = null;
        private MirInsetBox _listBox;
        private MirSkinScrollBar _scrollBar;

        public KeyboardLayoutDialog()
        {
            const int w = 528, h = 486;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.KeyboardSettings);
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) =>
            {
                CMain.InputKeys.Save(CMain.InputKeys.Keylist);
                Hide();
            };

            var c = ContentBounds;
            var f = FooterBounds;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            PageLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            _listBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 4, c.Y + 4), Size = new Size(c.Width - 22, c.Height - 8), NotControl = true };
            _scrollBar = new MirSkinScrollBar
            {
                Parent = this,
                Location = new Point(c.Right - 16, c.Y + 4),
                Size = new Size(12, c.Height - 8),
                Maximum = Math.Max(0, CMain.InputKeys.Keylist.Count - 12),
                Value = 0,
            };
            _scrollBar.ValueChanged += (o, val) =>
            {
                TopLine = val;
                UpdateText();
            };
            MouseWheel += (o, e) =>
            {
                int delta = e.Delta < 0 ? 2 : -2;
                _scrollBar.Value = Math.Clamp(_scrollBar.Value + delta, 0, _scrollBar.Maximum);
            };

            // Hidden legacy scroll proxies
            ScrollUpButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            ScrollDownButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };
            PositionBar = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            ResetButton = new MirSkinButton { Parent = this, Location = new Point(f.X + 4, f.Y + 1), Size = new Size(92, 22), Text = UiKit.L("恢复默认", "Reset") };
            ResetButton.Click += (o, e) =>
            {
                for (int i = 0; i < CMain.InputKeys.Keylist.Count; i++)
                {
                    KeyBind bind = CMain.InputKeys.Keylist[i];
                    KeyBind defaultBind = CMain.InputKeys.DefaultKeylist[i];
                    if (bind.Key != defaultBind.Key || bind.RequireAlt != defaultBind.RequireAlt || bind.RequireCtrl != defaultBind.RequireCtrl || bind.RequireShift != defaultBind.RequireShift || bind.RequireTilde != defaultBind.RequireTilde)
                    {
                        CMain.InputKeys.Keylist[i].Key = defaultBind.Key;
                        CMain.InputKeys.Keylist[i].RequireAlt = defaultBind.RequireAlt;
                        CMain.InputKeys.Keylist[i].RequireCtrl = defaultBind.RequireCtrl;
                        CMain.InputKeys.Keylist[i].RequireShift = defaultBind.RequireShift;
                        CMain.InputKeys.Keylist[i].RequireTilde = defaultBind.RequireTilde;
                    }
                }
                UpdateText();
                new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.KeyboardSettingsResetDefault), MirMessageBoxButtons.OK).Show();
            };

            EnforceButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 102, f.Y + 1), Size = new Size(124, 22), Text = UiKit.L("冲突检查: 严格", "Strict Mode"), Active = Enforce };
            EnforceButton.Click += EnforceButton_Click;

            EnforceButtonChecked = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            EnforceButtonLabel = new MirLabel { Parent = this, Visible = false, NotControl = true };

            var saveBtn = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.Right - 96, f.Y + 1), Size = new Size(92, 22), Text = UiKit.L("保存并关闭", "Save & Close") };
            saveBtn.Click += (o, e) =>
            {
                CMain.InputKeys.Save(CMain.InputKeys.Keylist);
                Hide();
            };

            UpdateText();
        }

        private void EnforceButton_Click(object sender, EventArgs e)
        {
            Enforce = !Enforce;
            EnforceButtonChecked.Visible = Enforce;
            EnforceButton.Active = Enforce;
            EnforceButton.Text = Enforce ? UiKit.L("冲突检查: 严格", "Strict Mode") : UiKit.L("冲突检查: 宽松", "Relaxed Mode");
            EnforceButtonLabel.Text = Enforce
                ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AssignRuleStrict)
                : GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AssignRuleRelaxed);
        }

        public void UpdateText()
        {
            foreach (MirControl t in Rows)
                t.Dispose();

            Rows.Clear();

            var orderedList = CMain.InputKeys.Keylist.OrderBy(x => x.Group).ThenBy(x => x.Description).ToList();
            if (_scrollBar != null)
                _scrollBar.Maximum = Math.Max(0, orderedList.Count - 10);

            string currentGroup = "";
            int cursorY = _listBox.Location.Y + 8;
            int maxBottom = _listBox.Location.Y + _listBox.Size.Height - 24;
            int rowW = _listBox.Size.Width - 16;

            for (int i = TopLine; i < orderedList.Count; i++)
            {
                if (currentGroup != orderedList[i].Group)
                {
                    if (cursorY + 24 > maxBottom) break;
                    Rows.Add(new KeybindHeadingRow(orderedList[i].Group)
                    {
                        Parent = this,
                        Location = new Point(_listBox.Location.X + 8, cursorY),
                        Visible = true,
                        Size = new Size(rowW, 22),
                    });
                    cursorY += 26;
                    currentGroup = orderedList[i].Group;
                }

                if (cursorY + 22 > maxBottom) break;

                Rows.Add(new KeybindRow(orderedList[i].function)
                {
                    Parent = this,
                    Location = new Point(_listBox.Location.X + 8, cursorY),
                    Visible = true,
                    Size = new Size(rowW, 22),
                });
                cursorY += 24;
            }
        }

        private void UpdatePositionBar() { }
        private void PositionBar_OnMoving(object sender, MouseEventArgs e) { }

        public void CheckNewInput(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Oem8 || e.KeyCode == Keys.None) return;

            KeyBind bind = CMain.InputKeys.Keylist.Single(x => x.function == WaitingForBind.function);

            //if (CMain.Profile.InputKeys.Keylist.Any(x => x.Key == e.KeyCode && x.RequireAlt == (byte)(CMain.Alt ? 1 : 0) && x.RequireShift == (byte)(CMain.Shift ? 1 : 0) && x.RequireCtrl == (byte)(CMain.Ctrl ? 1 : 0) && x.RequireTilde == (byte)(CMain.Tilde ? 1 : 0)))
            //{
            //    GameScene.Scene.ChatDialog.ReceiveChat("Another shortcut with this key bind already exists.", ChatType.System);
            //    WaitingForBind = null;
            //    UpdateText();
            //    return;
            //}

            if (e.KeyCode == Keys.Delete)
            {
                bind.Key = Keys.None;
                bind.RequireAlt = bind.RequireShift = bind.RequireCtrl = bind.RequireTilde = 2;
            }
            else
            {
                bind.Key = e.KeyCode;
                bind.RequireAlt = (byte)(CMain.Alt ? 1 : Enforce ? 0 : 2);
                bind.RequireShift = (byte)(CMain.Shift ? 1 : Enforce ? 0 : 2);
                bind.RequireCtrl = (byte)(CMain.Ctrl ? 1 : Enforce ? 0 : 2);
                bind.RequireTilde = (byte)(CMain.Tilde ? 1 : Enforce ? 0 : 2);
            }

            //CMain.Profile.InputKeys.Save(WaitingForBind);
            WaitingForBind = null;
            UpdateText();
        }
    }

    public sealed class KeybindRow : MirControl
    {
        public MirLabel BindName, DefaultBind;
        public MirSkinButton CurrentBindButton;

        public KeyBind KeyBind;

        public KeybindRow(KeybindOptions option)
        {
            KeyBind defaultBind = CMain.InputKeys.DefaultKeylist.Single(x => x.function == option);
            KeyBind currentBind = CMain.InputKeys.Keylist.Single(x => x.function == option);
            KeyBind = currentBind;
            BackColour = Color.Transparent;
            DrawControlTexture = false;

            BindName = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Size = new Size(216, 20),
                Location = new Point(6, 1),
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                Text = defaultBind.Description,
                Visible = true
            };

            DefaultBind = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Size = new Size(106, 20),
                Location = new Point(226, 1),
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F),
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                Text = CMain.InputKeys.GetKey(option, true),
                Visible = true
            };

            CurrentBindButton = new MirSkinButton
            {
                Parent = this,
                Variant = MirButtonVariant.Slim,
                Location = new Point(338, 1),
                Size = new Size(112, 20),
                Text = CMain.InputKeys.GetKey(option, false),
            };
            CurrentBindButton.Click += (o, e) =>
            {
                if (GameScene.Scene.KeyboardLayoutDialog.WaitingForBind != null)
                {
                    GameScene.Scene.KeyboardLayoutDialog.WaitingForBind = null;
                    GameScene.Scene.KeyboardLayoutDialog.UpdateText();
                    return;
                }

                GameScene.Scene.KeyboardLayoutDialog.WaitingForBind = KeyBind;
                var b = (MirSkinButton)o;
                b.Text = UiKit.L("请按任意键...", "Press key...");
                b.Active = true;
                b.Selected = true;
            };
        }
    }

    public sealed class KeybindHeadingRow : MirControl
    {
        public MirImageControl BulletImage, SpacerImage;
        public MirLabel BulletLabel;
        private MirSectionHeader _header;

        public KeybindHeadingRow(string groupName)
        {
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;

            BulletImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            SpacerImage = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            BulletLabel = new MirLabel { Parent = this, Visible = false, NotControl = true, Text = groupName };

            _header = new MirSectionHeader
            {
                Parent = this,
                Location = Point.Empty,
                Size = new Size(456, 22),
                Text = groupName,
            };
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (_header != null) _header.Size = Size;
        }
    }

}
