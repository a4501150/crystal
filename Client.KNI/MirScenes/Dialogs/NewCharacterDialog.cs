using System.Text.RegularExpressions;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class NewCharacterDialog : MirWindowFrame
    {
        private static readonly Regex Reg = new Regex(@"^[A-Za-z0-9]|[\u4e00-\u9fa5]{" + Globals.MinCharacterNameLength + "," + Globals.MaxCharacterNameLength + "}$");

        public MirImageControl TitleLabel;
        public MirAnimatedControl CharacterDisplay;

        public MirSkinButton OKButton,
            CancelButton,
            WarriorButton,
            WizardButton,
            TaoistButton,
            AssassinButton,
            ArcherButton,
            MaleButton,
            FemaleButton;

        public MirSkinInput NameTextBox;

        public MirLabel Description;
        private readonly MirLabel _nameHintLabel;

        public MirClass Class;
        public MirGender Gender;

        #region Descriptions

        public readonly string WarriorDescription = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.WarriorsDescription);
        public readonly string WizardDescription = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.WizardsDescription);
        public readonly string TaoistDescription = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.TaoistsDescription);
        public readonly string AssassinDescription = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AssassinsDescription);
        public readonly string ArcherDescription = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ArchersDescription);

        #endregion

        public NewCharacterDialog()
        {
            const int w = 620, h = 460;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowWatermark = true;
            ShowHeader = true;
            ShowCloseButton = true;
            Title = UiKit.L("创建新角色", "Create Character");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            Modal = true;
            Movable = false;
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            TitleLabel = new MirImageControl { Parent = this, Visible = false };

            // Left animated preview stage with warm golden spotlight
            var previewBox = new MirSpriteBox
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 8),
                Size = new Size(236, c.Height - 16),
                DrawInsetBg = true,
                DrawSpotlight = true,
            };
            CharacterDisplay = new MirAnimatedControl
            {
                Animated = true,
                AnimationCount = 16,
                AnimationDelay = 250,
                Index = 20,
                Library = Libraries.ChrSel,
                Location = new Point(previewBox.Size.Width / 2, previewBox.Size.Height / 2),
                Parent = previewBox,
                UseOffSet = true,
            };
            CharacterDisplay.BeforeDraw += (o, e) =>
            {
                if (Libraries.ChrSel == null) return;
                var sz = Libraries.ChrSel.GetTrueSize(CharacterDisplay.Index);
                var off = Libraries.ChrSel.GetOffSet(CharacterDisplay.Index);
                if (sz.Width > 0 && sz.Height > 0)
                {
                    int targetX = (previewBox.Size.Width - sz.Width) / 2 - off.X;
                    int targetY = (previewBox.Size.Height - sz.Height) / 2 - off.Y;
                    if (CharacterDisplay.Location.X != targetX || CharacterDisplay.Location.Y != targetY)
                        CharacterDisplay.Location = new Point(targetX, targetY);
                }
            };
            CharacterDisplay.AfterDraw += (o, e) =>
            {
                if (Class == MirClass.Wizard)
                    Libraries.ChrSel.DrawBlend(CharacterDisplay.Index + 560, CharacterDisplay.DisplayLocationWithoutOffSet, Color.White, true);
            };

            int rx = c.X + 254, rw = c.Width - 262;
            _ = new MirSectionHeader { Parent = this, Location = new Point(rx, c.Y + 8), Size = new Size(rw, 22), Text = UiKit.L("职业简介", "Class Overview") };
            var descBox = new MirInsetBox { Parent = this, Location = new Point(rx, c.Y + 34), Size = new Size(rw, 146), NotControl = true };
            Description = new MirLabel
            {
                Location = new Point(10, 8),
                Parent = descBox,
                Size = new Size(rw - 20, 130),
                DrawFormat = TextFormatFlags.WordBreak,
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                Text = WarriorDescription,
            };

            _ = new MirSectionHeader { Parent = this, Location = new Point(rx, c.Y + 188), Size = new Size(rw, 22), Text = UiKit.L("选择职业与性别", "Class & Gender") };
            int clsW = (rw - 16) / 5;
            WarriorButton = MakeBtn(rx, c.Y + 216, clsW, 26, UiKit.L("战士", "War"), () => { Class = MirClass.Warrior; UpdateInterface(); });
            WizardButton = MakeBtn(rx + (clsW + 4) * 1, c.Y + 216, clsW, 26, UiKit.L("法师", "Wiz"), () => { Class = MirClass.Wizard; UpdateInterface(); });
            TaoistButton = MakeBtn(rx + (clsW + 4) * 2, c.Y + 216, clsW, 26, UiKit.L("道士", "Tao"), () => { Class = MirClass.Taoist; UpdateInterface(); });
            AssassinButton = MakeBtn(rx + (clsW + 4) * 3, c.Y + 216, clsW, 26, UiKit.L("刺客", "Sin"), () => { Class = MirClass.Assassin; UpdateInterface(); });
            ArcherButton = MakeBtn(rx + (clsW + 4) * 4, c.Y + 216, rw - (clsW + 4) * 4, 26, UiKit.L("弓手", "Arc"), () => { Class = MirClass.Archer; UpdateInterface(); });

            int genW = (rw - 8) / 2;
            MaleButton = MakeBtn(rx, c.Y + 250, genW, 24, UiKit.L("男 性", "Male"), () => { Gender = MirGender.Male; UpdateInterface(); });
            FemaleButton = MakeBtn(rx + genW + 8, c.Y + 250, rw - genW - 8, 24, UiKit.L("女 性", "Female"), () => { Gender = MirGender.Female; UpdateInterface(); });

            _ = new MirLabel
            {
                Parent = this,
                Location = new Point(rx, c.Y + 286),
                Size = new Size(140, 18),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                NotControl = true,
                Text = UiKit.L("输入角色名称：", "Character Name:"),
            };
            _nameHintLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(rx + 142, c.Y + 286),
                Size = new Size(rw - 142, 18),
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F),
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                Text = string.Empty,
            };

            NameTextBox = new MirSkinInput
            {
                Parent = this,
                Location = new Point(rx, c.Y + 308),
                Size = new Size(rw, 28),
                MaxLength = Globals.MaxCharacterNameLength,
                Placeholder = UiKit.L("请输入 3-15 位中英文或数字角色名", "Enter 3-15 character name"),
            };
            NameTextBox.KeyPress += TextBox_KeyPress;
            NameTextBox.TextChanged += CharacterNameTextBox_TextChanged;

            OKButton = MakeBtn(w / 2 - 124, f.Y + 1, 116, 22, UiKit.L("确认创建", "Create"), CreateCharacter, MirButtonVariant.Accent);
            OKButton.Enabled = false;
            CancelButton = MakeBtn(w / 2 + 8, f.Y + 1, 116, 22, UiKit.L("取 消", "Cancel"), Hide, MirButtonVariant.Standard);
        }

        private MirSkinButton MakeBtn(int x, int y, int w, int h, string text, Action onClick, MirButtonVariant variant = MirButtonVariant.Standard)
        {
            var btn = new MirSkinButton
            {
                Parent = this,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Text = text,
                Variant = variant,
            };
            btn.Click += (o, e) => onClick?.Invoke();
            return btn;
        }

        public override void Show()
        {
            base.Show();

            Class = MirClass.Warrior;
            Gender = MirGender.Male;
            NameTextBox.Text = string.Empty;
            _nameHintLabel.Text = string.Empty;

            UpdateInterface();
            NameTextBox.SetFocus();
        }

        private void TextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (sender == null) return;
            if (e.KeyChar != (char)Keys.Enter) return;
            e.Handled = true;

            if (OKButton.Enabled)
                OKButton.InvokeMouseClick(null);
        }

        private void CharacterNameTextBox_TextChanged(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(NameTextBox.Text))
            {
                OKButton.Enabled = false;
                _nameHintLabel.Text = string.Empty;
            }
            else if (!Reg.IsMatch(NameTextBox.Text))
            {
                OKButton.Enabled = false;
                _nameHintLabel.ForeColour = UiKit.DangerColour;
                _nameHintLabel.Text = UiKit.L("名称格式不合规范", "Invalid name format");
            }
            else
            {
                OKButton.Enabled = true;
                _nameHintLabel.ForeColour = UiKit.PositiveColour;
                _nameHintLabel.Text = UiKit.L("名称可用", "Valid name");
            }
        }

        public event EventHandler OnCreateCharacter;

        private void CreateCharacter()
        {
            OKButton.Enabled = false;
            OnCreateCharacter?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateInterface()
        {
            MaleButton.Selected = Gender == MirGender.Male;
            FemaleButton.Selected = Gender == MirGender.Female;

            WarriorButton.Selected = Class == MirClass.Warrior;
            WizardButton.Selected = Class == MirClass.Wizard;
            TaoistButton.Selected = Class == MirClass.Taoist;
            AssassinButton.Selected = Class == MirClass.Assassin;
            ArcherButton.Selected = Class == MirClass.Archer;

            switch (Class)
            {
                case MirClass.Warrior:
                    Description.Text = WarriorDescription;
                    CharacterDisplay.Index = (byte)Gender == 0 ? 20 : 300;
                    break;
                case MirClass.Wizard:
                    Description.Text = WizardDescription;
                    CharacterDisplay.Index = (byte)Gender == 0 ? 40 : 320;
                    break;
                case MirClass.Taoist:
                    Description.Text = TaoistDescription;
                    CharacterDisplay.Index = (byte)Gender == 0 ? 60 : 340;
                    break;
                case MirClass.Assassin:
                    Description.Text = AssassinDescription;
                    CharacterDisplay.Index = (byte)Gender == 0 ? 80 : 360;
                    break;
                case MirClass.Archer:
                    Description.Text = ArcherDescription;
                    CharacterDisplay.Index = (byte)Gender == 0 ? 100 : 140;
                    break;
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            OnCreateCharacter = null;
        }
    }
}
