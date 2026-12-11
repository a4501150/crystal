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
        public MirImageControl Background;
        private NewCharacterDialog _character;

        public SelectCharacterPanel SelectPanel;
        public MirSkinButton StartGameButton => SelectPanel?.StartGameButton;
        public MirSkinButton NewCharacterButton => SelectPanel?.NewCharacterButton;
        public MirSkinButton DeleteCharacterButton => SelectPanel?.DeleteCharacterButton;
        public MirSkinButton BackToLoginButton => SelectPanel?.BackToLoginButton;

        public List<SelectInfo> Characters = new List<SelectInfo>();
        private int _selected;

        public SelectScene(List<SelectInfo> characters)
        {
            UiKit.Prewarm();
            SoundManager.PlayMusic(SoundList.SelectMusic, true);
            Disposing += (o, e) => SoundManager.StopMusic();

            Characters = characters ?? new List<SelectInfo>();
            SortList();

            KeyPress += SelectScene_KeyPress;

            Background = new MirImageControl
            {
                Index = 18,
                Library = Libraries.ChrSel,
                Parent = this,
            };

            SelectPanel = new SelectCharacterPanel
            {
                Parent = Background,
                Location = new Point((Settings.ScreenWidth - 486) / 2, (Settings.ScreenHeight - 488) / 2),
            };
            SelectPanel.CharacterSelected += idx =>
            {
                if (idx >= 0 && idx < Characters.Count)
                {
                    _selected = idx;
                    UpdateInterface();
                }
                else
                {
                    OpenNewCharacterDialog();
                }
            };
            SelectPanel.StartGameButton.Click += (o, e) => StartGame();
            SelectPanel.NewCharacterButton.Click += (o, e) => OpenNewCharacterDialog();
            SelectPanel.DeleteCharacterButton.Click += (o, e) => DeleteCharacter();
            SelectPanel.BackToLoginButton.Click += (o, e) =>
            {
                LoginScene.SuppressAutoLoginOnce = true;
                Dispose();
                ActiveScene = new LoginScene();
            };

            UpdateInterface();
        }

        private void SelectScene_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar != (char)Keys.Enter) return;
            if (StartGameButton != null && StartGameButton.Enabled)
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
            if (_selected < 0 || _selected >= Characters.Count) return;

            if (!Libraries.Loaded)
            {
                MirAnimatedControl loadProgress = new MirAnimatedControl
                {
                    Library = Libraries.Prguse,
                    Index = 940,
                    Visible = true,
                    Parent = this,
                    Location = new Point((Settings.ScreenWidth - 80) / 2, Settings.ScreenHeight - 88),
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

            if (_selected >= Characters.Count) _selected = Math.Max(0, Characters.Count - 1);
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
            SelectPanel?.UpdateCharacters(Characters, _selected, staticPreview: false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Background = null;
                _character = null;
                SelectPanel = null;
                Characters = null;
                _selected = 0;
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// 486x488 single-source Character Select panel matching the <c>component-uikit-login-select</c>
        /// blueprint 1:1 (left spotlight stage + animated character, vertical divider, right 4 character
        /// cards with class medallions, heavy footer actions).
        /// </summary>
        public sealed class SelectCharacterPanel : MirWindowFrame
        {
            public readonly MirSpriteBox StageBox;
            public readonly MirAnimatedControl CharacterDisplay;
            public readonly MirSectionHeader ListHeader;
            public readonly CharacterCard[] CharacterCards = new CharacterCard[4];
            public readonly MirSkinButton StartGameButton, NewCharacterButton, DeleteCharacterButton, BackToLoginButton;

            private readonly MirLabel _stageNameLabel;
            private readonly MirLabel _stageMetaLabel;
            private readonly MirLabel _stageLastOnlineLabel;

            public event Action<int> CharacterSelected;

            public SelectCharacterPanel()
            {
                const int w = 486, h = 488;
                FooterStyle = WindowFooterStyle.HeavyBar;
                ShowWatermark = true;
                ShowHeader = true;
                ShowCloseButton = false;
                Movable = false;
                Size = new Size(w, h);

                string srvName = string.IsNullOrWhiteSpace(Settings.P_ServerName) ? UiKit.L("一区 雷霆光芒", "Realm 1") : Settings.P_ServerName;
                Title = UiKit.L($"选择角色 · {srvName}", $"Character Select · {srvName}");

                var c = ContentBounds;
                var f = FooterBounds;

                int topY = c.Y + 6;
                int bodyH = c.Height - 12;
                int leftW = 218;

                StageBox = new MirSpriteBox
                {
                    Parent = this,
                    DrawInsetBg = true,
                    DrawSpotlight = true,
                    Location = new Point(c.X + 4, topY),
                    Size = new Size(leftW, bodyH),
                    Library = Libraries.ChrSel,
                    Index = -1,
                    ScaleToFit = true,
                };

                CharacterDisplay = new MirAnimatedControl
                {
                    Animated = true,
                    AnimationCount = 16,
                    AnimationDelay = 250,
                    FadeIn = true,
                    FadeInDelay = 75,
                    FadeInRate = 0.1F,
                    Index = 20,
                    Library = Libraries.ChrSel,
                    Location = new Point(leftW / 2, bodyH / 2),
                    Parent = StageBox,
                    UseOffSet = true,
                    Visible = false,
                };
                CharacterDisplay.BeforeDraw += (o, e) =>
                {
                    if (Libraries.ChrSel == null) return;
                    var sz = Libraries.ChrSel.GetTrueSize(CharacterDisplay.Index);
                    var off = Libraries.ChrSel.GetOffSet(CharacterDisplay.Index);
                    if (sz.Width > 0 && sz.Height > 0)
                    {
                        int targetX = (StageBox.Size.Width - sz.Width) / 2 - off.X;
                        int targetY = (StageBox.Size.Height - sz.Height) / 2 - off.Y + 8;
                        if (CharacterDisplay.Location.X != targetX || CharacterDisplay.Location.Y != targetY)
                            CharacterDisplay.Location = new Point(targetX, targetY);
                    }
                };
                CharacterDisplay.AfterDraw += (o, e) =>
                {
                    Libraries.ChrSel?.DrawBlend(CharacterDisplay.Index + 560, CharacterDisplay.DisplayLocationWithoutOffSet, Color.White, true);
                };

                _stageNameLabel = new MirLabel
                {
                    Parent = StageBox,
                    AutoSize = false,
                    Location = new Point(8, 10),
                    Size = new Size(leftW - 16, 22),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 11F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(255, 228, 138),
                    OutLine = true,
                    NotControl = true,
                };
                _stageMetaLabel = new MirLabel
                {
                    Parent = StageBox,
                    AutoSize = false,
                    Location = new Point(8, 34),
                    Size = new Size(leftW - 16, 18),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.FromArgb(212, 220, 232),
                    OutLine = true,
                    NotControl = true,
                };
                _stageLastOnlineLabel = new MirLabel
                {
                    Parent = StageBox,
                    AutoSize = false,
                    Location = new Point(8, bodyH - 24),
                    Size = new Size(leftW - 16, 18),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 7.5F),
                    ForeColour = Color.FromArgb(164, 170, 182),
                    OutLine = true,
                    NotControl = true,
                };

                int divX = c.X + leftW + 10;
                _ = new MirDivider
                {
                    Parent = this,
                    Orientation = DividerOrientation.Vertical,
                    Location = new Point(divX, topY),
                    Size = new Size(6, bodyH),
                };

                int rx = divX + 12;
                int rw = c.Right - rx - 4;
                ListHeader = new MirSectionHeader
                {
                    Parent = this,
                    Location = new Point(rx, topY),
                    Size = new Size(rw, 22),
                    Text = UiKit.L("角色列表 (0 / 4)", "Characters (0 / 4)"),
                };

                for (int i = 0; i < 4; i++)
                {
                    int slotIdx = i;
                    int cy = topY + 28 + i * 86;
                    CharacterCards[i] = new CharacterCard
                    {
                        Parent = this,
                        Location = new Point(rx, cy),
                        Size = new Size(rw, 78),
                    };
                    CharacterCards[i].Click += (o, e) => CharacterSelected?.Invoke(slotIdx);
                }

                StartGameButton = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Accent,
                    Location = new Point(f.X + 4, f.Y + 1),
                    Size = new Size(124, 22),
                    Text = UiKit.L("开始游戏", "Start Game"),
                    Enabled = false,
                };
                NewCharacterButton = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Standard,
                    Location = new Point(f.X + 134, f.Y + 1),
                    Size = new Size(100, 22),
                    Text = UiKit.L("创建角色", "Create"),
                };
                DeleteCharacterButton = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Standard,
                    Location = new Point(f.X + 240, f.Y + 1),
                    Size = new Size(100, 22),
                    Text = UiKit.L("删除角色", "Delete"),
                    Enabled = false,
                };
                BackToLoginButton = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Standard,
                    Location = new Point(f.Right - 96, f.Y + 1),
                    Size = new Size(92, 22),
                    Text = UiKit.L("返回登录", "Back"),
                };
            }

            public void UpdateCharacters(IList<SelectInfo> chars, int selectedIndex, bool staticPreview = false, string[] mapLabels = null)
            {
                int count = chars?.Count ?? 0;
                ListHeader.Text = UiKit.L($"角色列表 ({count} / 4)", $"Characters ({count} / 4)");

                for (int i = 0; i < CharacterCards.Length; i++)
                {
                    var info = (chars != null && i < chars.Count) ? chars[i] : null;
                    string mapNote = (mapLabels != null && i < mapLabels.Length) ? mapLabels[i] : null;
                    CharacterCards[i].Bind(info, selected: info != null && i == selectedIndex, mapNote: mapNote);
                }

                bool hasSelected = chars != null && selectedIndex >= 0 && selectedIndex < chars.Count;
                StartGameButton.Enabled = hasSelected;
                DeleteCharacterButton.Enabled = hasSelected;

                if (hasSelected)
                {
                    var sel = chars[selectedIndex];
                    string mapText = (mapLabels != null && selectedIndex < mapLabels.Length && !string.IsNullOrEmpty(mapLabels[selectedIndex]))
                        ? mapLabels[selectedIndex]
                        : (sel.Gender == MirGender.Female ? UiKit.L("女", "F") : UiKit.L("男", "M"));

                    _stageNameLabel.Text = sel.Name;
                    _stageMetaLabel.Text = $"Lv.{sel.Level}  {sel.Class.ToLocalizedString()}  ·  {mapText}";
                    _stageLastOnlineLabel.Text = sel.LastAccess == DateTime.MinValue
                        ? UiKit.L("最后在线：首次登录", "Last Online: Never")
                        : UiKit.L($"最后在线：{sel.LastAccess:yyyy-MM-dd HH:mm}", $"Last Online: {sel.LastAccess:yyyy-MM-dd HH:mm}");

                    int animIdx = sel.Class switch
                    {
                        MirClass.Warrior => (byte)sel.Gender == 0 ? 20 : 300,
                        MirClass.Wizard => (byte)sel.Gender == 0 ? 40 : 320,
                        MirClass.Taoist => (byte)sel.Gender == 0 ? 60 : 340,
                        MirClass.Assassin => (byte)sel.Gender == 0 ? 80 : 360,
                        MirClass.Archer => (byte)sel.Gender == 0 ? 100 : 140,
                        _ => 20,
                    };

                    if (staticPreview)
                    {
                        CharacterDisplay.Visible = false;
                        StageBox.Index = sel.Class == MirClass.Warrior && sel.Gender == MirGender.Male ? 220 : animIdx;
                    }
                    else
                    {
                        StageBox.Index = -1;
                        CharacterDisplay.Index = animIdx;
                        CharacterDisplay.Visible = true;
                    }
                }
                else
                {
                    StageBox.Index = -1;
                    CharacterDisplay.Visible = false;
                    _stageNameLabel.Text = UiKit.L("暂无角色", "No Character");
                    _stageMetaLabel.Text = UiKit.L("点击右侧空槽位创建角色", "Click an empty slot to create");
                    _stageLastOnlineLabel.Text = string.Empty;
                }
            }
        }

        public sealed class CharacterCard : MirHighlightCard
        {
            private readonly MirLabel _nameLabel;
            private readonly MirLabel _metaLabel;
            private readonly MirLabel _subLabel;
            private readonly MirLabel _emptyTitle;
            private readonly MirLabel _emptySub;
            private readonly MirUiKitPartBox _medallion;

            public CharacterCard()
            {
                Size = new Size(220, 78);
                Sound = SoundList.ButtonA;

                _nameLabel = new MirLabel
                {
                    Parent = this, AutoSize = false, Location = new Point(12, 10), Size = new Size(146, 20),
                    Font = new Font(Settings.FontName, 10F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(234, 234, 238), OutLine = true, NotControl = true,
                };
                _metaLabel = new MirLabel
                {
                    Parent = this, AutoSize = false, Location = new Point(12, 34), Size = new Size(146, 16),
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.FromArgb(204, 212, 222), OutLine = true, NotControl = true,
                };
                _subLabel = new MirLabel
                {
                    Parent = this, AutoSize = false, Location = new Point(12, 54), Size = new Size(146, 14),
                    Font = new Font(Settings.FontName, 7.5F),
                    ForeColour = Color.FromArgb(156, 164, 178), OutLine = true, NotControl = true,
                };
                _medallion = new MirUiKitPartBox
                {
                    Parent = this,
                    DrawMedallionBg = true,
                    Location = new Point(160, 15),
                    Size = new Size(48, 48),
                    Visible = false,
                };
                _emptyTitle = new MirLabel
                {
                    Parent = this, AutoSize = false, Location = new Point(12, 18), Size = new Size(196, 20),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(172, 182, 198), OutLine = true, NotControl = true,
                    Text = UiKit.L("+ 创建新角色", "+ Create Character"),
                };
                _emptySub = new MirLabel
                {
                    Parent = this, AutoSize = false, Location = new Point(12, 42), Size = new Size(196, 16),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 7.5F),
                    ForeColour = Color.FromArgb(132, 138, 150), OutLine = true, NotControl = true,
                    Text = UiKit.L("点击创建新的传奇冒险者", "Click to create a new hero"),
                };
            }

            protected override void OnSizeChanged()
            {
                base.OnSizeChanged();
                int rw = Size.Width;
                if (_nameLabel != null) _nameLabel.Size = new Size(Math.Max(40, rw - 74), 20);
                if (_metaLabel != null) _metaLabel.Size = new Size(Math.Max(40, rw - 74), 16);
                if (_subLabel != null) _subLabel.Size = new Size(Math.Max(40, rw - 74), 14);
                if (_medallion != null) _medallion.Location = new Point(rw - 60, 15);
                if (_emptyTitle != null) _emptyTitle.Size = new Size(Math.Max(40, rw - 24), 20);
                if (_emptySub != null) _emptySub.Size = new Size(Math.Max(40, rw - 24), 16);
            }

            public void Bind(SelectInfo info, bool selected, string mapNote = null)
            {
                Selected = selected;
                Empty = info == null;

                if (info == null)
                {
                    _nameLabel.Visible = false;
                    _metaLabel.Visible = false;
                    _subLabel.Visible = false;
                    _medallion.Visible = false;
                    _emptyTitle.Visible = true;
                    _emptySub.Visible = true;
                    return;
                }

                string gender = info.Gender == MirGender.Female ? UiKit.L("女", "F") : UiKit.L("男", "M");
                _nameLabel.Text = selected ? $"▶ {info.Name}" : info.Name;
                _nameLabel.ForeColour = selected ? Color.FromArgb(255, 228, 134) : Color.FromArgb(234, 234, 238);
                _metaLabel.Text = $"Lv.{info.Level} · {info.Class.ToLocalizedString()} ({gender})";
                _subLabel.Text = !string.IsNullOrEmpty(mapNote)
                    ? UiKit.L($"所在：{mapNote}", $"Area: {mapNote}")
                    : (info.LastAccess == DateTime.MinValue
                        ? UiKit.L("首次进入玛法大陆", "New Adventurer")
                        : UiKit.L($"在线：{info.LastAccess:MM-dd HH:mm}", $"Seen: {info.LastAccess:MM-dd HH:mm}"));

                _medallion.Part = info.Class switch
                {
                    MirClass.Wizard => "cls_wizard",
                    MirClass.Taoist => "cls_taoist",
                    MirClass.Assassin => "cls_assassin",
                    MirClass.Archer => "cls_archer",
                    _ => "cls_warrior",
                };

                _nameLabel.Visible = true;
                _metaLabel.Visible = true;
                _subLabel.Visible = true;
                _medallion.Visible = true;
                _emptyTitle.Visible = false;
                _emptySub.Visible = false;
            }
        }
    }
}
