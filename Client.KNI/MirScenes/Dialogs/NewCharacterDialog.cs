using System.Text.RegularExpressions;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;
using Client.MirUi;

namespace Client.MirScenes.Dialogs
{
    public sealed class NewCharacterDialog : MirImageControl
    {
        private static readonly Regex Reg = new Regex(@"^[A-Za-z0-9]|[\u4e00-\u9fa5]{" + Globals.MinCharacterNameLength + "," + Globals.MaxCharacterNameLength + "}$");

        public MirImageControl TitleLabel;
        public MirAnimatedControl CharacterDisplay;

        public MirButton OKButton,
            CancelButton,
            WarriorButton,
            WizardButton,
            TaoistButton,
            AssassinButton,
            ArcherButton,
            MaleButton,
            FemaleButton;

        public MirTextBox NameTextBox;

        public MirLabel Description;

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
            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("创建新角色", "Create Character"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            Modal = true;
            var c = layout.Content;
            var f = layout.Footer;
            UiKitSkin.CreateCloseButton(this, w, Hide);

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
            _ = new MirSectionHeader { Parent = this, Location = new Point(rx, c.Y + 8), Size = new Size(rw, 22), Text = UiKitSkin.L("职业简介", "Class Overview") };
            var descBox = new MirInsetBox { Parent = this, Location = new Point(rx, c.Y + 34), Size = new Size(rw, 150), NotControl = true };
            Description = new MirLabel
            {
                Location = new Point(10, 8),
                Parent = descBox,
                Size = new Size(rw - 20, 134),
                DrawFormat = TextFormatFlags.WordBreak,
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                NotControl = true,
                Text = WarriorDescription,
            };

            _ = new MirSectionHeader { Parent = this, Location = new Point(rx, c.Y + 192), Size = new Size(rw, 22), Text = UiKitSkin.L("选择职业与性别", "Class & Gender") };
            int clsW = (rw - 16) / 5;
            WarriorButton = UiKitSkin.CreateButton(this, new Point(rx, c.Y + 220), new Size(clsW, 26), UiKitSkin.L("战士", "War"), MirButtonVariant.Standard, () => { Class = MirClass.Warrior; UpdateInterface(); });
            WizardButton = UiKitSkin.CreateButton(this, new Point(rx + (clsW + 4) * 1, c.Y + 220), new Size(clsW, 26), UiKitSkin.L("法师", "Wiz"), MirButtonVariant.Standard, () => { Class = MirClass.Wizard; UpdateInterface(); });
            TaoistButton = UiKitSkin.CreateButton(this, new Point(rx + (clsW + 4) * 2, c.Y + 220), new Size(clsW, 26), UiKitSkin.L("道士", "Tao"), MirButtonVariant.Standard, () => { Class = MirClass.Taoist; UpdateInterface(); });
            AssassinButton = UiKitSkin.CreateButton(this, new Point(rx + (clsW + 4) * 3, c.Y + 220), new Size(clsW, 26), UiKitSkin.L("刺客", "Sin"), MirButtonVariant.Standard, () => { Class = MirClass.Assassin; UpdateInterface(); });
            ArcherButton = UiKitSkin.CreateButton(this, new Point(rx + (clsW + 4) * 4, c.Y + 220), new Size(rw - (clsW + 4) * 4, 26), UiKitSkin.L("弓手", "Arc"), MirButtonVariant.Standard, () => { Class = MirClass.Archer; UpdateInterface(); });

            int genW = (rw - 8) / 2;
            MaleButton = UiKitSkin.CreateButton(this, new Point(rx, c.Y + 254), new Size(genW, 24), UiKitSkin.L("男 性", "Male"), MirButtonVariant.Standard, () => { Gender = MirGender.Male; UpdateInterface(); });
            FemaleButton = UiKitSkin.CreateButton(this, new Point(rx + genW + 8, c.Y + 254), new Size(rw - genW - 8, 24), UiKitSkin.L("女 性", "Female"), MirButtonVariant.Standard, () => { Gender = MirGender.Female; UpdateInterface(); });

            _ = new MirLabel
            {
                Parent = this, Location = new Point(rx, c.Y + 292), Size = new Size(rw, 18),
                ForeColour = UiKitSkin.GoldTitleColour, OutLine = true, NotControl = true,
                Text = UiKitSkin.L("输入角色名称：", "Character Name:"),
            };
            NameTextBox = UiKitSkin.CreateInputBox(this, new Point(rx, c.Y + 314), new Size(rw, 28), out _, maxLength: Globals.MaxCharacterNameLength);
            NameTextBox.TextBox.KeyPress += TextBox_KeyPress;
            NameTextBox.TextBox.TextChanged += CharacterNameTextBox_TextChanged;
            NameTextBox.SetFocus();

            OKButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 124, f.Y + 1), new Size(116, 22), UiKitSkin.L("确认创建", "Create"), MirButtonVariant.Accent, CreateCharacter);
            OKButton.Enabled = false;
            CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 8, f.Y + 1), new Size(116, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Hide);
        }

        public override void Show()
        {
            base.Show();

            Class = MirClass.Warrior;
            Gender = MirGender.Male;
            NameTextBox.Text = string.Empty;

            UpdateInterface();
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
                NameTextBox.Border = false;
            }
            else if (!Reg.IsMatch(NameTextBox.Text))
            {
                OKButton.Enabled = false;
                NameTextBox.Border = true;
                NameTextBox.BorderColour = Color.Red;
            }
            else
            {
                OKButton.Enabled = true;
                NameTextBox.Border = true;
                NameTextBox.BorderColour = Color.Green;
            }
        }

        public event EventHandler OnCreateCharacter;

        private void CreateCharacter()
        {
            OKButton.Enabled = false;

            if (OnCreateCharacter != null)
                OnCreateCharacter.Invoke(this, EventArgs.Empty);
        }

        private void UpdateInterface()
        {
            MaleButton.UiKitSelected = Gender == MirGender.Male;
            FemaleButton.UiKitSelected = Gender == MirGender.Female;

            WarriorButton.UiKitSelected = Class == MirClass.Warrior;
            WizardButton.UiKitSelected = Class == MirClass.Wizard;
            TaoistButton.UiKitSelected = Class == MirClass.Taoist;
            AssassinButton.UiKitSelected = Class == MirClass.Assassin;
            ArcherButton.UiKitSelected = Class == MirClass.Archer;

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