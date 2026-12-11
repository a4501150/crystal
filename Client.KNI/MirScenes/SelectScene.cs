using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirScenes.Dialogs;
using Client.MirSounds;
using Client.MirUi;
using C = ClientPackets;
using S = ServerPackets;
namespace Client.MirScenes
{
    public class SelectScene : MirScene
    {
        public MirImageControl Background, Title;
        private NewCharacterDialog _character;

        public MirLabel ServerLabel;
        public MirAnimatedControl CharacterDisplay;
        public MirButton StartGameButton, NewCharacterButton, DeleteCharacterButton, CreditsButton, ExitGame;
        public CharacterButton[] CharacterButtons;
        public MirLabel LastAccessLabel, LastAccessLabelLabel;
        public List<SelectInfo> Characters = new List<SelectInfo>();
        private int _selected;

        public SelectScene(List<SelectInfo> characters)
        {
            SoundManager.PlayMusic(SoundList.SelectMusic, true);
            Disposing += (o, e) => SoundManager.StopMusic();

            Characters = characters;
            SortList();

            KeyPress += SelectScene_KeyPress;

            Background = new MirImageControl
            {
                Index = 65,
                Library = Libraries.Prguse,
                Parent = this,
            };

            Title = new MirImageControl
            {
                Index = 40,
                Library = Libraries.Title,
                Parent = this,
                Location = new Point(468, 14),
                Visible = false,
            };

            // Ornate top banner bar
            var topBar = new MirWindowFrame
            {
                Parent = Background, Location = new Point(262, 16), Size = new Size(500, 44),
                FooterStyle = WindowFooterStyle.Slim, ShowHeader = false, ShowWatermark = false, Movable = false,
            };
            ServerLabel = new MirLabel
            {
                Location = new Point(16, 10),
                Parent = topBar,
                Size = new Size(468, 24),
                Font = new Font(Settings.FontName, 11F, FontStyle.Bold),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                Text = $"{GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GameName)}  ·  {UiKitSkin.L("角色选择", "Character Select")}",
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                NotControl = true,
            };

            // Bottom UiKit action bar
            var botBar = new MirWindowFrame
            {
                Parent = Background, Location = new Point(72, Settings.ScreenHeight - 66), Size = new Size(880, 54),
                FooterStyle = WindowFooterStyle.Slim, ShowHeader = false, ShowWatermark = false, Movable = false,
            };

            StartGameButton = UiKitSkin.CreateButton(botBar, new Point(22, 10), new Size(192, 34), UiKitSkin.L("开 始 游 戏", "START GAME"), MirButtonVariant.Hero, StartGame);
            StartGameButton.Enabled = false;

            NewCharacterButton = UiKitSkin.CreateButton(botBar, new Point(234, 15), new Size(132, 24), UiKitSkin.L("创建角色", "Create"), MirButtonVariant.Standard, OpenNewCharacterDialog);
            DeleteCharacterButton = UiKitSkin.CreateButton(botBar, new Point(378, 15), new Size(132, 24), UiKitSkin.L("删除角色", "Delete"), MirButtonVariant.Accent, DeleteCharacter);
            CreditsButton = UiKitSkin.CreateButton(botBar, new Point(522, 15), new Size(132, 24), UiKitSkin.L("返回登录", "Back to Login"), MirButtonVariant.Standard, () =>
            {
                LoginScene.SuppressAutoLoginOnce = true;
                Dispose();
                ActiveScene = new LoginScene();
            });
            ExitGame = UiKitSkin.CreateButton(botBar, new Point(726, 15), new Size(132, 24), UiKitSkin.L("退出游戏", "Exit Game"), MirButtonVariant.Standard, () => Program.Form.Close());

            // Left spotlight pedestal frame around the animated character preview
            var stageFrame = new MirWindowFrame
            {
                Parent = Background, Location = new Point(88, 92), Size = new Size(406, 560),
                FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = UiKitSkin.L("角色外观预览", "Character Preview"), ShowCloseButton = false, Movable = false,
            };
            var sc = stageFrame.ContentBounds;
            var sf = stageFrame.FooterBounds;
            var stageBox = new MirSpriteBox
            {
                Parent = stageFrame,
                Location = new Point(sc.X + 6, sc.Y + 6),
                Size = new Size(sc.Width - 12, sc.Height - 12),
                DrawInsetBg = true,
                DrawSpotlight = true,
            };

            CharacterDisplay = new MirAnimatedControl
            {
                Animated = true,
                AnimationCount = 16,
                AnimationDelay = 250,
                FadeIn = true,
                FadeInDelay = 75,
                FadeInRate = 0.1F,
                Index = 220,
                Library = Libraries.ChrSel,
                Location = new Point(stageBox.Location.X + stageBox.Size.Width / 2, stageBox.Location.Y + stageBox.Size.Height / 2),
                Parent = stageFrame,
                UseOffSet = true,
                Visible = false
            };
            CharacterDisplay.BeforeDraw += (o, e) =>
            {
                if (Libraries.ChrSel == null) return;
                var sz = Libraries.ChrSel.GetTrueSize(CharacterDisplay.Index);
                var off = Libraries.ChrSel.GetOffSet(CharacterDisplay.Index);
                if (sz.Width > 0 && sz.Height > 0)
                {
                    int targetX = stageBox.Location.X + (stageBox.Size.Width - sz.Width) / 2 - off.X;
                    int targetY = stageBox.Location.Y + (stageBox.Size.Height - sz.Height) / 2 - off.Y;
                    if (CharacterDisplay.Location.X != targetX || CharacterDisplay.Location.Y != targetY)
                        CharacterDisplay.Location = new Point(targetX, targetY);
                }
            };
            CharacterDisplay.AfterDraw += (o, e) =>
            {
                Libraries.ChrSel.DrawBlend(CharacterDisplay.Index + 560, CharacterDisplay.DisplayLocationWithoutOffSet, Color.White, true);
            };

            // Right UiKit Character List panel (4 cards with class medallions)
            var listFrame = new MirWindowFrame
            {
                Parent = Background, Location = new Point(520, 92), Size = new Size(416, 560),
                FooterStyle = WindowFooterStyle.HeavyBar, ShowWatermark = true,
                Title = UiKitSkin.L("角色列表 (最多 4 名)", "Characters (Max 4)"), ShowCloseButton = false, Movable = false,
            };
            var lc = listFrame.ContentBounds;

            CharacterButtons = new CharacterButton[4];
            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                CharacterButtons[i] = new CharacterButton
                {
                    Location = new Point(lc.X + 8, lc.Y + 12 + i * 114),
                    Size = new Size(lc.Width - 16, 104),
                    Parent = listFrame,
                    Sound = SoundList.ButtonA,
                };
                CharacterButtons[i].Click += (o, e) =>
                {
                    if (characters.Count <= slotIdx) return;
                    _selected = slotIdx;
                    UpdateInterface();
                };
            }

