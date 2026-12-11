using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class MentorDialog : MirWindowFrame
    {
        public MirImageControl TitleLabel;
        public MirSkinButton CloseButton, AllowButton, AddButton, RemoveButton;
        public MirLabel MentorNameLabel, MentorLevelLabel, MentorOnlineLabel, StudentNameLabel, StudentLevelLabel, StudentOnlineLabel, MentorLabel, StudentLabel, MenteeEXPLabel;

        public string MentorName;
        public ushort MentorLevel;
        public bool MentorOnline;
        public long MenteeEXP;
        private bool _allowMentorRequests = true;

        public MentorDialog()
        {
            const int w = 308, h = 264;
            FooterStyle = WindowFooterStyle.HeavyBar;
            ShowHeader = true;
            ShowWatermark = true;
            ShowCloseButton = true;
            Movable = true;
            Sort = true;
            Title = UiKit.L("师徒关系", "Mentorship");
            Size = new Size(w, h);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            CloseClicked += (o, e) => Hide();

            var c = ContentBounds;
            var f = FooterBounds;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = new MirSkinButton { Parent = this, Visible = false, NotControl = true };

            // Mentor card
            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 8, c.Y + 8), Size = new Size(c.Width - 16, 62), NotControl = true };
            // Mentee card
            _ = new MirInsetBox { Parent = this, Location = new Point(c.X + 8, c.Y + 78), Size = new Size(c.Width - 16, 62), NotControl = true };

            AllowButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.X + 6, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("允许拜师", "Allow"), Active = _allowMentorRequests, Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MentorRequests) };
            AllowButton.Click += (o, e) =>
            {
                _allowMentorRequests = !_allowMentorRequests;
                AllowButton.Active = _allowMentorRequests;
                Network.Enqueue(new C.AllowMentor());
            };

            AddButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Accent, Location = new Point(f.X + 98, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("拜师收徒", "Add"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AddMentor) };
            AddButton.Click += (o, e) =>
            {
                if (MentorLevel != 0)
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAlreadyHaveMentor), ChatType.System);
                    return;
                }

                string message = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MentorEnterName);
                MirInputBox inputBox = new MirInputBox(message);
                inputBox.OKButton.Click += (o1, e1) =>
                {
                    Network.Enqueue(new C.AddMentor { Name = inputBox.InputTextBox.Text });
                    inputBox.Dispose();
                };
                inputBox.Show();
            };

            RemoveButton = new MirSkinButton { Parent = this, Variant = MirButtonVariant.Slim, Location = new Point(f.Right - 94, f.Y + 1), Size = new Size(88, 22), Text = UiKit.L("解除关系", "Remove"), Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RemoveMentorMentee) };
            RemoveButton.Click += (o, e) =>
            {
                if (string.IsNullOrEmpty(MentorName))
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NoMentorship), ChatType.System);
                    return;
                }

                MirMessageBox messageBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CancellingMentorshipCausesCooldown), MirMessageBoxButtons.YesNo);
                messageBox.YesButton.Click += (oo, ee) => Network.Enqueue(new C.CancelMentor { });
                messageBox.NoButton.Click += (oo, ee) => { messageBox.Dispose(); };
                messageBox.Show();
            };

            MentorLabel = new MirLabel
            {
                Location = new Point(c.X + 16, c.Y + 12),
                Size = new Size(160, 18),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MENTOR),
            };

            MentorNameLabel = new MirLabel
            {
                Location = new Point(c.X + 16, c.Y + 34),
                Size = new Size(130, 24),
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9.5F),
            };

            MentorOnlineLabel = new MirLabel
            {
                Location = new Point(c.X + 148, c.Y + 36),
                Size = new Size(56, 20),
                ForeColour = UiKit.PositiveColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F),
                Visible = false,
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ONLINE),
            };

            MentorLevelLabel = new MirLabel
            {
                Location = new Point(c.Right - 72, c.Y + 34),
                Size = new Size(56, 24),
                ForeColour = UiKit.GoldValueColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9F),
            };

            StudentLabel = new MirLabel
            {
                Location = new Point(c.X + 16, c.Y + 82),
                Size = new Size(160, 18),
                ForeColour = UiKit.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MENTEE),
            };

            StudentNameLabel = new MirLabel
            {
                Location = new Point(c.X + 16, c.Y + 104),
                Size = new Size(130, 24),
                ForeColour = UiKit.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9.5F),
            };

            StudentOnlineLabel = new MirLabel
            {
                Location = new Point(c.X + 148, c.Y + 106),
                Size = new Size(56, 20),
                ForeColour = UiKit.PositiveColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8F),
                Visible = false,
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ONLINE),
            };

            StudentLevelLabel = new MirLabel
            {
                Location = new Point(c.Right - 72, c.Y + 104),
                Size = new Size(56, 24),
                ForeColour = UiKit.GoldValueColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9F),
            };

            MenteeEXPLabel = new MirLabel
            {
                Location = new Point(c.X + 12, c.Y + 148),
                Size = new Size(c.Width - 24, 22),
                ForeColour = UiKit.MutedLabelColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 8.5F),
            };
        }

        public void UpdateInterface()
        {
            if (MentorLevel == 0)
            {
                MentorNameLabel.Visible = false;
                MentorLevelLabel.Visible = false;
                MentorOnlineLabel.Visible = false;
                StudentNameLabel.Visible = false;
                StudentLevelLabel.Visible = false;
                StudentOnlineLabel.Visible = false;
                MenteeEXPLabel.Visible = false;
                return;
            }

            MentorNameLabel.Visible = true;
            MentorLevelLabel.Visible = true;
            MentorOnlineLabel.Visible = true;
            StudentNameLabel.Visible = true;
            StudentLevelLabel.Visible = true;
            StudentOnlineLabel.Visible = true;

            if (GameScene.User.Level > MentorLevel)
            {
                MentorNameLabel.Text = GameScene.User.Name;
                MentorLevelLabel.Text = "Lv " + GameScene.User.Level.ToString();
                MentorOnlineLabel.Visible = false;

                StudentNameLabel.Text = MentorName;
                StudentLevelLabel.Text = "Lv " + MentorLevel.ToString();
                if (MentorOnline)
                    StudentOnlineLabel.Visible = true;
                else
                    StudentOnlineLabel.Visible = false;

                MenteeEXPLabel.Visible = true;
                MenteeEXPLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MenteeExp) + MenteeEXP;
            }
            else
            {
                MentorNameLabel.Text = MentorName;
                MentorLevelLabel.Text = "Lv " + MentorLevel.ToString();
                if (MentorOnline)
                    MentorOnlineLabel.Visible = true;
                else
                    MentorOnlineLabel.Visible = false;

                StudentNameLabel.Text = GameScene.User.Name;
                StudentLevelLabel.Text = "Lv " + GameScene.User.Level.ToString();
                StudentOnlineLabel.Visible = false;
            }
        }

    }
}
