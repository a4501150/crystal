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

        private MirAnimatedControl _background;
        public MirLabel Version;

        private LoginDialog _login;
        private NewAccountDialog _account;
        private ChangePasswordDialog _password;

        private MirMessageBox _connectBox;

        private InputKeyDialog _ViewKey;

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

            _login = new LoginDialog {Parent = _background, Visible = false};
            _login.AccountButton.Click += (o, e) =>
                {
                    _login.Hide();
                    if(_ViewKey != null && !_ViewKey.IsDisposed) _ViewKey.Dispose();
                    _account = new NewAccountDialog { Parent = _background };
                    _account.Disposing += (o1, e1) => _login.Show();
                };

            _login.PassButton.Click += (o, e) =>
                {
                    OpenPasswordChangeDialog(string.Empty, string.Empty);                    
                };

            _login.ViewKeyButton.Click += (o, e) =>     //ADD
            {
                if (_ViewKey != null && !_ViewKey.IsDisposed) return;

                _ViewKey = new InputKeyDialog(_login) { Parent = _background };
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
                    Network.Connect();
                    _connectBox.Show();
                };
        }

        public override void Process()
        {
            if (!Network.Connected && _connectBox.Label != null)
                _connectBox.Label.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AttemptingConnect),"\n\n", Network.ConnectAttempt);
        }
        public override void ProcessPacket(Packet p)
        {
            switch (p.Index)
            {
                case (short)ServerPacketIds.Connected:
                    Network.Connected = true;
                    SendVersion();
                    break;
                case (short)ServerPacketIds.ClientVersion:
                    ClientVersion((S.ClientVersion) p);
                    break;
                case (short)ServerPacketIds.NewAccount:
                    NewAccount((S.NewAccount) p);
                    break;
                case (short)ServerPacketIds.ChangePassword:
                    ChangePassword((S.ChangePassword) p);
                    break;
                case (short)ServerPacketIds.ChangePasswordBanned:
                    ChangePassword((S.ChangePasswordBanned) p);
                    break;
                case (short)ServerPacketIds.Login:
                    Login((S.Login) p);
                    break;
                case (short)ServerPacketIds.LoginBanned:
                    Login((S.LoginBanned) p);
                    break;
                case (short)ServerPacketIds.LoginSuccess:
                    Login((S.LoginSuccess) p);
                    break;
                default:
                    base.ProcessPacket(p);
                    break;
            }
        }

        private  void SendVersion()
        {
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
                    _connectBox.Dispose();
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
                                             p.ExpiryDate, Math.Floor(d.TotalHours), d.Minutes, d.Seconds ));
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
            if(_ViewKey != null && !_ViewKey.IsDisposed) _ViewKey.Dispose();

            SoundManager.PlaySound(SoundList.LoginEffect);
            _background.Animated = true;
            _background.AfterAnimation += (o, e) =>
                {
                    Dispose();
                    ActiveScene = new SelectScene(p.Characters);
                };
        }

        public sealed class LoginDialog : MirImageControl
        {
            public MirImageControl TitleLabel, AccountIDLabel, PassLabel;
            public MirButton AccountButton, CloseButton, OKButton, PassButton, ViewKeyButton, LangButton;
            public MirCheckBox RememberCheckBox, AutoLoginCheckBox;
            public MirTextBox AccountIDTextBox, PasswordTextBox;
            private MirLabel _titleText, _accText, _passText, _noticeText, _footerLabel;
            private MirSectionHeader _serverHeader;
            private MirButton _headerCloseButton;
            private bool _accountIDValid, _passwordValid;

            public LoginDialog()
            {
                const int w = 486, h = 488;
                var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("传奇 2 · 账号登录", "Legend of Mir 2 · Login"), out _titleText, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
                Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
                PixelDetect = false;

                var c = layout.Content;
                var f = layout.Footer;

                _headerCloseButton = UiKitSkin.CreateCloseButton(this, w, () => Program.Form.Close());

                // Keep legacy image fields non-null hidden placeholders if any external code inspects them
                TitleLabel = new MirImageControl { Parent = this, Visible = false };
                AccountIDLabel = new MirImageControl { Parent = this, Visible = false };
                PassLabel = new MirImageControl { Parent = this, Visible = false };

                // Top Server status banner matching BuildLoginDialog 1:1
                int y = c.Y + 10;
                string srvName = string.IsNullOrWhiteSpace(Settings.P_ServerName) ? Settings.IPAddress : Settings.P_ServerName;
                _serverHeader = new MirSectionHeader
                {
                    Parent = this,
                    Location = new Point(c.X + 8, y),
                    Size = new Size(c.Width - 16, 24),
                    Text = $"{UiKitSkin.L("当前服务器：", "Server: ")}{srvName}    [{UiKitSkin.L("流畅", "Online")}]",
                    DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                };
                y += 38;

                // Form card matching BuildLoginDialog (142px height)
                var formBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 20, y), Size = new Size(c.Width - 40, 142), NotControl = true };
                int fw = formBox.Size.Width;

                _accText = new MirLabel
                {
                    Parent = formBox, AutoSize = false, Location = new Point(18, 18), Size = new Size(76, 22),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 9F, FontStyle.Bold), ForeColour = Color.FromArgb(236, 222, 186), OutLine = true, NotControl = true,
                    Text = UiKitSkin.L("游戏账号", "Account"),
                };
                AccountIDTextBox = UiKitSkin.CreateInputBox(formBox, new Point(98, 16), new Size(fw - 118, 26), out _, maxLength: Globals.MaxAccountIDLength);
                AccountIDTextBox.TextBox.TextChanged += AccountIDTextBox_TextChanged;
                AccountIDTextBox.TextBox.KeyPress += TextBox_KeyPress;

                _passText = new MirLabel
                {
                    Parent = formBox, AutoSize = false, Location = new Point(18, 56), Size = new Size(76, 22),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 9F, FontStyle.Bold), ForeColour = Color.FromArgb(236, 222, 186), OutLine = true, NotControl = true,
                    Text = UiKitSkin.L("登录密码", "Password"),
                };
                PasswordTextBox = UiKitSkin.CreateInputBox(formBox, new Point(98, 54), new Size(fw - 118, 26), out _, maxLength: Globals.MaxPasswordLength, password: true);
                PasswordTextBox.TextBox.TextChanged += PasswordTextBox_TextChanged;
                PasswordTextBox.TextBox.KeyPress += TextBox_KeyPress;

                // Blueprint option row: Remember Account + Auto Login + Live Language Toggle
                RememberCheckBox = UiKitSkin.CreateCheckBox(formBox, new Point(98, 98), new Size(104, 20), UiKitSkin.L("记住账号", "Remember"), Settings.RememberAccount);
                RememberCheckBox.Click += (o, e) =>
                {
                    Settings.RememberAccount = RememberCheckBox.Checked;
                    if (!Settings.RememberAccount && AutoLoginCheckBox != null)
                    {
                        AutoLoginCheckBox.Checked = false;
                        Settings.AutoLogin = false;
                    }
                    Settings.Save();
                };

                AutoLoginCheckBox = UiKitSkin.CreateCheckBox(formBox, new Point(208, 98), new Size(104, 20), UiKitSkin.L("自动登录", "Auto Login"), Settings.AutoLogin);
                AutoLoginCheckBox.Click += (o, e) =>
                {
                    Settings.AutoLogin = AutoLoginCheckBox.Checked;
                    if (Settings.AutoLogin && RememberCheckBox != null)
                    {
                        RememberCheckBox.Checked = true;
                        Settings.RememberAccount = true;
                    }
                    Settings.Save();
                };

                LangButton = UiKitSkin.CreateButton(formBox, new Point(fw - 78, 98), new Size(60, 20),
                    UiKitSkin.IsChinese() ? "中 / EN" : "EN / 中", MirButtonVariant.Slim, ToggleLoginLanguage);

                y += 160;

                // Prominent Hero Login button matching BuildLoginDialog (270x35)
                OKButton = UiKitSkin.CreateButton(this, new Point(c.X + (c.Width - 270) / 2, y), new Size(270, 35), UiKitSkin.L("进入玛法大陆 · 登 录", "ENTER MIR2 · LOGIN"), MirButtonVariant.Hero, Login);
                OKButton.Enabled = false;

                y += 52;
                _ = new MirDivider { Parent = this, Location = new Point(c.X + 20, y), Size = new Size(c.Width - 40, 6), NotControl = true };
                y += 20;

                // 3 utility buttons row matching BuildLoginDialog (bw = 124)
                int bw = 124;
                int startX = c.X + (c.Width - (bw * 3 + 16)) / 2;
                AccountButton = UiKitSkin.CreateButton(this, new Point(startX, y), new Size(bw, 25), UiKitSkin.L("注册新账号", "Register"));
                PassButton = UiKitSkin.CreateButton(this, new Point(startX + bw + 8, y), new Size(bw, 25), UiKitSkin.L("修改密码", "Password"));
                ViewKeyButton = UiKitSkin.CreateButton(this, new Point(startX + (bw + 8) * 2, y), new Size(bw, 25), UiKitSkin.L("安全软键盘", "Keypad"));

                y += 42;
                var noticeBox = new MirInsetBox { Parent = this, Location = new Point(c.X + 20, y), Size = new Size(c.Width - 40, 56), NotControl = true };
                _noticeText = new MirLabel
                {
                    Parent = noticeBox, AutoSize = false, Location = new Point(12, 8), Size = new Size(noticeBox.Size.Width - 24, 40),
                    DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.Left,
                    Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(196, 190, 174), OutLine = true, NotControl = true,
                    Text = UiKitSkin.L(
                        "最新公告：全新 2x Retina 引擎与跨图自动寻路已上线！\n健康游戏忠告：抵制不良游戏，拒绝盗版游戏，适度游戏益脑。",
                        "Notice: Native 2x Retina UiKit engine & cross-map AutoPilot are live!\nPlay responsibly and keep your account credentials safe."),
                };

                // Heavy footer: branding left + Exit button right
                _footerLabel = new MirLabel
                {
                    Parent = this, AutoSize = false, Location = new Point(f.X + 8, f.Y + 2), Size = new Size(220, 20),
                    DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 8F), ForeColour = Color.FromArgb(230, 224, 210), OutLine = true, NotControl = true,
                    Text = "Crystal Native · 2x Retina",
                };
                CloseButton = UiKitSkin.CreateButton(this, new Point(f.Right - 92, f.Y + 1), new Size(88, 22), UiKitSkin.L("退出游戏", "Exit Game"), MirButtonVariant.Standard, () => Program.Form.Close());

                PasswordTextBox.Text = Settings.AutoLogin ? Settings.Password : string.Empty;
                AccountIDTextBox.Text = Settings.RememberAccount ? Settings.AccountID : string.Empty;
            }

            private void ToggleLoginLanguage()
            {
                Settings.Language = UiKitSkin.IsChinese() ? "English" : "Chinese";
                try
                {
                    string file = Path.Combine(Settings.GameDataPath, "Text", "Client", Settings.Language + ".json");
                    if (File.Exists(file)) GameLanguage.LoadClientLanguage(file);
                }
                catch { }
                Settings.Save();
                if (_titleText != null) _titleText.Text = UiKitSkin.L("传奇 2 · 账号登录", "Legend of Mir 2 · Login");
                string srvName = string.IsNullOrWhiteSpace(Settings.P_ServerName) ? Settings.IPAddress : Settings.P_ServerName;
                if (_serverHeader != null) _serverHeader.Text = $"{UiKitSkin.L("当前服务器：", "Server: ")}{srvName}    [{UiKitSkin.L("流畅", "Online")}]";
                if (LangButton != null) LangButton.Text = UiKitSkin.IsChinese() ? "中 / EN" : "EN / 中";
                if (_accText != null) _accText.Text = UiKitSkin.L("游戏账号", "Account");
                if (_passText != null) _passText.Text = UiKitSkin.L("登录密码", "Password");
                if (RememberCheckBox != null) RememberCheckBox.LabelText = UiKitSkin.L("记住账号", "Remember");
                if (AutoLoginCheckBox != null) AutoLoginCheckBox.LabelText = UiKitSkin.L("自动登录", "Auto Login");
                if (ViewKeyButton != null) ViewKeyButton.Text = UiKitSkin.L("安全软键盘", "Keypad");
                if (OKButton != null) OKButton.Text = UiKitSkin.L("进入玛法大陆 · 登 录", "ENTER MIR2 · LOGIN");
                if (AccountButton != null) AccountButton.Text = UiKitSkin.L("注册新账号", "Register");
                if (PassButton != null) PassButton.Text = UiKitSkin.L("修改密码", "Password");
                if (CloseButton != null) CloseButton.Text = UiKitSkin.L("退出游戏", "Exit Game");
                if (_noticeText != null)
                {
                    _noticeText.Text = UiKitSkin.L(
                        "最新公告：全新 2x Retina 引擎与跨图自动寻路已上线！\n健康游戏忠告：抵制不良游戏，拒绝盗版游戏，适度游戏益脑。",
                        "Notice: Native 2x Retina UiKit engine & cross-map AutoPilot are live!\nPlay responsibly and keep your account credentials safe.");
                }
            }

            private void AccountIDTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg =
                    new Regex(@"^[A-Za-z0-9]{" + Globals.MinAccountIDLength + "," + Globals.MaxAccountIDLength + "}$");

                if (string.IsNullOrEmpty(AccountIDTextBox.Text) || !reg.IsMatch(AccountIDTextBox.TextBox.Text))
                {
                    _accountIDValid = false;
                    AccountIDTextBox.Border = !string.IsNullOrEmpty(AccountIDTextBox.Text);
                    AccountIDTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _accountIDValid = true;
                    AccountIDTextBox.Border = true;
                    AccountIDTextBox.BorderColour = Color.Green;
                }

                RefreshLoginButton();
            }
            private void PasswordTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg =
                    new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");

                if (string.IsNullOrEmpty(PasswordTextBox.TextBox.Text) || !reg.IsMatch(PasswordTextBox.TextBox.Text))
                {
                    _passwordValid = false;
                    PasswordTextBox.Border = !string.IsNullOrEmpty(PasswordTextBox.TextBox.Text);
                    PasswordTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _passwordValid = true;
                    PasswordTextBox.Border = true;
                    PasswordTextBox.BorderColour = Color.Green;
                }

                RefreshLoginButton();
            }
            public void TextBox_KeyPress(object sender, KeyPressEventArgs e)
            {
                if (sender == null || e.KeyChar != (char) Keys.Enter) return;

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
                if (Settings.RememberAccount)
                    Settings.AccountID = AccountIDTextBox.Text;
                else
                    Settings.AccountID = string.Empty;
                Settings.Password = Settings.AutoLogin ? PasswordTextBox.Text : string.Empty;
                Settings.Save();
                Network.Enqueue(new C.Login {AccountID = AccountIDTextBox.Text, Password = PasswordTextBox.Text});
            }

            public override void Show()
            {
                if (Visible) return;
                Visible = true;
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

            #region Disposable

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    TitleLabel = null;
                    AccountIDLabel = null;
                    PassLabel = null;
                    AccountButton = null;
                    CloseButton = null;
                    OKButton = null;
                    PassButton = null;
                    AccountIDTextBox = null;
                    PasswordTextBox = null;

                }

                base.Dispose(disposing);
            }

            #endregion
        }

        public sealed class InputKeyDialog : MirImageControl
        {
            public readonly MirButton KeyEscButton, KeyDelButton, KeyRandButton, KeyEnterButton;

            private LoginDialog _loginDialog;

            private List<MirButton> _buttons = new List<MirButton>();

            private char[] _letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();
            private char[] _numbers = "0123456789".ToCharArray();

            public InputKeyDialog(LoginDialog loginDialog)
            {
                _loginDialog = loginDialog;

                const int w = 236, h = 304;
                var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("安全软键盘", "Secure Keypad"), out _, WindowFooterStyle.HeavyBar, showWatermark: false, showHeader: true);
                Location = new Point((Client.Settings.ScreenWidth - w) / 2 + 230, (Client.Settings.ScreenHeight - h) / 2 + 20);
                Visible = true;
                var f = layout.Footer;

                KeyEscButton = UiKitSkin.CreateCloseButton(this, w, Dispose);
                KeyDelButton = UiKitSkin.CreateButton(this, new Point(f.X + 2, f.Y + 1), new Size(64, 22), UiKitSkin.L("退格", "Del"), MirButtonVariant.Slim, SecureKeyDelete);
                KeyRandButton = UiKitSkin.CreateButton(this, new Point(f.X + 70, f.Y + 1), new Size(64, 22), UiKitSkin.L("乱序", "Rand"), MirButtonVariant.Slim, () =>
                {
                    _letters = new string(_letters.OrderBy(s => Guid.NewGuid()).ToArray()).ToCharArray();
                    _numbers = new string(_numbers.OrderBy(s => Guid.NewGuid()).ToArray()).ToCharArray();
                    UpdateKeys();
                });
                KeyEnterButton = UiKitSkin.CreateButton(this, new Point(f.Right - 66, f.Y + 1), new Size(64, 22), UiKitSkin.L("确认", "Enter"), MirButtonVariant.Accent, () =>
                {
                    KeyPressEventArgs arg = new KeyPressEventArgs((char)Keys.Enter);
                    _loginDialog.TextBox_KeyPress(this, arg);
                });

                UpdateKeys();
            }

            private void DisposeKeys()
            {
                foreach(MirButton button in _buttons)
                {
                    if (button != null && !button.IsDisposed) button.Dispose();
                }
                _buttons.Clear();
            }

            private void UpdateKeys()
            {
                DisposeKeys();

                for (int i = 0; i < _numbers.Length; i++)
                {
                    char key = _numbers[i];
                    MirButton numButton = UiKitSkin.CreateButton(this, new Point(16 + (i % 6 * 34), 40 + (i / 6 * 30)), new Size(31, 26), key.ToString(), MirButtonVariant.Slim, () => SecureKeyPress(key));
                    _buttons.Add(numButton);
                }

                for (int i = 0; i < _letters.Length; i++)
                {
                    char key = _letters[i];
                    MirButton alphButton = UiKitSkin.CreateButton(this, new Point(16 + (i % 6 * 34), 104 + (i / 6 * 30)), new Size(31, 26), key.ToString(), MirButtonVariant.Slim, () => SecureKeyPress(key));
                    _buttons.Add(alphButton);
                }
            }

            private void SecureKeyPress(char chr)
            {
                MirTextBox currentTextBox = GetFocussedTextBox();

                string keyToAdd = chr.ToString();

                if (CMain.IsKeyLocked(Keys.CapsLock)) 
                    keyToAdd = keyToAdd.ToUpper(); 
                else 
                    keyToAdd = keyToAdd.ToLower();

                currentTextBox.Text += keyToAdd;
                currentTextBox.TextBox.SelectionLength = 0;
                currentTextBox.TextBox.SelectionStart = currentTextBox.Text.Length;
            }

            private void SecureKeyDelete()
            {
                MirTextBox currentTextBox = GetFocussedTextBox();

                if (currentTextBox.TextBox.SelectionLength > 0)
                {
                    currentTextBox.Text = currentTextBox.Text.Remove(currentTextBox.TextBox.SelectionStart, currentTextBox.TextBox.SelectionLength);
                }
                else if (currentTextBox.Text.Length > 0)
                {
                    currentTextBox.Text = currentTextBox.Text.Remove(currentTextBox.Text.Length - 1);
                }

                currentTextBox.TextBox.SelectionStart = currentTextBox.Text.Length;
            }

            private MirTextBox GetFocussedTextBox()
            {
                if (_loginDialog.AccountIDTextBox.TextBox.Focused)
                    return _loginDialog.AccountIDTextBox;
                else
                    return _loginDialog.PasswordTextBox;
            }

            #region Disposable
            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);

                DisposeKeys();
            }
            #endregion
        }

        public sealed class NewAccountDialog : MirImageControl
        {
            public MirButton OKButton, CancelButton;

            public MirTextBox AccountIDTextBox,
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
                var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("注册新账号", "Create Account"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
                Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
                var c = layout.Content;
                var f = layout.Footer;
                UiKitSkin.CreateCloseButton(this, w, Dispose);

                var form = new MirInsetBox { Parent = this, Location = new Point(c.X + 8, c.Y + 6), Size = new Size(c.Width - 16, c.Height - 66), NotControl = true };
                MirTextBox MakeRow(int rowIdx, string zh, string en, int maxLen, bool pw = false)
                {
                    int ry = 10 + rowIdx * 34;
                    _ = new MirLabel
                    {
                        Parent = form, AutoSize = false, Location = new Point(10, ry + 2), Size = new Size(108, 22),
                        DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                        ForeColour = UiKitSkin.WarmBodyColour, OutLine = true, NotControl = true,
                        Text = UiKitSkin.L(zh, en),
                    };
                    return UiKitSkin.CreateInputBox(form, new Point(126, ry), new Size(form.Size.Width - 142, 26), out _, maxLength: maxLen, password: pw);
                }

                AccountIDTextBox = MakeRow(0, "登录账号*", "Account ID*", Globals.MaxAccountIDLength);
                AccountIDTextBox.TextBox.TextChanged += AccountIDTextBox_TextChanged;
                AccountIDTextBox.TextBox.GotFocus += AccountIDTextBox_GotFocus;

                Password1TextBox = MakeRow(1, "设置密码*", "Password*", Globals.MaxPasswordLength, pw: true);
                Password1TextBox.TextBox.TextChanged += Password1TextBox_TextChanged;
                Password1TextBox.TextBox.GotFocus += PasswordTextBox_GotFocus;

                Password2TextBox = MakeRow(2, "确认密码*", "Confirm*", Globals.MaxPasswordLength, pw: true);
                Password2TextBox.TextBox.TextChanged += Password2TextBox_TextChanged;
                Password2TextBox.TextBox.GotFocus += PasswordTextBox_GotFocus;

                UserNameTextBox = MakeRow(3, "真实姓名", "User Name", 20);
                UserNameTextBox.TextBox.TextChanged += UserNameTextBox_TextChanged;
                UserNameTextBox.TextBox.GotFocus += UserNameTextBox_GotFocus;

                BirthDateTextBox = MakeRow(4, "出生日期", "Birth Date", 10);
                BirthDateTextBox.TextBox.TextChanged += BirthDateTextBox_TextChanged;
                BirthDateTextBox.TextBox.GotFocus += BirthDateTextBox_GotFocus;

                QuestionTextBox = MakeRow(5, "密保问题", "Question", 30);
                QuestionTextBox.TextBox.TextChanged += QuestionTextBox_TextChanged;
                QuestionTextBox.TextBox.GotFocus += QuestionTextBox_GotFocus;

                AnswerTextBox = MakeRow(6, "密保答案", "Answer", 30);
                AnswerTextBox.TextBox.TextChanged += AnswerTextBox_TextChanged;
                AnswerTextBox.TextBox.GotFocus += AnswerTextBox_GotFocus;

                EMailTextBox = MakeRow(7, "电子邮箱", "E-Mail", 50);
                EMailTextBox.TextBox.TextChanged += EMailTextBox_TextChanged;
                EMailTextBox.TextBox.GotFocus += EMailTextBox_GotFocus;

                var descWell = new MirInsetBox { Parent = this, Location = new Point(c.X + 8, c.Bottom - 54), Size = new Size(c.Width - 16, 48), NotControl = true };
                Description = new MirLabel
                {
                    Location = new Point(8, 4), Parent = descWell, Size = new Size(descWell.Size.Width - 16, 40),
                    DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter,
                    ForeColour = UiKitSkin.GoldTitleColour, OutLine = true, NotControl = true, Visible = false
                };

                OKButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 110, f.Y + 1), new Size(102, 22), UiKitSkin.L("确认注册", "Register"), MirButtonVariant.Accent, CreateAccount);
                OKButton.Enabled = false;
                CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 8, f.Y + 1), new Size(102, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Dispose);
            }


            private void AccountIDTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinAccountIDLength + "," + Globals.MaxAccountIDLength + "}$");

                if (string.IsNullOrEmpty(AccountIDTextBox.Text) || !reg.IsMatch(AccountIDTextBox.Text))
                {
                    _accountIDValid = false;
                    AccountIDTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _accountIDValid = true;
                    AccountIDTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void Password1TextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");

                if (string.IsNullOrEmpty(Password1TextBox.Text) || !reg.IsMatch(Password1TextBox.Text))
                {
                    _password1Valid = false;
                    Password1TextBox.BorderColour = Color.Red;
                }
                else
                {
                    _password1Valid = true;
                    Password1TextBox.BorderColour = Color.Green;
                }
                Password2TextBox_TextChanged(sender, e);
            }
            private void Password2TextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");

                if (string.IsNullOrEmpty(Password2TextBox.Text) || !reg.IsMatch(Password2TextBox.Text) ||
                    Password1TextBox.Text != Password2TextBox.Text)
                {
                    _password2Valid = false;
                    Password2TextBox.BorderColour = Color.Red;
                }
                else
                {
                    _password2Valid = true;
                    Password2TextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void EMailTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"\w+([-+.]\w+)*@\w+([-.]\w+)*\.\w+([-.]\w+)*");
                if (string.IsNullOrEmpty(EMailTextBox.Text))
                {
                    _eMailValid = true;
                    EMailTextBox.BorderColour = Color.Gray;
                }
                else if (!reg.IsMatch(EMailTextBox.Text) || EMailTextBox.Text.Length > 50)
                {
                    _eMailValid = false;
                    EMailTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _eMailValid = true;
                    EMailTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void UserNameTextBox_TextChanged(object sender, EventArgs e)
            {
                if (string.IsNullOrEmpty(UserNameTextBox.Text))
                {
                    _userNameValid = true;
                    UserNameTextBox.BorderColour = Color.Gray;
                }
                else if (UserNameTextBox.Text.Length > 20)
                {
                    _userNameValid = false;
                    UserNameTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _userNameValid = true;
                    UserNameTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void BirthDateTextBox_TextChanged(object sender, EventArgs e)
            {
                DateTime dateTime;
                if (string.IsNullOrEmpty(BirthDateTextBox.Text))
                {
                    _birthDateValid = true;
                    BirthDateTextBox.BorderColour = Color.Gray;
                }
                else if (!DateTime.TryParse(BirthDateTextBox.Text, out dateTime) || BirthDateTextBox.Text.Length > 10)
                {
                    _birthDateValid = false;
                    BirthDateTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _birthDateValid = true;
                    BirthDateTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void QuestionTextBox_TextChanged(object sender, EventArgs e)
            {
                if (string.IsNullOrEmpty(QuestionTextBox.Text))
                {
                    _questionValid = true;
                    QuestionTextBox.BorderColour = Color.Gray;
                }
                else if (QuestionTextBox.Text.Length > 30)
                {
                    _questionValid = false;
                    QuestionTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _questionValid = true;
                    QuestionTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void AnswerTextBox_TextChanged(object sender, EventArgs e)
            {
                if (string.IsNullOrEmpty(AnswerTextBox.Text))
                {
                    _answerValid = true;
                    AnswerTextBox.BorderColour = Color.Gray;
                }
                else if (AnswerTextBox.Text.Length > 30)
                {
                    _answerValid = false;
                    AnswerTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _answerValid = true;
                    AnswerTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }

            private void AccountIDTextBox_GotFocus(object sender, EventArgs e)
            {
                Description.Visible = true;
                Description.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.AccountIdDescription), Globals.MinAccountIDLength, Globals.MaxAccountIDLength);
            }
            private void PasswordTextBox_GotFocus(object sender, EventArgs e)
            {
                Description.Visible = true;
                Description.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.PasswordDescription), Globals.MinPasswordLength, Globals.MaxPasswordLength);
            }
            private void EMailTextBox_GotFocus(object sender, EventArgs e)
            {
                Description.Visible = true;
                Description.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.EmailAddressDescription);
            }
            private void UserNameTextBox_GotFocus(object sender, EventArgs e)
            {
                Description.Visible = true;
                Description.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.UserNameDescription);
            }
            private void BirthDateTextBox_GotFocus(object sender, EventArgs e)
            {
                Description.Visible = true;
                Description.Text = GameLanguage.ClientTextMap.GetLocalization((ClientTextKeys.BirthDateDescription),
                                  Thread.CurrentThread.CurrentCulture.DateTimeFormat.ShortDatePattern.ToUpper());
            }
            private void QuestionTextBox_GotFocus(object sender, EventArgs e)
            {
                Description.Visible = true;
                Description.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretQuestionDescription);
            }
            private void AnswerTextBox_GotFocus(object sender, EventArgs e)
            {
                Description.Visible = true;
                Description.Text = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.SecretAnswerDescription);
            }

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
                        BirthDate = !string.IsNullOrEmpty(BirthDateTextBox.Text)
                                        ? DateTime.Parse(BirthDateTextBox.Text)
                                        : DateTime.MinValue,
                        UserName = UserNameTextBox.Text,
                        SecretQuestion = QuestionTextBox.Text,
                        SecretAnswer = AnswerTextBox.Text,
                    });
            }
            
            public override void Show()
            {
                if (Visible) return;
                Visible = true;
                AccountIDTextBox.SetFocus();
            }

            #region Disposable
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    OKButton = null;
                    CancelButton = null;

                    AccountIDTextBox = null;
                    Password1TextBox = null;
                    Password2TextBox = null;
                    EMailTextBox = null;
                    UserNameTextBox = null;
                    BirthDateTextBox = null;
                    QuestionTextBox = null;
                    AnswerTextBox = null;

                    Description = null;

                }

                base.Dispose(disposing);
            }
            #endregion
        }

        public sealed class ChangePasswordDialog : MirImageControl
        {
            public readonly MirButton OKButton,
                                      CancelButton;

            public readonly MirTextBox AccountIDTextBox,
                                       CurrentPasswordTextBox,
                                       NewPassword1TextBox,
                                       NewPassword2TextBox;

            private bool _accountIDValid,
                         _currentPasswordValid,
                         _newPassword1Valid,
                         _newPassword2Valid;
            
            public ChangePasswordDialog()
            {
                const int w = 408, h = 256;
                var layout = UiKitSkin.ApplyWindow(this, w, h, UiKitSkin.L("修改账号密码", "Change Password"), out _, WindowFooterStyle.HeavyBar, showWatermark: true, showHeader: true);
                Location = new Point((Settings.ScreenWidth - w) / 2, (Settings.ScreenHeight - h) / 2);
                var c = layout.Content;
                var f = layout.Footer;
                UiKitSkin.CreateCloseButton(this, w, Dispose);

                var form = new MirInsetBox { Parent = this, Location = new Point(c.X + 8, c.Y + 6), Size = new Size(c.Width - 16, c.Height - 12), NotControl = true };
                MirTextBox MakeRow(int rowIdx, string zh, string en, int maxLen, bool pw = false)
                {
                    int ry = 14 + rowIdx * 38;
                    _ = new MirLabel
                    {
                        Parent = form, AutoSize = false, Location = new Point(10, ry + 2), Size = new Size(96, 22),
                        DrawFormat = TextFormatFlags.Right | TextFormatFlags.VerticalCenter,
                        ForeColour = UiKitSkin.WarmBodyColour, OutLine = true, NotControl = true,
                        Text = UiKitSkin.L(zh, en),
                    };
                    return UiKitSkin.CreateInputBox(form, new Point(114, ry), new Size(form.Size.Width - 130, 26), out _, maxLength: maxLen, password: pw);
                }

                AccountIDTextBox = MakeRow(0, "登录账号", "Account ID", Globals.MaxAccountIDLength);
                AccountIDTextBox.SetFocus();
                AccountIDTextBox.TextBox.TextChanged += AccountIDTextBox_TextChanged;

                CurrentPasswordTextBox = MakeRow(1, "当前密码", "Current PW", Globals.MaxPasswordLength, pw: true);
                CurrentPasswordTextBox.TextBox.TextChanged += CurrentPasswordTextBox_TextChanged;

                NewPassword1TextBox = MakeRow(2, "新的密码", "New PW", Globals.MaxPasswordLength, pw: true);
                NewPassword1TextBox.TextBox.TextChanged += NewPassword1TextBox_TextChanged;

                NewPassword2TextBox = MakeRow(3, "确认密码", "Confirm PW", Globals.MaxPasswordLength, pw: true);
                NewPassword2TextBox.TextBox.TextChanged += NewPassword2TextBox_TextChanged;

                OKButton = UiKitSkin.CreateButton(this, new Point(w / 2 - 104, f.Y + 1), new Size(96, 22), UiKitSkin.L("确认修改", "Confirm"), MirButtonVariant.Accent, ChangePassword);
                OKButton.Enabled = false;
                CancelButton = UiKitSkin.CreateButton(this, new Point(w / 2 + 8, f.Y + 1), new Size(96, 22), UiKitSkin.L("取 消", "Cancel"), MirButtonVariant.Standard, Dispose);
            }

            void RefreshConfirmButton()
            {
                OKButton.Enabled = _accountIDValid && _currentPasswordValid && _newPassword1Valid && _newPassword2Valid;
            }

            private void AccountIDTextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinAccountIDLength + "," + Globals.MaxAccountIDLength + "}$");

                if (string.IsNullOrEmpty(AccountIDTextBox.Text) || !reg.IsMatch(AccountIDTextBox.Text))
                {
                    _accountIDValid = false;
                    AccountIDTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _accountIDValid = true;
                    AccountIDTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void CurrentPasswordTextBox_TextChanged(object sender, EventArgs e)
            {
              Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");

                if (string.IsNullOrEmpty(CurrentPasswordTextBox.Text) || !reg.IsMatch(CurrentPasswordTextBox.Text))
                {
                    _currentPasswordValid = false;
                    CurrentPasswordTextBox.BorderColour = Color.Red;
                }
                else
                {
                    _currentPasswordValid = true;
                    CurrentPasswordTextBox.BorderColour = Color.Green;
                }
                RefreshConfirmButton();
            }
            private void NewPassword1TextBox_TextChanged(object sender, EventArgs e)
            {
                Regex reg = new Regex(@"^[A-Za-z0-9]{" + Globals.MinPasswordLength + "," + Globals.MaxPasswordLength + "}$");

                if (string.IsNullOrEmpty(NewPassword1TextBox.Text) || !reg.IsMatch(NewPassword1TextBox.Text))
                {
                    _newPassword1Valid = false;
                    NewPassword1TextBox.BorderColour = Color.Red;
                }
                else
                {
                    _newPassword1Valid = true;
                    NewPassword1TextBox.BorderColour = Color.Green;
                }
                NewPassword2TextBox_TextChanged(sender, e);
            }
            private void NewPassword2TextBox_TextChanged(object sender, EventArgs e)
            {
                if (NewPassword1TextBox.Text == NewPassword2TextBox.Text)
                {
                    _newPassword2Valid = _newPassword1Valid;
                    NewPassword2TextBox.BorderColour = NewPassword1TextBox.BorderColour;
                }
                else
                {
                    _newPassword2Valid = false;
                    NewPassword2TextBox.BorderColour = Color.Red;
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
                if (Visible) return;
                Visible = true;
                AccountIDTextBox.SetFocus();
            }
        }

        #region Disposable
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _background = null;
                Version = null;

                _login = null;
                _account = null;
                _password = null;

                _connectBox = null;
            }

            base.Dispose(disposing);
        }
        #endregion
    }
}
