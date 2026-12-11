using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirSounds;
using Client.MirUi;
using S = ServerPackets;
using C = ClientPackets;

namespace Client.MirScenes
{
    public sealed class LoginScene : MirScene
    {
        public static bool SuppressAutoLoginOnce;
        public static int LastConnectLatencyMs;

        private MirAnimatedControl _background;
        public MirLabel Version;

        private LoginDialog _login;
        private NewAccountDialog _account;
        private ChangePasswordDialog _password;
        private ServerSelectDialog _serverSelect;
        private MirMessageBox _connectBox;
        private InputKeyDialog _ViewKey;
        private long _connectStartMs;

        public MirImageControl TestLabel, ViolenceLabel, MinorLabel, YouthLabel;

        public LoginScene()
        {
            UiKit.Prewarm();
            SoundManager.PlayMusic(SoundList.IntroMusic, true);
            Disposing += (o, e) => SoundManager.StopMusic();

            _background = new MirAnimatedControl
            {
                Animated = false,
                AnimationCount = 19,
                AnimationDelay = 100,
                Index = 0,
                Library = Libraries.ChrSel,
                Loop = false,
                Parent = this,
            };

            _login = new LoginDialog { Parent = _background, Visible = false };
            _login.AccountButton.Click += (o, e) =>
            {
                _login.Hide();
                if (_ViewKey != null && !_ViewKey.IsDisposed) _ViewKey.Dispose();
                _account = new NewAccountDialog { Parent = _background };
                _account.Disposing += (o1, e1) => _login.Show();
                _account.Show();
            };

            _login.PassButton.Click += (o, e) =>
            {
                OpenPasswordChangeDialog(string.Empty, string.Empty);
            };

            _login.ServerSelectButton.Click += (o, e) =>
            {
                if (_serverSelect != null && !_serverSelect.IsDisposed) return;
                _serverSelect = new ServerSelectDialog(
                    onApplied: reconnect =>
                    {
                        _login.RefreshServerHeader();
                        if (reconnect)
                        {
                            Network.Disconnect();
                            _connectStartMs = CMain.Time;
                            Network.Connect();
                        }
                    },
                    onOpenKeypad: () =>
                    {
                        if (_ViewKey != null && !_ViewKey.IsDisposed) return;
                        _ViewKey = new InputKeyDialog(_login) { Parent = _background };
                    })
                { Parent = _background };
                _serverSelect.Show();
            };

            Version = new MirLabel
            {
                AutoSize = true,
                BackColour = Color.FromArgb(200, 50, 50, 50),
                Border = true,
                BorderColour = Color.Black,
                Location = new Point(5, Settings.ScreenHeight - 20),
                Parent = _background,
                Text = string.Format("Build: {0}.{1}.{2}", Globals.ProductCodename, Settings.UseTestConfig ? "Debug" : "Release", Application.ProductVersion),
            };

            TestLabel = new MirImageControl
            {
                Index = 79,
                Library = Libraries.Prguse,
                Parent = this,
                Location = new Point(Settings.ScreenWidth - 116, 10),
                Visible = Settings.UseTestConfig
            };

            _connectBox = new MirMessageBox(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AttemptingConnectServer), MirMessageBoxButtons.Cancel);
            _connectBox.CancelButton.Click += (o, e) => Program.Form.Close();
            Shown += (sender, args) =>
            {
                _connectStartMs = CMain.Time;
                Network.Connect();
                _connectBox.Show();
            };
        }

