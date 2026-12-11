using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;

namespace Client.MirScenes.Dialogs
{
    public sealed class RelationshipDialog : MirImageControl
    {
        public MirImageControl TitleLabel;
        public MirButton CloseButton, AllowButton, RequestButton, DivorceButton, MailButton, WhisperButton;
        public MirLabel LoverNameLabel, LoverDateLabel, LoverOnlineLabel, LoverLengthLabel;


        public string LoverName = "";
        public DateTime Date;
        public string MapName = "";
        public short MarriedDays = 0;


        public RelationshipDialog()
        {
            const int w = 336, h = 232;
            Movable = true;
            Sort = true;

            var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("姻缘关系", "Relationship"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
            Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
            var c = layout.Content;
            var f = layout.Footer;

            TitleLabel = new MirImageControl { Parent = this, DrawImage = false, Visible = false, NotControl = true };
            CloseButton = UiKitSkin.CreateCloseButton(this, w, Hide);

            _ = new MirInsetBox
            {
                Parent = this,
                Location = new Point(c.X + 8, c.Y + 8),
                Size = new Size(c.Width - 16, c.Height - 16),
                NotControl = true
            };

            int bx = f.X + 6;
            AllowButton = UiKitSkin.CreateButton(this, new Point(bx, f.Y + 1), new Size(56, 22), UiKitSkin.L("开关", "Toggle"), MirButtonVariant.Slim, () => Network.Enqueue(new C.ChangeMarriage()));
            AllowButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SwitchMarriage);

            RequestButton = UiKitSkin.CreateButton(this, new Point(bx + 60, f.Y + 1), new Size(56, 22), UiKitSkin.L("求婚", "Marry"), MirButtonVariant.Accent, () =>
            {
                if (LoverName != "")
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreAlreadyMarried), ChatType.System);
                    return;
                }
                Network.Enqueue(new C.MarriageRequest());
            });
            RequestButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RequestMarriage);

            DivorceButton = UiKitSkin.CreateButton(this, new Point(bx + 120, f.Y + 1), new Size(56, 22), UiKitSkin.L("离婚", "Divorce"), MirButtonVariant.Slim, () =>
            {
                if (LoverName == "")
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotMarried), ChatType.System);
                    return;
                }
                Network.Enqueue(new C.DivorceRequest());
            });
            DivorceButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.RequestDivorce);

            MailButton = UiKitSkin.CreateButton(this, new Point(bx + 180, f.Y + 1), new Size(56, 22), UiKitSkin.L("寄信", "Mail"), MirButtonVariant.Slim, () =>
            {
                if (LoverName == "")
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotMarried), ChatType.System);
                    return;
                }
                GameScene.Scene.MailComposeLetterDialog.ComposeMail(LoverName);
            });
            MailButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.MailLover);

            WhisperButton = UiKitSkin.CreateButton(this, new Point(bx + 240, f.Y + 1), new Size(56, 22), UiKitSkin.L("私聊", "Whisper"), MirButtonVariant.Slim, () =>
            {
                if (LoverName == "")
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouAreNotMarried), ChatType.System);
                    return;
                }
                if (MapName == "")
                {
                    GameScene.Scene.ChatDialog.ReceiveChat(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LoverIsNotOnline), ChatType.System);
                    return;
                }

                GameScene.Scene.ChatDialog.ChatTextBox.SetFocus();
                GameScene.Scene.ChatDialog.ChatTextBox.Text = ":)";
                GameScene.Scene.ChatDialog.ChatTextBox.Visible = true;
                GameScene.Scene.ChatDialog.ChatTextBox.TextBox.SelectionLength = 0;
                GameScene.Scene.ChatDialog.ChatTextBox.TextBox.SelectionStart = GameScene.Scene.ChatDialog.ChatTextBox.Text.Length;
            });
            WhisperButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.WhisperLover);

            LoverNameLabel = new MirLabel
            {
                Location = new Point(c.X + 18, c.Y + 18),
                Size = new Size(c.Width - 36, 24),
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9.5F, FontStyle.Bold),
            };

            LoverDateLabel = new MirLabel
            {
                Location = new Point(c.X + 18, c.Y + 46),
                Size = new Size(c.Width - 36, 24),
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9F),
            };

            LoverLengthLabel = new MirLabel
            {
                Location = new Point(c.X + 18, c.Y + 74),
                Size = new Size(c.Width - 36, 24),
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.WarmBodyColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9F),
            };

            LoverOnlineLabel = new MirLabel
            {
                Location = new Point(c.X + 18, c.Y + 102),
                Size = new Size(c.Width - 36, 24),
                BackColour = Color.Transparent,
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                DrawFormat = TextFormatFlags.VerticalCenter,
                Parent = this,
                NotControl = true,
                Font = new Font(Settings.FontName, 9F),
            };
        }

        public void UpdateInterface()
        {
            LoverNameLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.LoverName), LoverName);

            if (MapName != "")
            {
                LoverOnlineLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.LoverLocation), MapName);
            }
            else
                LoverOnlineLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LoverLocationOffline);

            if ((LoverName == "") && (Date != default))
            {
                if (Date < new DateTime(2000))
                {
                    LoverDateLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LoverDate);
                    LoverLengthLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LoverLength);
                }
                else
                {
                    LoverDateLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.DivorcedDate), Date.ToShortDateString());
                    LoverLengthLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.TimeSinceDays), MarriedDays);
                }


                LoverOnlineLabel.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LoverLocationTitle)
                    ;
                AllowButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SwitchMarriage);
            }
            else
            {
                LoverDateLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.MarriageDate), Date == DateTime.MinValue ? string.Empty : Date.ToShortDateString());
                LoverLengthLabel.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.LengthDays), MarriedDays);
                AllowButton.Hint = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AllowBlockRecall);
            }
        }
    }
}