            LastAccessLabelLabel = new MirLabel
            {
                Location = new Point(sf.X + 8, sf.Y + 1),
                Parent = stageFrame,
                Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LastOnlineTitle),
                Size = new Size(100, 22),
                ForeColour = UiKitSkin.MutedLabelColour,
                OutLine = true,
                NotControl = true,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
            };
            LastAccessLabel = new MirLabel
            {
                Location = new Point(sf.X + 106, sf.Y + 1),
                Parent = stageFrame,
                Size = new Size(sf.Width - 114, 22),
                ForeColour = UiKitSkin.GoldTitleColour,
                OutLine = true,
                NotControl = true,
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
            };
            UpdateInterface();
        }

        private void SelectScene_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar != (char)Keys.Enter) return;
            if (StartGameButton.Enabled)
                StartGame();
            e.Handled = true;
        }


        public void SortList()
        {
            if (Characters != null)
                Characters.Sort((c1, c2) => c2.LastAccess.CompareTo(c1.LastAccess));
        }

        private void OpenNewCharacterDialog()
        {
            if (_character == null || _character.IsDisposed)
            {
                _character = new NewCharacterDialog { Parent = this };

                _character.OnCreateCharacter += (o, e) =>
                {
                    Network.Enqueue(new C.NewCharacter
                    {
                        Name = _character.NameTextBox.Text,
                        Class = _character.Class,
                        Gender = _character.Gender
                    });
                };
            }

            _character.Show();
        }


        public void StartGame()
        {
            if (!Libraries.Loaded)
            {
                MirAnimatedControl loadProgress = new MirAnimatedControl
                {
                    Library = Libraries.Prguse,
                    Index = 940,
                    Visible = true,
                    Parent = this,
                    Location = new Point(470, 680),
                    Animated = true,
                    AnimationCount = 9,
                    AnimationDelay = 100,
                    Loop = true,
                };
                loadProgress.AfterDraw += (o, e) =>
                {
                    if (!Libraries.Loaded) return;
                    loadProgress.Dispose();
                    StartGame();
                };
                return;
            }
            StartGameButton.Enabled = false;

            Network.Enqueue(new C.StartGame
            {
                CharacterIndex = Characters[_selected].Index
            });
        }

        public override void Process()
        {


        }
        public override void ProcessPacket(Packet p)
        {
            switch (p.Index)
            {
                case (short)ServerPacketIds.NewCharacter:
                    NewCharacter((S.NewCharacter)p);
                    break;
                case (short)ServerPacketIds.NewCharacterSuccess:
                    NewCharacter((S.NewCharacterSuccess)p);
                    break;
                case (short)ServerPacketIds.DeleteCharacter:
                    DeleteCharacter((S.DeleteCharacter)p);
                    break;
                case (short)ServerPacketIds.DeleteCharacterSuccess:
                    DeleteCharacter((S.DeleteCharacterSuccess)p);
                    break;
                case (short)ServerPacketIds.StartGame:
                    StartGame((S.StartGame)p);
                    break;
                case (short)ServerPacketIds.StartGameBanned:
                    StartGame((S.StartGameBanned)p);
                    break;
                case (short)ServerPacketIds.StartGameDelay:
                    StartGame((S.StartGameDelay)p);
                    break;
                default:
                    base.ProcessPacket(p);
                    break;
            }
        }

        private void NewCharacter(S.NewCharacter p)
        {
            _character.OKButton.Enabled = true;

            switch (p.Result)
            {
                case 0:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CreatingNewCharactersDisabled));
                    _character.Dispose();
                    break;
                case 1:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YourCharacterNameNotAcceptable));
                    _character.NameTextBox.SetFocus();
                    break;
                case 2:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GenderNotExistContactGM));
                    break;
                case 3:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.ClassNotExistContactGM));
                    break;
                case 4:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.YouCannotMakeMoreCharacters), Globals.MaxCharacterCount));
                    _character.Dispose();
                    break;
                case 5:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CharacterNameExists));
                    _character.NameTextBox.SetFocus();
                    break;
            }
        }
        private void NewCharacter(S.NewCharacterSuccess p)
        {
            _character.Dispose();
            MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YourCharacterCreatedSuccessfully));

            Characters.Insert(0, p.CharInfo);
            _selected = 0;
            UpdateInterface();
        }

        private void DeleteCharacter()
        {
            if (_selected < 0 || _selected >= Characters.Count) return;

            MirMessageBox message = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.ConfirmDeleteCharacter), Characters[_selected].Name), MirMessageBoxButtons.YesNo);
            int index = Characters[_selected].Index;

            message.YesButton.Click += (o1, e1) =>
            {
                MirInputBox inputBox = new MirInputBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PleaseEnterCharacterName));
                inputBox.OKButton.Click += (o, e) =>
                {
                    string name = Characters[_selected].Name.ToString();

                    if (inputBox.InputTextBox.Text == name)
                    {
                        DeleteCharacterButton.Enabled = false;
                        Network.Enqueue(new C.DeleteCharacter { CharacterIndex = index });
                    }
                    else
                    {
                        MirMessageBox failedMessage = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.IncorrectEntry), MirMessageBoxButtons.OK);
                        failedMessage.Show();
                    }
                    inputBox.Dispose();
                };
                inputBox.Show();
            };
            message.Show();
        }

        private void DeleteCharacter(S.DeleteCharacter p)
        {
            DeleteCharacterButton.Enabled = true;
            switch (p.Result)
            {
                case 0:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.DeletingCharactersDisabled));
                    break;
                case 1:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SelectedCharacterNotExist));
                    break;
            }
        }
        private void DeleteCharacter(S.DeleteCharacterSuccess p)
        {
            DeleteCharacterButton.Enabled = true;
            MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YourCharacterDeletedSuccessfully));

            for (int i = 0; i < Characters.Count; i++)
                if (Characters[i].Index == p.CharacterIndex)
                {
                    Characters.RemoveAt(i);
                    break;
                }

            UpdateInterface();
        }

        private void StartGame(S.StartGameDelay p)
        {
            StartGameButton.Enabled = true;

            long time = CMain.Time + p.Milliseconds;

            MirMessageBox message = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CannotLoginCharacterSeconds), Math.Ceiling(p.Milliseconds / 1000M)));

            message.BeforeDraw += (o, e) => message.Label.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.CannotLoginCharacterSeconds), Math.Ceiling((time - CMain.Time) / 1000M));


            message.AfterDraw += (o, e) =>
            {
                if (CMain.Time <= time) return;
                message.Dispose();
                StartGame();
            };

            message.Show();
        }
        public void StartGame(S.StartGameBanned p)
        {
            StartGameButton.Enabled = true;

            TimeSpan d = p.ExpiryDate - CMain.Now;
            MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountBannedReasonExpiryDuration), p.Reason,
                                             p.ExpiryDate, Math.Floor(d.TotalHours), d.Minutes, d.Seconds));
        }
        public void StartGame(S.StartGame p)
        {
            StartGameButton.Enabled = true;

            switch (p.Result)
            {
                case 0:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.StartingGameDisabled));
                    break;
                case 1:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YouNotLoggedIn));
                    break;
                case 2:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.YourCharacterNotFound));
                    break;
                case 3:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NoActiveMapOrStartPointFound));
                    break;
                case 4:

                    if (p.Resolution < Settings.Resolution || Settings.Resolution == 0) Settings.Resolution = p.Resolution;

                    switch (Settings.Resolution)
                    {
                        default:
                        case 1024:
                            Settings.Resolution = 1024;
                            CMain.SetResolution(1024, 768);
                            break;
                        case 1280:
                            CMain.SetResolution(1280, 800);
                            break;
                        case 1366:
                            CMain.SetResolution(1366, 768);
                            break;
                        case 1920:
                            CMain.SetResolution(1920, 1080);
                            break;
                    }

                    ActiveScene = new GameScene();
                    Dispose();
                    break;
            }
        }
        private void UpdateInterface()
        {
            for (int i = 0; i < CharacterButtons.Length; i++)
            {
                CharacterButtons[i].Selected = i == _selected;
                CharacterButtons[i].Update(i >= Characters.Count ? null : Characters[i]);
            }

            if (_selected >= 0 && _selected < Characters.Count)
            {
                CharacterDisplay.Visible = true;
                //CharacterDisplay.Index = ((byte)Characters[_selected].Class + 1) * 20 + (byte)Characters[_selected].Gender * 280; 

                switch ((MirClass)Characters[_selected].Class)
                {
                    case MirClass.Warrior:
                        CharacterDisplay.Index = (byte)Characters[_selected].Gender == 0 ? 20 : 300; //220 : 500;
                        break;
                    case MirClass.Wizard:
                        CharacterDisplay.Index = (byte)Characters[_selected].Gender == 0 ? 40 : 320; //240 : 520;
                        break;
                    case MirClass.Taoist:
                        CharacterDisplay.Index = (byte)Characters[_selected].Gender == 0 ? 60 : 340; //260 : 540;
                        break;
                    case MirClass.Assassin:
                        CharacterDisplay.Index = (byte)Characters[_selected].Gender == 0 ? 80 : 360; //280 : 560;
                        break;
                    case MirClass.Archer:
                        CharacterDisplay.Index = (byte)Characters[_selected].Gender == 0 ? 100 : 140; //160 : 180;
                        break;
                }

                LastAccessLabel.Text = Characters[_selected].LastAccess == DateTime.MinValue ? GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.Never) : Characters[_selected].LastAccess.ToString("yyyy/MM/dd HH:mm:ss");
                LastAccessLabel.Visible = true;
                LastAccessLabelLabel.Visible = true;
                StartGameButton.Enabled = true;
            }
            else
            {
                CharacterDisplay.Visible = false;
                LastAccessLabel.Visible = false;
                LastAccessLabelLabel.Visible = false;
                StartGameButton.Enabled = false;
            }
        }


        #region Disposable
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Background = null;
                _character = null;

                ServerLabel = null;
                CharacterDisplay = null;
                StartGameButton = null;
                NewCharacterButton = null;
                DeleteCharacterButton = null;
                CreditsButton = null;
                ExitGame = null;
                CharacterButtons = null;
                LastAccessLabel = null; LastAccessLabelLabel = null;
                Characters = null;
                _selected = 0;
            }

            base.Dispose(disposing);
        }
        #endregion        
        public sealed class CharacterButton : MirImageControl
        {
            public MirLabel NameLabel, LevelLabel, ClassLabel;
            private MirLabel _emptyLabel;
            private string _classPart;
            public bool Selected;

            public CharacterButton()
            {
                DrawImage = false;
                DrawControlTexture = false;
                BackColour = Color.Transparent;
                Size = new Size(376, 104);
                Sound = SoundList.ButtonA;

                NameLabel = new MirLabel
                {
                    Location = new Point(16, 14),
                    Parent = this,
                    NotControl = true,
                    Size = new Size(276, 24),
                    Font = new Font(Settings.FontName, 11F, FontStyle.Bold),
                    ForeColour = UiKitSkin.GoldTitleColour,
                    OutLine = true,
                };

                LevelLabel = new MirLabel
                {
                    Location = new Point(16, 46),
                    Parent = this,
                    NotControl = true,
                    Size = new Size(92, 20),
                    Font = new Font(Settings.FontName, 9F),
                    ForeColour = Color.FromArgb(204, 212, 222),
                    OutLine = true,
                };

                ClassLabel = new MirLabel
                {
                    Location = new Point(112, 46),
                    Parent = this,
                    NotControl = true,
                    Size = new Size(160, 20),
                    Font = new Font(Settings.FontName, 9F),
                    ForeColour = Color.FromArgb(164, 212, 248),
                    OutLine = true,
                };

                _emptyLabel = new MirLabel
                {
                    Location = new Point(16, 36),
                    Parent = this,
                    NotControl = true,
                    Size = new Size(344, 30),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 9.5F),
                    ForeColour = Color.FromArgb(148, 152, 162),
                    OutLine = true,
                    Text = UiKitSkin.L("+ 空角色栏位（点击下方「创建角色」）", "+ Empty Slot (Click Create)"),
                };
            }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                int x = DisplayLocation.X, y = DisplayLocation.Y;
                UiKit.DrawNineSlice(UiKit.DefaultTheme, "inset", x, y, Size.Width, Size.Height);
                if (Selected && !string.IsNullOrEmpty(_classPart))
                {
                    DXManager.FillRect(new Rectangle(x + 4, y + 4, Size.Width - 8, Size.Height - 8), Color.FromArgb(72, 186, 138, 42));
                    DXManager.StrokeRect(new Rectangle(x + 3, y + 3, Size.Width - 6, Size.Height - 6), Color.FromArgb(245, 244, 210, 118), 1);
                }
                else if (MouseControl == this && !string.IsNullOrEmpty(_classPart))
                {
                    DXManager.FillRect(new Rectangle(x + 4, y + 4, Size.Width - 8, Size.Height - 8), Color.FromArgb(40, 146, 114, 52));
                }

                if (!string.IsNullOrEmpty(_classPart))
                {
                    int mx = x + Size.Width - 76, my = y + (Size.Height - 60) / 2;
                    UiKit.DrawNineSlice(UiKit.DefaultTheme, "slot_bg", mx, my, 60, 60);
                    UiKit.DrawPart(UiKit.DefaultTheme, _classPart, mx + 6, my + 6, 48, 48, useLinear: true);
                }
            }

            public void Update(SelectInfo info)
            {
                if (info == null)
                {
                    _classPart = null;
                    NameLabel.Text = string.Empty;
                    LevelLabel.Text = string.Empty;
                    ClassLabel.Text = string.Empty;
                    NameLabel.Visible = false;
                    LevelLabel.Visible = false;
                    ClassLabel.Visible = false;
                    _emptyLabel.Visible = true;
                    return;
                }

                _classPart = info.Class switch
                {
                    MirClass.Wizard => "cls_wizard",
                    MirClass.Taoist => "cls_taoist",
                    MirClass.Assassin => "cls_assassin",
                    MirClass.Archer => "cls_archer",
                    _ => "cls_warrior",
                };

                NameLabel.Text = Selected ? $"▶ {info.Name}" : info.Name;
                NameLabel.ForeColour = Selected ? Color.FromArgb(255, 228, 134) : Color.FromArgb(234, 234, 238);
                LevelLabel.Text = $"Lv.{info.Level}";
                ClassLabel.Text = info.Class.ToLocalizedString();

                NameLabel.Visible = true;
                LevelLabel.Visible = true;
                ClassLabel.Visible = true;
                _emptyLabel.Visible = false;
            }
        }
    }
}