        public override void Process()
        {
            if (!Network.Connected && _connectBox != null && !_connectBox.IsDisposed && _connectBox.Label != null)
                _connectBox.Label.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AttemptingConnect), "\n\n", Network.ConnectAttempt);
        }

        public override void ProcessPacket(Packet p)
        {
            switch (p.Index)
            {
                case (short)ServerPacketIds.Connected:
                    Network.Connected = true;
                    LastConnectLatencyMs = Math.Clamp((int)(CMain.Time - _connectStartMs), 1, 999);
                    _login?.RefreshServerHeader();
                    SendVersion();
                    break;
                case (short)ServerPacketIds.ClientVersion:
                    ClientVersion((S.ClientVersion)p);
                    break;
                case (short)ServerPacketIds.NewAccount:
                    NewAccount((S.NewAccount)p);
                    break;
                case (short)ServerPacketIds.ChangePassword:
                    ChangePassword((S.ChangePassword)p);
                    break;
                case (short)ServerPacketIds.ChangePasswordBanned:
                    ChangePassword((S.ChangePasswordBanned)p);
                    break;
                case (short)ServerPacketIds.Login:
                    Login((S.Login)p);
                    break;
                case (short)ServerPacketIds.LoginBanned:
                    Login((S.LoginBanned)p);
                    break;
                case (short)ServerPacketIds.LoginSuccess:
                    Login((S.LoginSuccess)p);
                    break;
                default:
                    base.ProcessPacket(p);
                    break;
            }
        }

        private void SendVersion()
        {
            if (_connectBox != null && !_connectBox.IsDisposed && _connectBox.Label != null)
                _connectBox.Label.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SendingClientVersion);

            C.ClientVersion p = new C.ClientVersion();
            try
            {
                byte[] sum;
                using (MD5 md5 = MD5.Create())
                using (FileStream stream = File.OpenRead(Application.ExecutablePath))
                    sum = md5.ComputeHash(stream);

                p.VersionHash = sum;
                Network.Enqueue(p);
            }
            catch (Exception ex)
            {
                if (Settings.LogErrors) CMain.SaveError(ex.ToString());
            }
        }

        private void ClientVersion(S.ClientVersion p)
        {
            switch (p.Result)
            {
                case 0:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.WrongVersionPleaseUpdateGame), true);
                    Network.Disconnect();
                    break;
                case 1:
                    if (_connectBox != null && !_connectBox.IsDisposed) _connectBox.Dispose();
                    _login.RefreshServerHeader();
                    _login.Show();
                    break;
            }
        }

        private void OpenPasswordChangeDialog(string autoFillID, string autoFillPassword)
        {
            _login.Hide();
            if (_ViewKey != null && !_ViewKey.IsDisposed) _ViewKey.Dispose();
            _password = new ChangePasswordDialog { Parent = _background };
            _password.AccountIDTextBox.Text = autoFillID;
            _password.CurrentPasswordTextBox.Text = autoFillPassword;
            _password.Disposing += (o1, e1) => _login.Show();
            _password.Show();
        }

        private void NewAccount(S.NewAccount p)
        {
            _account.OKButton.Enabled = true;
            switch (p.Result)
            {
                case 0:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccountCreationDisabled));
                    _account.Dispose();
                    break;
                case 1:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccountIdNotAcceptable));
                    _account.AccountIDTextBox.SetFocus();
                    break;
                case 2:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PasswordNotAcceptable));
                    _account.Password1TextBox.SetFocus();
                    break;
                case 3:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EmailAddressNotAcceptable));
                    _account.EMailTextBox.SetFocus();
                    break;
                case 4:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.UserNameNotAcceptable));
                    _account.UserNameTextBox.SetFocus();
                    break;
                case 5:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretQuestionNotAcceptable));
                    _account.QuestionTextBox.SetFocus();
                    break;
                case 6:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretAnswerNotAcceptable));
                    _account.AnswerTextBox.SetFocus();
                    break;
                case 7:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccountIdAlreadyExists));
                    _account.AccountIDTextBox.Text = string.Empty;
                    _account.AccountIDTextBox.SetFocus();
                    break;
                case 8:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccountCreatedSuccessfully));
                    _account.Dispose();
                    break;
            }
        }

        private void ChangePassword(S.ChangePassword p)
        {
            _password.OKButton.Enabled = true;

            switch (p.Result)
            {
                case 0:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PasswordChangingDisabled));
                    _password.Dispose();
                    break;
                case 1:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccountIdNotAcceptable));
                    _password.AccountIDTextBox.SetFocus();
                    break;
                case 2:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.CurrentPasswordNotAcceptable));
                    _password.CurrentPasswordTextBox.SetFocus();
                    break;
                case 3:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NewPasswordNotAcceptable));
                    _password.NewPassword1TextBox.SetFocus();
                    break;
                case 4:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NoAccountID));
                    _password.AccountIDTextBox.SetFocus();
                    break;
                case 5:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.IncorrectPasswordAccountID));
                    _password.CurrentPasswordTextBox.SetFocus();
                    _password.CurrentPasswordTextBox.Text = string.Empty;
                    break;
                case 6:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PasswordChangedSuccessfully));
                    _password.Dispose();
                    break;
            }
        }

        private void ChangePassword(S.ChangePasswordBanned p)
        {
            _password.Dispose();

            TimeSpan d = p.ExpiryDate - CMain.Now;
            MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountBannedReasonDuration), p.Reason,
                p.ExpiryDate, Math.Floor(d.TotalHours), d.Minutes, d.Seconds));
        }

        private void Login(S.Login p)
        {
            _login.OKButton.Enabled = true;
            switch (p.Result)
            {
                case 0:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.LoginDisabled));
                    _login.Clear();
                    break;
                case 1:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccountIdNotAcceptable));
                    _login.AccountIDTextBox.SetFocus();
                    break;
                case 2:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.PasswordNotAcceptable));
                    _login.PasswordTextBox.SetFocus();
                    break;
                case 3:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.NoAccountID));
                    _login.PasswordTextBox.SetFocus();
                    break;
                case 4:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.IncorrectPasswordAccountID));
                    _login.PasswordTextBox.Text = string.Empty;
                    _login.PasswordTextBox.SetFocus();
                    break;
                case 5:
                    MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.AccountPasswordMustChangeBeforeLogin));
                    OpenPasswordChangeDialog(_login.AccountIDTextBox.Text, _login.PasswordTextBox.Text);
                    _login.PasswordTextBox.Text = string.Empty;
                    break;
            }
        }

        private void Login(S.LoginBanned p)
        {
            _login.OKButton.Enabled = true;

            TimeSpan d = p.ExpiryDate - CMain.Now;
            MirMessageBox.Show(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountBannedReasonDuration), p.Reason,
                p.ExpiryDate, Math.Floor(d.TotalHours), d.Minutes, d.Seconds));
        }

        private void Login(S.LoginSuccess p)
        {
            Enabled = false;
            _login.Dispose();
            if (_ViewKey != null && !_ViewKey.IsDisposed) _ViewKey.Dispose();
            if (_serverSelect != null && !_serverSelect.IsDisposed) _serverSelect.Dispose();

            SoundManager.PlaySound(SoundList.LoginEffect);
            _background.Animated = true;
            _background.AfterAnimation += (o, e) =>
            {
                Dispose();
                ActiveScene = new SelectScene(p.Characters);
            };
        }

        /// <summary>
        /// 486x488 single-source Login Dialog matching <c>component-uikit-login-select</c> 1:1.
        /// Pure <c>input_normal</c>/<c>input_focus</c> borders with blinking caret and native IME.
        /// </summary>
        public sealed class LoginDialog : MirWindowFrame
        {
            public MirSkinButton AccountButton, CloseButton, OKButton, PassButton, ServerSelectButton, LangButton;
            public MirSkinCheckBox RememberCheckBox, AutoLoginCheckBox;
            public MirSkinInput AccountIDTextBox, PasswordTextBox;

            private readonly MirLabel _accText, _passText, _noticeText, _footerLabel;
            private readonly MirSectionHeader _serverHeader;
            private bool _accountIDValid, _passwordValid;

            public LoginDialog()
            {
                const int w = 486, h = 488;
                FooterStyle = WindowFooterStyle.HeavyBar;
                ShowWatermark = true;
                ShowHeader = true;
                ShowCloseButton = true;
                Movable = false;
                Title = UiKit.L("传奇 2 · 账号登录", "Legend of Mir 2 · Login");
                Size = new Size(w, h);
                Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
                CloseClicked += (o, e) => Program.Form.Close();

                var c = ContentBounds;
                var f = FooterBounds;

                int y = c.Y + 10;
                _serverHeader = new MirSectionHeader
                {
                    Parent = this,
                    Location = new Point(c.X + 8, y),
                    Size = new Size(c.Width - 16, 24),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                };
                RefreshServerHeader();
                y += 38;

                var formBox = new MirInsetBox
                {
                    Parent = this,
                    Location = new Point(c.X + 20, y),
                    Size = new Size(c.Width - 40, 142),
                    NotControl = true,
                };
                int fw = formBox.Size.Width;

                _accText = new MirLabel
                {
                    Parent = formBox,
                    AutoSize = false,
                    Location = new Point(18, 20),
                    Size = new Size(76, 20),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(236, 222, 186),
                    OutLine = true,
                    NotControl = true,
                    Text = UiKit.L("游戏账号", "Account"),
                };
                AccountIDTextBox = new MirSkinInput
                {
                    Parent = formBox,
                    Location = new Point(98, 16),
                    Size = new Size(fw - 118, 26),
                    MaxLength = Globals.MaxAccountIDLength,
                };
                AccountIDTextBox.TextChanged += AccountIDTextBox_TextChanged;
                AccountIDTextBox.KeyPress += TextBox_KeyPress;

                _passText = new MirLabel
                {
                    Parent = formBox,
                    AutoSize = false,
                    Location = new Point(18, 58),
                    Size = new Size(76, 20),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                    ForeColour = Color.FromArgb(236, 222, 186),
                    OutLine = true,
                    NotControl = true,
                    Text = UiKit.L("登录密码", "Password"),
                };
                PasswordTextBox = new MirSkinInput
                {
                    Parent = formBox,
                    Location = new Point(98, 54),
                    Size = new Size(fw - 118, 26),
                    MaxLength = Globals.MaxPasswordLength,
                    Password = true,
                };
                PasswordTextBox.TextChanged += PasswordTextBox_TextChanged;
                PasswordTextBox.KeyPress += TextBox_KeyPress;

                RememberCheckBox = new MirSkinCheckBox
                {
                    Parent = formBox,
                    Location = new Point(98, 98),
                    Size = new Size(106, 18),
                    Text = UiKit.L("记住账号", "Remember"),
                    Checked = Settings.RememberAccount,
                };
                RememberCheckBox.CheckedChanged += (o, e) =>
                {
                    Settings.RememberAccount = RememberCheckBox.Checked;
                    if (!Settings.RememberAccount && AutoLoginCheckBox != null)
                    {
                        AutoLoginCheckBox.Checked = false;
                        Settings.AutoLogin = false;
                    }
                    Settings.Save();
                };

                AutoLoginCheckBox = new MirSkinCheckBox
                {
                    Parent = formBox,
                    Location = new Point(210, 98),
                    Size = new Size(106, 18),
                    Text = UiKit.L("自动登录", "Auto Login"),
                    Checked = Settings.AutoLogin,
                };
                AutoLoginCheckBox.CheckedChanged += (o, e) =>
                {
                    Settings.AutoLogin = AutoLoginCheckBox.Checked;
                    if (Settings.AutoLogin && RememberCheckBox != null)
                    {
                        RememberCheckBox.Checked = true;
                        Settings.RememberAccount = true;
                    }
                    Settings.Save();
                };

                LangButton = new MirSkinButton
                {
                    Parent = formBox,
                    Variant = MirButtonVariant.Slim,
                    Location = new Point(fw - 78, 98),
                    Size = new Size(58, 18),
                    Text = UiKit.IsChinese() ? "中 / EN" : "EN / 中",
                };
                LangButton.Click += (o, e) => ToggleLoginLanguage();

                y += 160;
                OKButton = new MirSkinButton
                {
                    Parent = this,
                    Variant = MirButtonVariant.Hero,
                    Location = new Point(c.X + (c.Width - 270) / 2, y),
                    Size = new Size(270, 35),
                    Text = UiKit.L("进入玛法大陆 · 登 录", "ENTER MIR2 · LOGIN"),
                    Enabled = false,
                };
                OKButton.Click += (o, e) => Login();

                y += 52;
                _ = new MirDivider
                {
                    Parent = this,
                    Location = new Point(c.X + 20, y),
                    Size = new Size(c.Width - 40, 6),
                };
                y += 20;

                int bw = 124;
                int startX = c.X + (c.Width - (bw * 3 + 16)) / 2;
                AccountButton = new MirSkinButton
                {
                    Parent = this,
                    Location = new Point(startX, y),
                    Size = new Size(bw, 25),
                    Text = UiKit.L("注册新账号", "Register"),
                };
                PassButton = new MirSkinButton
                {
                    Parent = this,
                    Location = new Point(startX + bw + 8, y),
                    Size = new Size(bw, 25),
                    Text = UiKit.L("修改密码", "Password"),
                };
                ServerSelectButton = new MirSkinButton
                {
                    Parent = this,
                    Location = new Point(startX + (bw + 8) * 2, y),
                    Size = new Size(bw, 25),
                    Text = UiKit.L("切换大区", "Servers"),
                };

                y += 42;
                var noticeBox = new MirInsetBox
                {
                    Parent = this,
                    Location = new Point(c.X + 20, y),
                    Size = new Size(c.Width - 40, 56),
                    NotControl = true,
                };
                _noticeText = new MirLabel
                {
                    Parent = noticeBox,
                    AutoSize = false,
                    Location = new Point(12, 10),
                    Size = new Size(noticeBox.Size.Width - 24, 38),
                    DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.Left,
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.FromArgb(196, 190, 174),
                    OutLine = true,
                    NotControl = true,
                    Text = UiKit.L(
                        "最新公告：全新 2x Retina 引擎与跨图自动寻路已上线！\n健康游戏忠告：抵制不良游戏，拒绝盗版游戏，适度游戏益脑。",
                        "Notice: Native 2x Retina UiKit engine & cross-map AutoPilot are live!\nPlay responsibly and keep your account credentials safe."),
                };

                _footerLabel = new MirLabel
                {
                    Parent = this,
                    AutoSize = false,
                    Location = new Point(f.X + 8, f.Y + 4),
                    Size = new Size(220, 18),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = Color.FromArgb(230, 224, 210),
                    OutLine = true,
                    NotControl = true,
                    Text = "Crystal Native · 2x Retina",
                };
                CloseButton = new MirSkinButton
                {
                    Parent = this,
                    Location = new Point(f.Right - 92, f.Y + 1),
                    Size = new Size(88, 22),
                    Text = UiKit.L("退出游戏", "Exit Game"),
                };
                CloseButton.Click += (o, e) => Program.Form.Close();

                PasswordTextBox.Text = Settings.AutoLogin ? Settings.Password : string.Empty;
                AccountIDTextBox.Text = Settings.RememberAccount ? Settings.AccountID : string.Empty;
            }

            public void RefreshServerHeader(string serverOverride = null, int? latencyOverrideMs = null)
            {
                if (_serverHeader == null) return;
                string srvName = !string.IsNullOrWhiteSpace(serverOverride)
                    ? serverOverride
                    : (string.IsNullOrWhiteSpace(Settings.P_ServerName) ? Settings.IPAddress : Settings.P_ServerName);
                int ms = latencyOverrideMs ?? (CMain.PingTime > 0 ? (int)CMain.PingTime : LastConnectLatencyMs);
                string status = ms > 0
                    ? UiKit.L($"流畅 {ms}ms", $"Online {ms}ms")
                    : UiKit.L("流畅", "Online");
                _serverHeader.Text = $"{UiKit.L("当前服务器：", "Server: ")}{srvName}    [{status}]";
            }

            public void ApplyDemoData(string serverName, int pingMs, string accountId, string password, bool remember, bool autoLogin, bool focusAccountPreview = true)
            {
                RefreshServerHeader(serverName, pingMs);
                AccountIDTextBox.Text = accountId;
                PasswordTextBox.Password = true;
                PasswordTextBox.Text = password;
                RememberCheckBox.Checked = remember;
                AutoLoginCheckBox.Checked = autoLogin;
                AccountIDTextBox.ForceFocusedPreview = focusAccountPreview;
                OKButton.Enabled = true;
            }

            private void ToggleLoginLanguage()
            {
                Settings.Language = UiKit.IsChinese() ? "English" : "Chinese";
                try
                {
                    string file = Path.Combine(Settings.GameDataPath, "Text", "Client", Settings.Language + ".json");
                    if (File.Exists(file)) GameLanguage.LoadClientLanguage(file);
                }
                catch { }
                Settings.Save();

                Title = UiKit.L("传奇 2 · 账号登录", "Legend of Mir 2 · Login");
                RefreshServerHeader();
                LangButton.Text = UiKit.IsChinese() ? "中 / EN" : "EN / 中";
                _accText.Text = UiKit.L("游戏账号", "Account");
                _passText.Text = UiKit.L("登录密码", "Password");
                RememberCheckBox.Text = UiKit.L("记住账号", "Remember");
                AutoLoginCheckBox.Text = UiKit.L("自动登录", "Auto Login");
                OKButton.Text = UiKit.L("进入玛法大陆 · 登 录", "ENTER MIR2 · LOGIN");
                AccountButton.Text = UiKit.L("注册新账号", "Register");
                PassButton.Text = UiKit.L("修改密码", "Password");
                ServerSelectButton.Text = UiKit.L("切换大区", "Servers");
                CloseButton.Text = UiKit.L("退出游戏", "Exit Game");
                _noticeText.Text = UiKit.L(
                    "最新公告：全新 2x Retina 引擎与跨图自动寻路已上线！\n健康游戏忠告：抵制不良游戏，拒绝盗版游戏，适度游戏益脑。",
                    "Notice: Native 2x Retina UiKit engine & cross-map AutoPilot are live!\nPlay responsibly and keep your account credentials safe.");
            }

            private void AccountIDTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinAccountIDLength + "," + Globals.MaxAccountIDLength + "}$");
                _accountIDValid = !string.IsNullOrEmpty(AccountIDTextBox.Text) && reg.IsMatch(AccountIDTextBox.Text);
                RefreshLoginButton();
            }

            private void PasswordTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");
                _passwordValid = !string.IsNullOrEmpty(PasswordTextBox.Text) && reg.IsMatch(PasswordTextBox.Text);
                RefreshLoginButton();
            }

            public void TextBox_KeyPress(object sender, KeyPressEventArgs e)
            {
                if (sender == null || e.KeyChar != (char)Keys.Enter) return;
                e.Handled = true;

                if (!_accountIDValid)
                {
                    AccountIDTextBox.SetFocus();
                    return;
                }
                if (!_passwordValid)
                {
                    PasswordTextBox.SetFocus();
                    return;
                }

                if (OKButton.Enabled)
                    OKButton.InvokeMouseClick(null);
            }

            private void RefreshLoginButton()
            {
                OKButton.Enabled = _accountIDValid && _passwordValid;
            }

            private void Login()
            {
                OKButton.Enabled = false;
                Settings.AccountID = Settings.RememberAccount ? AccountIDTextBox.Text : string.Empty;
                Settings.Password = Settings.AutoLogin ? PasswordTextBox.Text : string.Empty;
                Settings.Save();
                Network.Enqueue(new C.Login { AccountID = AccountIDTextBox.Text, Password = PasswordTextBox.Text });
            }

            public override void Show()
            {
                if (Visible) return;
                Visible = true;
                if (_accountIDValid && string.IsNullOrEmpty(PasswordTextBox.Text))
                    PasswordTextBox.SetFocus();
                else
                    AccountIDTextBox.SetFocus();

                bool suppress = LoginScene.SuppressAutoLoginOnce;
                LoginScene.SuppressAutoLoginOnce = false;

                if (!suppress && Settings.AutoLogin && !string.IsNullOrEmpty(Settings.Password) && !string.IsNullOrEmpty(Settings.AccountID))
                {
                    Login();
                }
            }

            public void Clear()
            {
                AccountIDTextBox.Text = string.Empty;
                PasswordTextBox.Text = string.Empty;
            }
        }

        /// <summary>
        /// Server / Region selector modal opened via <c>切换大区</c> on <see cref="LoginDialog"/>,
        /// allowing preset selection, custom host/port editing, and optional secure keypad launch.
        /// </summary>
        public sealed class ServerSelectDialog : MirWindowFrame
        {
            private readonly MirSkinInput _nameInput;
            private readonly MirSkinInput _ipInput;
            private readonly MirSkinInput _portInput;
            private readonly MirHighlightCard[] _presetCards;
            private int _selectedPreset;

            private static readonly (string NameZh, string NameEn, string Host, int Port, string DescZh, string DescEn)[] Presets =
            {
                ("一区 · 雷霆光芒 (本机)", "Realm 1 · Localhost", "127.0.0.1", 7000, "本地原生开发服 · 极速直连", "Local native dev server"),
                ("二区 · 沙巴克决战", "Realm 2 · Sabuk", "127.0.0.1", 7000, "双线电信联通 · 经典复古", "Classic Mir2 realm"),
            };

            public ServerSelectDialog(Action<bool> onApplied, Action onOpenKeypad)
            {
                const int w = 408, h = 368;
                Modal = true;
                Movable = false;
                FooterStyle = WindowFooterStyle.HeavyBar;
                ShowWatermark = true;
                ShowHeader = true;
                ShowCloseButton = true;
                Title = UiKit.L("切换大区与服务器", "Select Server / Region");
                Size = new Size(w, h);
                Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
                CloseClicked += (o, e) => Dispose();

                var c = ContentBounds;
                var f = FooterBounds;
                int y = c.Y + 6;

                _ = new MirSectionHeader
                {
                    Parent = this,
                    Location = new Point(c.X + 8, y),
                    Size = new Size(c.Width - 16, 22),
                    Text = UiKit.L("推荐大区列表", "Available Realms"),
                };
                y += 28;

                _presetCards = new MirHighlightCard[Presets.Length];
                for (int i = 0; i < Presets.Length; i++)
                {
                    int idx = i;
                    var p = Presets[i];
                    var card = new MirHighlightCard
                    {
                        Parent = this,
                        Location = new Point(c.X + 8, y),
                        Size = new Size(c.Width - 16, 46),
                        Selected = idx == 0,
                    };
                    _ = new MirLabel
                    {
                        Parent = card, AutoSize = false, Location = new Point(12, 6), Size = new Size(card.Size.Width - 100, 18),
                        Font = new Font(Settings.FontName, 9F, FontStyle.Bold),
                        ForeColour = UiKit.GoldTitleColour, OutLine = true, NotControl = true,
                        Text = UiKit.L(p.NameZh, p.NameEn),
                    };
                    _ = new MirLabel
                    {
                        Parent = card, AutoSize = false, Location = new Point(12, 25), Size = new Size(card.Size.Width - 24, 15),
                        Font = new Font(Settings.FontName, 7.5F),
                        ForeColour = UiKit.MutedLabelColour, OutLine = true, NotControl = true,
                        Text = $"{UiKit.L(p.DescZh, p.DescEn)} ({p.Host}:{p.Port})",
                    };
                    card.Click += (o, e) => SelectPreset(idx);
                    _presetCards[i] = card;
                    y += 52;
                }

                y += 4;
                _ = new MirSectionHeader
                {
                    Parent = this,
                    Location = new Point(c.X + 8, y),
                    Size = new Size(c.Width - 16, 22),
                    Text = UiKit.L("自定义连接地址", "Custom Server Address"),
                };
                y += 28;

                var form = new MirInsetBox
                {
                    Parent = this,
                    Location = new Point(c.X + 8, y),
                    Size = new Size(c.Width - 16, 102),
                    NotControl = true,
                };
                int fw = form.Size.Width;

                void AddLabel(string text, int lx, int ly, int lw) =>
                    _ = new MirLabel
                    {
                        Parent = form, AutoSize = false, Location = new Point(lx, ly), Size = new Size(lw, 22),
                        DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                        ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true, Text = text,
                    };

                AddLabel(UiKit.L("区服名称", "Name"), 8, 10, 68);
                _nameInput = new MirSkinInput
                {
                    Parent = form, Location = new Point(82, 8), Size = new Size(fw - 94, 24), MaxLength = 40,
                    Text = string.IsNullOrWhiteSpace(Settings.P_ServerName) ? UiKit.L(Presets[0].NameZh, Presets[0].NameEn) : Settings.P_ServerName,
                };

                AddLabel(UiKit.L("主机 IP", "Host"), 8, 40, 68);
                _ipInput = new MirSkinInput
                {
                    Parent = form, Location = new Point(82, 38), Size = new Size(fw - 178, 24), MaxLength = 64,
                    Text = Settings.IPAddress,
                };
                AddLabel(UiKit.L("端口", "Port"), fw - 92, 40, 32);
                _portInput = new MirSkinInput
                {
                    Parent = form, Location = new Point(fw - 56, 38), Size = new Size(44, 24), MaxLength = 5,
                    Text = Settings.Port.ToString(),
                };

                var keypadBtn = new MirSkinButton
                {
                    Parent = form, Variant = MirButtonVariant.Slim,
                    Location = new Point(82, 70), Size = new Size(112, 20),
                    Text = UiKit.L("打开安全软键盘", "Secure Keypad"),
                };
                keypadBtn.Click += (o, e) => { Dispose(); onOpenKeypad?.Invoke(); };

                var applyBtn = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Accent,
                    Location = new Point(f.X + 4, f.Y + 1), Size = new Size(140, 22),
                    Text = UiKit.L("确认并保存", "Apply"),
                };
                applyBtn.Click += (o, e) =>
                {
                    string prevIp = Settings.IPAddress;
                    int prevPort = Settings.Port;
                    if (!string.IsNullOrWhiteSpace(_nameInput.Text))
                        Settings.P_ServerName = _nameInput.Text.Trim();
                    if (!string.IsNullOrWhiteSpace(_ipInput.Text))
                        Settings.IPAddress = _ipInput.Text.Trim();
                    if (int.TryParse(_portInput.Text.Trim(), out int port) && port > 0 && port <= 65535)
                        Settings.Port = port;
                    Settings.Save();
                    bool changed = !string.Equals(prevIp, Settings.IPAddress, StringComparison.OrdinalIgnoreCase) || prevPort != Settings.Port;
                    Dispose();
                    onApplied?.Invoke(changed);
                };

                var cancelBtn = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Standard,
                    Location = new Point(f.Right - 96, f.Y + 1), Size = new Size(92, 22),
                    Text = UiKit.L("取 消", "Cancel"),
                };
                cancelBtn.Click += (o, e) => Dispose();
            }

            private void SelectPreset(int idx)
            {
                _selectedPreset = idx;
                for (int i = 0; i < _presetCards.Length; i++)
                    _presetCards[i].Selected = (i == idx);
                var p = Presets[idx];
                _nameInput.Text = UiKit.L(p.NameZh, p.NameEn);
                _ipInput.Text = p.Host;
                _portInput.Text = p.Port.ToString();
            }
        }

        public sealed class InputKeyDialog : MirWindowFrame
        {
            public readonly MirSkinButton KeyDelButton, KeyRandButton, KeyEnterButton;
            private readonly LoginDialog _loginDialog;
            private readonly List<MirSkinButton> _buttons = new List<MirSkinButton>();
            private char[] _letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();
            private char[] _numbers = "0123456789".ToCharArray();

            public InputKeyDialog(LoginDialog loginDialog)
            {
                _loginDialog = loginDialog;

                const int w = 236, h = 304;
                FooterStyle = WindowFooterStyle.HeavyBar;
                ShowWatermark = false;
                ShowHeader = true;
                ShowCloseButton = true;
                Title = UiKit.L("安全软键盘", "Secure Keypad");
                Size = new Size(w, h);
                Location = new Point((Settings.ScreenWidth - w) / 2 + 230, (Settings.ScreenHeight - h) / 2 + 20);
                CloseClicked += (o, e) => Dispose();
                Visible = true;

                var f = FooterBounds;
                KeyDelButton = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Slim,
                    Location = new Point(f.X + 2, f.Y + 1), Size = new Size(64, 22),
                    Text = UiKit.L("退格", "Del"),
                };
                KeyDelButton.Click += (o, e) => SecureKeyDelete();

                KeyRandButton = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Slim,
                    Location = new Point(f.X + 70, f.Y + 1), Size = new Size(64, 22),
                    Text = UiKit.L("乱序", "Rand"),
                };
                KeyRandButton.Click += (o, e) =>
                {
                    _letters = new string(_letters.OrderBy(s => Guid.NewGuid()).ToArray()).ToCharArray();
                    _numbers = new string(_numbers.OrderBy(s => Guid.NewGuid()).ToArray()).ToCharArray();
                    UpdateKeys();
                };

                KeyEnterButton = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Accent,
                    Location = new Point(f.Right - 66, f.Y + 1), Size = new Size(64, 22),
                    Text = UiKit.L("确认", "Enter"),
                };
                KeyEnterButton.Click += (o, e) =>
                {
                    KeyPressEventArgs arg = new KeyPressEventArgs((char)Keys.Enter);
                    _loginDialog.TextBox_KeyPress(this, arg);
                };

                UpdateKeys();
            }

            private void DisposeKeys()
            {
                foreach (var button in _buttons)
                    if (button != null && !button.IsDisposed) button.Dispose();
                _buttons.Clear();
            }

            private void UpdateKeys()
            {
                DisposeKeys();

                for (int i = 0; i < _numbers.Length; i++)
                {
                    char key = _numbers[i];
                    var btn = new MirSkinButton
                    {
                        Parent = this, Variant = MirButtonVariant.Slim,
                        Location = new Point(16 + (i % 6 * 34), 40 + (i / 6 * 30)),
                        Size = new Size(31, 26), Text = key.ToString(),
                    };
                    btn.Click += (o, e) => SecureKeyPress(key);
                    _buttons.Add(btn);
                }

                for (int i = 0; i < _letters.Length; i++)
                {
                    char key = _letters[i];
                    var btn = new MirSkinButton
                    {
                        Parent = this, Variant = MirButtonVariant.Slim,
                        Location = new Point(16 + (i % 6 * 34), 104 + (i / 6 * 30)),
                        Size = new Size(31, 26), Text = key.ToString(),
                    };
                    btn.Click += (o, e) => SecureKeyPress(key);
                    _buttons.Add(btn);
                }
            }

            private void SecureKeyPress(char chr)
            {
                var current = GetFocussedInput();
                string keyToAdd = CMain.IsKeyLocked(Keys.CapsLock) ? chr.ToString().ToUpper() : chr.ToString().ToLower();
                current.Text += keyToAdd;
                current.TextBox.SelectionLength = 0;
                current.TextBox.SelectionStart = current.Text.Length;
            }

            private void SecureKeyDelete()
            {
                var current = GetFocussedInput();
                if (current.TextBox.SelectionLength > 0)
                    current.Text = current.Text.Remove(current.TextBox.SelectionStart, current.TextBox.SelectionLength);
                else if (current.Text.Length > 0)
                    current.Text = current.Text.Remove(current.Text.Length - 1);
                current.TextBox.SelectionStart = current.Text.Length;
            }

            private MirSkinInput GetFocussedInput() =>
                _loginDialog.AccountIDTextBox.Focused ? _loginDialog.AccountIDTextBox : _loginDialog.PasswordTextBox;

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                DisposeKeys();
            }
        }

        public sealed class NewAccountDialog : MirWindowFrame
        {
            public MirSkinButton OKButton, CancelButton;
            public MirSkinInput AccountIDTextBox,
                                Password1TextBox,
                                Password2TextBox,
                                EMailTextBox,
                                UserNameTextBox,
                                BirthDateTextBox,
                                QuestionTextBox,
                                AnswerTextBox;

            public MirLabel Description;

            private bool _accountIDValid,
                         _password1Valid,
                         _password2Valid,
                         _eMailValid = true,
                         _userNameValid = true,
                         _birthDateValid = true,
                         _questionValid = true,
                         _answerValid = true;

            public NewAccountDialog()
            {
                const int w = 480, h = 434;
                FooterStyle = WindowFooterStyle.HeavyBar;
                ShowWatermark = true;
                ShowHeader = true;
                ShowCloseButton = true;
                Title = UiKit.L("注册新账号", "Create Account");
                Size = new Size(w, h);
                Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
                CloseClicked += (o, e) => Dispose();

                var c = ContentBounds;
                var f = FooterBounds;

                var form = new MirInsetBox
                {
                    Parent = this,
                    Location = new Point(c.X + 8, c.Y + 6),
                    Size = new Size(c.Width - 16, c.Height - 66),
                    NotControl = true,
                };

                MirSkinInput MakeRow(int rowIdx, string zh, string en, int maxLen, bool pw = false)
                {
                    int ry = 10 + rowIdx * 34;
                    _ = new MirLabel
                    {
                        Parent = form, AutoSize = false, Location = new Point(10, ry + 2), Size = new Size(108, 22),
                        DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                        ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true,
                        Text = UiKit.L(zh, en),
                    };
                    return new MirSkinInput
                    {
                        Parent = form,
                        Location = new Point(126, ry),
                        Size = new Size(form.Size.Width - 142, 26),
                        MaxLength = maxLen,
                        Password = pw,
                    };
                }

                AccountIDTextBox = MakeRow(0, "登录账号*", "Account ID*", Globals.MaxAccountIDLength);
                AccountIDTextBox.TextChanged += AccountIDTextBox_TextChanged;
                AccountIDTextBox.TextBox.GotFocus += AccountIDTextBox_GotFocus;

                Password1TextBox = MakeRow(1, "设置密码*", "Password*", Globals.MaxPasswordLength, pw: true);
                Password1TextBox.TextChanged += Password1TextBox_TextChanged;
                Password1TextBox.TextBox.GotFocus += PasswordTextBox_GotFocus;

                Password2TextBox = MakeRow(2, "确认密码*", "Confirm*", Globals.MaxPasswordLength, pw: true);
                Password2TextBox.TextChanged += Password2TextBox_TextChanged;
                Password2TextBox.TextBox.GotFocus += PasswordTextBox_GotFocus;

                UserNameTextBox = MakeRow(3, "真实姓名", "User Name", 20);
                UserNameTextBox.TextChanged += UserNameTextBox_TextChanged;
                UserNameTextBox.TextBox.GotFocus += UserNameTextBox_GotFocus;

                BirthDateTextBox = MakeRow(4, "出生日期", "Birth Date", 10);
                BirthDateTextBox.TextChanged += BirthDateTextBox_TextChanged;
                BirthDateTextBox.TextBox.GotFocus += BirthDateTextBox_GotFocus;

                QuestionTextBox = MakeRow(5, "密保问题", "Question", 30);
                QuestionTextBox.TextChanged += QuestionTextBox_TextChanged;
                QuestionTextBox.TextBox.GotFocus += QuestionTextBox_GotFocus;

                AnswerTextBox = MakeRow(6, "密保答案", "Answer", 30);
                AnswerTextBox.TextChanged += AnswerTextBox_TextChanged;
                AnswerTextBox.TextBox.GotFocus += AnswerTextBox_GotFocus;

                EMailTextBox = MakeRow(7, "电子邮箱", "E-Mail", 50);
                EMailTextBox.TextChanged += EMailTextBox_TextChanged;
                EMailTextBox.TextBox.GotFocus += EMailTextBox_GotFocus;

                var descWell = new MirInsetBox
                {
                    Parent = this,
                    Location = new Point(c.X + 8, c.Bottom - 54),
                    Size = new Size(c.Width - 16, 48),
                    NotControl = true,
                };
                Description = new MirLabel
                {
                    Location = new Point(8, 4),
                    Parent = descWell,
                    Size = new Size(descWell.Size.Width - 16, 40),
                    DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter,
                    ForeColour = UiKit.GoldTitleColour,
                    OutLine = true,
                    NotControl = true,
                    Visible = true,
                    Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountIdDescription), Globals.MinAccountIDLength, Globals.MaxAccountIDLength),
                };

                OKButton = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Accent,
                    Location = new Point(w / 2 - 110, f.Y + 1), Size = new Size(102, 22),
                    Text = UiKit.L("确认注册", "Register"), Enabled = false,
                };
                OKButton.Click += (o, e) => CreateAccount();

                CancelButton = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Standard,
                    Location = new Point(w / 2 + 8, f.Y + 1), Size = new Size(102, 22),
                    Text = UiKit.L("取 消", "Cancel"),
                };
                CancelButton.Click += (o, e) => Dispose();
            }

            private void ShowHint(string text, bool isError = false)
            {
                Description.Visible = true;
                Description.ForeColour = isError ? UiKit.DangerColour : UiKit.GoldTitleColour;
                Description.Text = text;
            }

            private void AccountIDTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinAccountIDLength + "," + Globals.MaxAccountIDLength + "}$");
                _accountIDValid = !string.IsNullOrEmpty(AccountIDTextBox.Text) && reg.IsMatch(AccountIDTextBox.Text);
                if (!string.IsNullOrEmpty(AccountIDTextBox.Text) && !_accountIDValid)
                    ShowHint(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountIdDescription), Globals.MinAccountIDLength, Globals.MaxAccountIDLength), isError: true);
                else
                    ShowHint(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountIdDescription), Globals.MinAccountIDLength, Globals.MaxAccountIDLength));
                RefreshConfirmButton();
            }

            private void Password1TextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");
                _password1Valid = !string.IsNullOrEmpty(Password1TextBox.Text) && reg.IsMatch(Password1TextBox.Text);
                ShowHint(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PasswordDescription), Globals.MinPasswordLength, Globals.MaxPasswordLength),
                    isError: !string.IsNullOrEmpty(Password1TextBox.Text) && !_password1Valid);
                Password2TextBox_TextChanged(sender, e);
            }

            private void Password2TextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");
                _password2Valid = !string.IsNullOrEmpty(Password2TextBox.Text) && reg.IsMatch(Password2TextBox.Text) && Password1TextBox.Text == Password2TextBox.Text;
                if (!string.IsNullOrEmpty(Password2TextBox.Text) && !_password2Valid)
                    ShowHint(UiKit.L("两次输入的密码不一致", "Passwords do not match"), isError: true);
                RefreshConfirmButton();
            }

            private void EMailTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"\w+([-+.]\w+)*@\w+([-.]\w+)*\.\w+([-.]\w+)*");
                _eMailValid = string.IsNullOrEmpty(EMailTextBox.Text) || (reg.IsMatch(EMailTextBox.Text) && EMailTextBox.Text.Length <= 50);
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EmailAddressDescription), isError: !_eMailValid);
                RefreshConfirmButton();
            }

            private void UserNameTextBox_TextChanged(object sender, EventArgs e)
            {
                _userNameValid = string.IsNullOrEmpty(UserNameTextBox.Text) || UserNameTextBox.Text.Length <= 20;
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.UserNameDescription), isError: !_userNameValid);
                RefreshConfirmButton();
            }

            private void BirthDateTextBox_TextChanged(object sender, EventArgs e)
            {
                _birthDateValid = string.IsNullOrEmpty(BirthDateTextBox.Text) || (DateTime.TryParse(BirthDateTextBox.Text, out _) && BirthDateTextBox.Text.Length <= 10);
                ShowHint(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BirthDateDescription),
                    Thread.CurrentThread.CurrentCulture.DateTimeFormat.ShortDatePattern.ToUpper()), isError: !_birthDateValid);
                RefreshConfirmButton();
            }

            private void QuestionTextBox_TextChanged(object sender, EventArgs e)
            {
                _questionValid = string.IsNullOrEmpty(QuestionTextBox.Text) || QuestionTextBox.Text.Length <= 30;
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretQuestionDescription), isError: !_questionValid);
                RefreshConfirmButton();
            }

            private void AnswerTextBox_TextChanged(object sender, EventArgs e)
            {
                _answerValid = string.IsNullOrEmpty(AnswerTextBox.Text) || AnswerTextBox.Text.Length <= 30;
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretAnswerDescription), isError: !_answerValid);
                RefreshConfirmButton();
            }

            private void AccountIDTextBox_GotFocus(object sender, EventArgs e) =>
                ShowHint(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountIdDescription), Globals.MinAccountIDLength, Globals.MaxAccountIDLength));
            private void PasswordTextBox_GotFocus(object sender, EventArgs e) =>
                ShowHint(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PasswordDescription), Globals.MinPasswordLength, Globals.MaxPasswordLength));
            private void EMailTextBox_GotFocus(object sender, EventArgs e) =>
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EmailAddressDescription));
            private void UserNameTextBox_GotFocus(object sender, EventArgs e) =>
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.UserNameDescription));
            private void BirthDateTextBox_GotFocus(object sender, EventArgs e) =>
                ShowHint(GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BirthDateDescription),
                    Thread.CurrentThread.CurrentCulture.DateTimeFormat.ShortDatePattern.ToUpper()));
            private void QuestionTextBox_GotFocus(object sender, EventArgs e) =>
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretQuestionDescription));
            private void AnswerTextBox_GotFocus(object sender, EventArgs e) =>
                ShowHint(GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretAnswerDescription));

            private void RefreshConfirmButton()
            {
                OKButton.Enabled = _accountIDValid && _password1Valid && _password2Valid && _eMailValid &&
                                   _userNameValid && _birthDateValid && _questionValid && _answerValid;
            }

            private void CreateAccount()
            {
                OKButton.Enabled = false;
                Network.Enqueue(new C.NewAccount
                {
                    AccountID = AccountIDTextBox.Text,
                    Password = Password1TextBox.Text,
                    EMailAddress = EMailTextBox.Text,
                    BirthDate = !string.IsNullOrEmpty(BirthDateTextBox.Text) ? DateTime.Parse(BirthDateTextBox.Text) : DateTime.MinValue,
                    UserName = UserNameTextBox.Text,
                    SecretQuestion = QuestionTextBox.Text,
                    SecretAnswer = AnswerTextBox.Text,
                });
            }

            public override void Show()
            {
                Visible = true;
                AccountIDTextBox.SetFocus();
            }
        }

        public sealed class ChangePasswordDialog : MirWindowFrame
        {
            public readonly MirSkinButton OKButton, CancelButton;
            public readonly MirSkinInput AccountIDTextBox,
                                         CurrentPasswordTextBox,
                                         NewPassword1TextBox,
                                         NewPassword2TextBox;
            private readonly MirLabel _hintLabel;

            private bool _accountIDValid,
                         _currentPasswordValid,
                         _newPassword1Valid,
                         _newPassword2Valid;

            public ChangePasswordDialog()
            {
                const int w = 408, h = 278;
                FooterStyle = WindowFooterStyle.HeavyBar;
                ShowWatermark = true;
                ShowHeader = true;
                ShowCloseButton = true;
                Title = UiKit.L("修改账号密码", "Change Password");
                Size = new Size(w, h);
                Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
                CloseClicked += (o, e) => Dispose();

                var c = ContentBounds;
                var f = FooterBounds;

                var form = new MirInsetBox
                {
                    Parent = this,
                    Location = new Point(c.X + 8, c.Y + 6),
                    Size = new Size(c.Width - 16, c.Height - 36),
                    NotControl = true,
                };

                MirSkinInput MakeRow(int rowIdx, string zh, string en, int maxLen, bool pw = false)
                {
                    int ry = 12 + rowIdx * 36;
                    _ = new MirLabel
                    {
                        Parent = form, AutoSize = false, Location = new Point(10, ry + 2), Size = new Size(96, 22),
                        DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                        ForeColour = UiKit.WarmBodyColour, OutLine = true, NotControl = true,
                        Text = UiKit.L(zh, en),
                    };
                    return new MirSkinInput
                    {
                        Parent = form,
                        Location = new Point(114, ry),
                        Size = new Size(form.Size.Width - 130, 26),
                        MaxLength = maxLen,
                        Password = pw,
                    };
                }

                AccountIDTextBox = MakeRow(0, "登录账号", "Account ID", Globals.MaxAccountIDLength);
                AccountIDTextBox.TextChanged += AccountIDTextBox_TextChanged;

                CurrentPasswordTextBox = MakeRow(1, "当前密码", "Current PW", Globals.MaxPasswordLength, pw: true);
                CurrentPasswordTextBox.TextChanged += CurrentPasswordTextBox_TextChanged;

                NewPassword1TextBox = MakeRow(2, "新的密码", "New PW", Globals.MaxPasswordLength, pw: true);
                NewPassword1TextBox.TextChanged += NewPassword1TextBox_TextChanged;

                NewPassword2TextBox = MakeRow(3, "确认密码", "Confirm PW", Globals.MaxPasswordLength, pw: true);
                NewPassword2TextBox.TextChanged += NewPassword2TextBox_TextChanged;

                _hintLabel = new MirLabel
                {
                    Parent = this, AutoSize = false,
                    Location = new Point(c.X + 12, c.Bottom - 24),
                    Size = new Size(c.Width - 24, 18),
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8F),
                    ForeColour = UiKit.MutedLabelColour,
                    OutLine = true, NotControl = true,
                    Text = UiKit.L("请输入账号、当前密码及新密码", "Enter account, current and new password"),
                };

                OKButton = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Accent,
                    Location = new Point(w / 2 - 104, f.Y + 1), Size = new Size(96, 22),
                    Text = UiKit.L("确认修改", "Confirm"), Enabled = false,
                };
                OKButton.Click += (o, e) => ChangePassword();

                CancelButton = new MirSkinButton
                {
                    Parent = this, Variant = MirButtonVariant.Standard,
                    Location = new Point(w / 2 + 8, f.Y + 1), Size = new Size(96, 22),
                    Text = UiKit.L("取 消", "Cancel"),
                };
                CancelButton.Click += (o, e) => Dispose();
            }

            void RefreshConfirmButton()
            {
                OKButton.Enabled = _accountIDValid && _currentPasswordValid && _newPassword1Valid && _newPassword2Valid;
                if (OKButton.Enabled)
                {
                    _hintLabel.ForeColour = UiKit.PositiveColour;
                    _hintLabel.Text = UiKit.L("信息有效，可提交修改", "Ready to update password");
                }
            }

            private void AccountIDTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinAccountIDLength + "," + Globals.MaxAccountIDLength + "}$");
                _accountIDValid = !string.IsNullOrEmpty(AccountIDTextBox.Text) && reg.IsMatch(AccountIDTextBox.Text);
                if (!string.IsNullOrEmpty(AccountIDTextBox.Text) && !_accountIDValid)
                {
                    _hintLabel.ForeColour = UiKit.DangerColour;
                    _hintLabel.Text = UiKit.L("账号格式无效", "Invalid account ID");
                }
                RefreshConfirmButton();
            }

            private void CurrentPasswordTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");
                _currentPasswordValid = !string.IsNullOrEmpty(CurrentPasswordTextBox.Text) && reg.IsMatch(CurrentPasswordTextBox.Text);
                RefreshConfirmButton();
            }

            private void NewPassword1TextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");
                _newPassword1Valid = !string.IsNullOrEmpty(NewPassword1TextBox.Text) && reg.IsMatch(NewPassword1TextBox.Text);
                NewPassword2TextBox_TextChanged(sender, e);
            }

            private void NewPassword2TextBox_TextChanged(object sender, EventArgs e)
            {
                _newPassword2Valid = _newPassword1Valid && NewPassword1TextBox.Text == NewPassword2TextBox.Text;
                if (!string.IsNullOrEmpty(NewPassword2TextBox.Text) && !_newPassword2Valid)
                {
                    _hintLabel.ForeColour = UiKit.DangerColour;
                    _hintLabel.Text = UiKit.L("两次输入的新密码不一致", "New passwords do not match");
                }
                RefreshConfirmButton();
            }

            private void ChangePassword()
            {
                OKButton.Enabled = false;
                Network.Enqueue(new C.ChangePassword
                {
                    AccountID = AccountIDTextBox.Text,
                    CurrentPassword = CurrentPasswordTextBox.Text,
                    NewPassword = NewPassword1TextBox.Text
                });
            }

            public override void Show()
            {
                Visible = true;
                AccountIDTextBox.SetFocus();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _background = null;
                Version = null;
                _login = null;
                _account = null;
                _password = null;
                _serverSelect = null;
                _connectBox = null;
            }

            base.Dispose(disposing);
        }
    }
}
