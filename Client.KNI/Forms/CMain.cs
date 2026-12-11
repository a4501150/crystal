using System.Diagnostics;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirNetwork;
using Client.MirScenes;
using Client.MirSounds;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using Keys = System.Windows.Forms.Keys;
using Point = System.Drawing.Point;
using Color = System.Drawing.Color;
using XnaKeys = Microsoft.Xna.Framework.Input.Keys;

namespace Client
{
    // KNI host replacing the old SlimDX RenderForm. Keeps the entire legacy
    // static surface (Time/MPoint/InputKeys/...) and the form-like members the
    // ported controls reach for, translating XNA input into the synthesized
    // WinForms-style events the scene graph consumes.
    public class CMain : Game
    {
        GraphicsDeviceManager _graphics;

        #region Legacy static surface
        public static MirControl DebugBaseLabel, HintBaseLabel;
        public static MirLabel DebugTextLabel, HintTextLabel, ScreenshotTextLabel;
        public static System.Drawing.Graphics Graphics;
        public static Point MPoint;
        public static Point UiMPoint => ToUiPoint(MPoint);

        public static Point ToUiPoint(Point screenPoint)
        {
            float s = Settings.ActiveUiScale;
            if (MathF.Abs(s - 1f) <= 0.001f) return screenPoint;
            return new Point((int)MathF.Round(screenPoint.X / s), (int)MathF.Round(screenPoint.Y / s));
        }

        public static MouseEventArgs ToUiMouseEvent(MouseEventArgs e)
        {
            if (e == null) return null;
            float s = Settings.ActiveUiScale;
            if (MathF.Abs(s - 1f) <= 0.001f) return e;
            return new MouseEventArgs(e.Button, e.Clicks,
                (int)MathF.Round(e.X / s), (int)MathF.Round(e.Y / s), e.Delta);
        }

        public readonly static Stopwatch Timer = Stopwatch.StartNew();
        public readonly static DateTime StartTime = DateTime.UtcNow;
        public static long Time;
        public static DateTime Now { get { return StartTime.AddMilliseconds(Time); } }
        public static readonly Random Random = new Random();

        public static string DebugText = "";

        private static long _fpsTime;
        private static int _fps;
        private static long _cleanTime;
        private static long _drawTime;
        public static int FPS;
        public static int DPS;
        public static int DPSCounter;

        public static long PingTime;
        public static long NextPing = 10000;

        public static bool Shift, Alt, Ctrl, Tilde, SpellTargetLock;
        public static double BytesSent, BytesReceived;

        public static KeyBindSettings InputKeys = new KeyBindSettings();

        public static Cursor[] Cursors = new Cursor[8];
        public static MouseCursor CurrentCursor = MouseCursor.None;
        #endregion

        #region Form-compat instance surface
        public ControlCollection Controls { get; } = new ControlCollection();

        private object _activeControl;
        public object ActiveControl
        {
            get { return _activeControl; }
            set { SetActiveControl(value); }
        }

        public new Cursor Cursor { get; set; }
        public new string Text { get; set; } = "";
        #endregion

        #region Input state
        static readonly Dictionary<XnaKeys, Keys> KeyMap = BuildKeyMap();
        XnaKeys[] _pressedKeys = Array.Empty<XnaKeys>();
        ButtonState _left, _right, _middle;
        int _lastScroll;
        Point _lastMouse;
        bool _wasActive = true;
        static bool _capsToggled;
        bool _retinaEnabled;
        bool _retinaContextUpdated;
        #endregion

        public CMain()
        {
            _graphics = new GraphicsDeviceManager(this)
            {
                GraphicsProfile = Microsoft.Xna.Framework.Graphics.GraphicsProfile.HiDef,
                PreferredBackBufferWidth = Settings.ScreenWidth,
                PreferredBackBufferHeight = Settings.ScreenHeight,
                IsFullScreen = Settings.FullScreen,
                HardwareModeSwitch = false,
            };

            IsMouseVisible = true;
            IsFixedTimeStep = false;

            Exiting += (sender, args) => OnHostExiting();

            Window.Title = GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GameName);
            Text = Window.Title;

            Graphics = new System.Drawing.Graphics(1, 1);

            for (int i = 0; i < Cursors.Length; i++)
                Cursors[i] = new Cursor();
            Cursor = Cursors[(int)MouseCursor.Default];
        }

        protected override void Initialize()
        {
            base.Initialize();

            Window.IsBorderless = Settings.Borderless;

            float detectedDpi = 1f;
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX))
            {
                try
                {
                    // Window.Handle is the SDL_Window*, not the NSWindow
                    var info = SdlNative.GetWindowWMInfo(Window.Handle);
                    if (info.CocoaWindow != IntPtr.Zero)
                    {
                        IntPtr contentView = ObjC.MsgSendPtr(info.CocoaWindow, ObjC.sel_getUid("contentView"));
                        if (Environment.GetEnvironmentVariable("CRYSTAL_LAYER_BACK") == "1")
                        {
                            ObjC.MsgSendBool(contentView, ObjC.sel_getUid("setWantsLayer:"), true);
                            Console.WriteLine("[CMain] contentView layer-backed (macOS flicker fix)");
                        }

                        // Enable native macOS Retina 2x OpenGL backing surface while preserving
                        // 1x logical window bounds & mouse coordinates.
                        if (Environment.GetEnvironmentVariable("CRYSTAL_RETINA") != "0")
                        {
                            double backingScale = ObjC.GetBackingScaleFactor(info.CocoaWindow);
                            if (backingScale > 1.05 && backingScale <= 4.0)
                            {
                                ObjC.MsgSendBool(contentView, ObjC.sel_getUid("setWantsBestResolutionOpenGLSurface:"), true);
                                UpdateMacOpenGlContext();
                                detectedDpi = (float)backingScale;
                                _retinaEnabled = true;
                            }
                        }
                    }
                    else
                    {
                        Console.WriteLine("[CMain] no cocoa window from SDL_GetWindowWMInfo");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[CMain] macOS Retina/Cocoa init failed: " + ex.Message);
                }
            }

            DXManager.Create(GraphicsDevice);
            if (detectedDpi > 1.01f)
                DXManager.SetDpiScale(detectedDpi);
            SoundManager.Create();

            // Native SDL2 text input for macOS Chinese Pinyin IME + full Unicode support.
            Window.TextInput += OnWindowTextInput;
            try { SdlNative.SDL_StopTextInput(); } catch { }

            Console.WriteLine(
                $"[CMain] window {Window.ClientBounds.Width}x{Window.ClientBounds.Height}" +
                $" dpiScale={DXManager.DpiScale:0.00}x backbuffer={GraphicsDevice.PresentationParameters.BackBufferWidth}x{GraphicsDevice.PresentationParameters.BackBufferHeight}" +
                $" borderless={Window.IsBorderless} fullscreen={_graphics.IsFullScreen}" +
                $" settings(FullScreen={Settings.FullScreen}, Borderless={Settings.Borderless}," +
                $" Screen={Settings.ScreenWidth}x{Settings.ScreenHeight})");
        }

        private static void UpdateMacOpenGlContext()
        {
            try
            {
                IntPtr glCtxClass = ObjC.objc_getClass("NSOpenGLContext");
                if (glCtxClass == IntPtr.Zero) return;
                IntPtr curCtx = ObjC.MsgSendPtr(glCtxClass, ObjC.sel_getUid("currentContext"));
                if (curCtx != IntPtr.Zero)
                    ObjC.MsgSendVoid(curCtx, ObjC.sel_getUid("update"));
            }
            catch { }
        }

        #region Form-compat behaviour
        void SetActiveControl(object value)
        {
            if (ReferenceEquals(_activeControl, value)) return;

            if (_activeControl is System.Windows.Forms.TextBox losing)
                losing.Unfocus();

            _activeControl = value;

            // Enable macOS IME only while a text field is focused so gameplay hotkeys stay crisp.
            if (_graphics != null)
            {
                try
                {
                    if (_activeControl is System.Windows.Forms.TextBox tb && !tb.IsDisposed)
                    {
                        if (tb.Tag is MirTextBox mtb)
                            UpdateTextInputRect(mtb);
                        SdlNative.SDL_StartTextInput();
                    }
                    else
                    {
                        SdlNative.SDL_StopTextInput();
                    }
                }
                catch { }
            }
        }

        public static void UpdateTextInputRect(MirTextBox mtb)
        {
            if (mtb == null || mtb.IsDisposed || mtb.TextBox == null || !mtb.TextBox.Focused) return;
            if (Program.Form?._graphics == null) return;
            try
            {
                var loc = mtb.DisplayLocation;
                var caret = mtb.GetCaretScreenOffset();
                float s = Settings.ActiveUiScale;
                var rect = new SdlNative.SDL_Rect
                {
                    X = (int)MathF.Round((loc.X + Math.Max(0, caret.X)) * s),
                    Y = (int)MathF.Round((loc.Y + Math.Max(0, caret.Y)) * s),
                    W = Math.Max(1, (int)MathF.Round((mtb.Size.Width - Math.Max(0, caret.X)) * s)),
                    H = Math.Max(1, (int)MathF.Round(mtb.Size.Height * s)),
                };
                SdlNative.SDL_SetTextInputRect(ref rect);
            }
            catch { }
        }

        public void Close()
        {
            Exit();
        }

        public new void Focus()
        {
            ActiveControl = this;
        }

        public void CenterToScreen() { }
        #endregion

        void OnHostExiting()
        {
            Settings.Save();

            DXManager.Dispose();
            SoundManager.Dispose();
        }

        #region Main loop
        protected override void Update(GameTime gameTime)
        {
            Time = Timer.ElapsedMilliseconds;

            PumpInput();

            try
            {
                UpdateEnviroment();
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            if (!IsDrawTime())
                return;

            if (_retinaEnabled && !_retinaContextUpdated)
            {
                _retinaContextUpdated = true;
                UpdateMacOpenGlContext();
                DXManager.SyncMainViewport();
            }

            RenderEnvironment();
            UpdateFrameTime();

            base.Draw(gameTime);
        }

#if DEBUG
        private static Microsoft.Xna.Framework.Color[] _purpleScanBuf;
        private static long _purpleScanFrame;
        private static byte[] _purpleScanPrev;
        private static long _purpleScanHits;
        private static long _purpleDumps;

        // CRYSTAL_PURPLE_SCAN=1: read the back buffer right after the swap and
        // flag any frame that (a) has purple-hue pixels or (b) differs wildly
        // from the previous frame — catches garbage of any colour/tint. The
        // compositor never shows the hover flash, so this detects it inside
        // the GL swapchain instead.
        private static void PurpleScan()
        {
            if (Environment.GetEnvironmentVariable("CRYSTAL_PURPLE_SCAN") != "1") return;
            try
            {
                var device = DXManager.GraphicsDevice;
                int w = device.PresentationParameters.BackBufferWidth;
                int h = device.PresentationParameters.BackBufferHeight;
                if (_purpleScanBuf == null || _purpleScanBuf.Length != w * h)
                {
                    _purpleScanBuf = new Microsoft.Xna.Framework.Color[w * h];
                    _purpleScanPrev = new byte[w * h * 4];
                }
                device.GetBackBufferData(_purpleScanBuf);
                long r = 0, g = 0, b = 0; int purple = 0, diff = 0, n = w * h;
                int si = 0;
                for (int i = 0; i < n; i++)
                {
                    var c = _purpleScanBuf[i];
                    r += c.R; g += c.G; b += c.B;
                    if (c.R - c.G > 25 && c.B - c.G > 25) purple++;
                    // sample every 4th pixel for the inter-frame diff
                    if ((i & 3) == 0)
                    {
                        diff += Math.Abs(c.R - _purpleScanPrev[si]) + Math.Abs(c.G - _purpleScanPrev[si + 1]) + Math.Abs(c.B - _purpleScanPrev[si + 2]);
                        _purpleScanPrev[si] = c.R; _purpleScanPrev[si + 1] = c.G; _purpleScanPrev[si + 2] = c.B;
                        si += 4;
                    }
                }
                _purpleScanFrame++;
                int samples = n / 4;
                int meanDiff = diff / samples;
                if (purple > n / 200 || meanDiff > 60)
                {
                    _purpleScanHits++;
                    Console.WriteLine($"[PurpleScan] HIT #{_purpleScanHits} frame {_purpleScanFrame} time={CMain.Time} purple={purple * 100 / n}% diff={meanDiff} mean={r / n},{g / n},{b / n} over={MirControl.MouseControl?.GetType().Name ?? "none"} ctrl={MirControl.ActiveControl?.GetType().Name ?? "none"}");
                    // dump the first few SOLID-PURPLE frames for inspection
                    if (purple > n / 2 && _purpleDumps < 3)
                    {
                        _purpleDumps++;
                        var bytes = new byte[n * 4];
                        for (int i = 0; i < n; i++)
                        {
                            bytes[i * 4] = _purpleScanBuf[i].R;
                            bytes[i * 4 + 1] = _purpleScanBuf[i].G;
                            bytes[i * 4 + 2] = _purpleScanBuf[i].B;
                            bytes[i * 4 + 3] = _purpleScanBuf[i].A;
                        }
                        File.WriteAllBytes($"/tmp/purple_frame_{_purpleScanHits}.raw", bytes);
                    }
                }
                if (_purpleScanFrame % 600 == 0)
                    Console.WriteLine($"[PurpleScan] ok frame {_purpleScanFrame} hits={_purpleScanHits} mean={r / n},{g / n},{b / n}");
            }
            catch (Exception ex)
            {
                Console.WriteLine("[PurpleScan] error " + ex.Message);
            }
        }

        protected override void EndDraw()
        {
            base.EndDraw();
#if DEBUG
            // read immediately after the swap: the back buffer is now the
            // just-presented frame — a fresh undefined swapchain buffer would
            // show up here as purple garbage before the defensive clear
            PurpleScan();
#endif
            // a present that skipped drawing would show an undefined swapchain
            // buffer; leaving the freshly-flipped back buffer cleared makes
            // that impossible regardless of root cause
            try { DXManager.GraphicsDevice.Clear(Microsoft.Xna.Framework.Color.Black); } catch { }
        }
#endif

        private static void UpdateFrameTime()
        {
            if (Time >= _fpsTime)
            {
                _fpsTime = Time + 1000;
                FPS = _fps;
                _fps = 0;

                DPS = DPSCounter;
                DPSCounter = 0;
            }
            else
                _fps++;
        }

        private static bool IsDrawTime()
        {
            // FPSCap=False means draw every tick. Skipping a draw is not
            // harmless: the platform still presents on skipped ticks, and GL
            // leaves the back buffer undefined after a swap (macOS shows
            // garbage frames — the "purple flash").
            if (!Settings.FPSCap)
                return true;

            int targetUpdates = 1000 / Math.Max(1, Settings.MaxFPS);

            if (Time >= _drawTime)
            {
                _drawTime = Time + targetUpdates;
                return true;
            }
            return false;
        }

        private static void UpdateEnviroment()
        {
            if (Time >= _cleanTime)
            {
                _cleanTime = Time + 1000;

                DXManager.Clean(); // Clean once a second.
            }

            Network.Process();

#if DEBUG
            long debugDeadline = Timer.ElapsedMilliseconds + 25;
            while (Client.Debug.DebugServer.TickQueue.TryDequeue(out var debugAction))
            {
                try { debugAction(); }
                catch (Exception ex) { Console.WriteLine("[DebugBridge] tick error: " + ex.Message); }
                Time = Timer.ElapsedMilliseconds;
                Network.Process();
                if (Time >= debugDeadline) break;
            }
#endif

            if (MirScene.ActiveScene != null)
            {
#if DEBUG
                Client.Debug.UiLayout.Tick(MirScene.ActiveScene);
#endif
                MirScene.ActiveScene.Process();
            }

            MirTextBox.TickActiveCaretBlink();

            for (int i = 0; i < MirAnimatedControl.Animations.Count; i++)
                MirAnimatedControl.Animations[i].UpdateOffSet();

            for (int i = 0; i < MirAnimatedButton.Animations.Count; i++)
                MirAnimatedButton.Animations[i].UpdateOffSet();

            SoundManager.ProcessDelayedSounds();

            CreateHintLabel();

            if (Settings.DebugMode)
            {
                CreateDebugLabel();
            }
        }

        private static void RenderEnvironment()
        {
            try
            {
                DXManager.BeginFrame();

                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.Draw();

                DXManager.EndFrame();
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());

                DXManager.AttemptRecovery();
            }
        }
        #endregion

        #region Input pump
        static Dictionary<XnaKeys, Keys> BuildKeyMap()
        {
            var map = new Dictionary<XnaKeys, Keys>();

            foreach (XnaKeys key in Enum.GetValues(typeof(XnaKeys)))
            {
                string name = Enum.GetName(typeof(XnaKeys), key);

                if (Enum.TryParse(name, true, out Keys winKey))
                    map[key] = winKey;
            }

            return map;
        }

        static Keys ToWinForms(XnaKeys key)
        {
            return KeyMap.TryGetValue(key, out Keys winKey) ? winKey : Keys.None;
        }

        void PumpInput()
        {
            // window deactivated: drop held modifiers, matching the old form
            if (!IsActive && _wasActive)
            {
                MapControl.MapButtons = MouseButtons.None;
                Shift = false;
                Alt = false;
                Ctrl = false;
                Tilde = false;
                SpellTargetLock = false;
            }
            _wasActive = IsActive;

            PumpMouse();
            PumpKeyboard();
        }

        void PumpMouse()
        {
            MouseState state = Mouse.GetState();

            MPoint = new Point(state.X, state.Y);

            if (state.X != _lastMouse.X || state.Y != _lastMouse.Y)
            {
                _lastMouse = MPoint;
                CMain_MouseMove(this, new MouseEventArgs(MouseButtons.None, 0, state.X, state.Y, 0));
            }

            int delta = state.ScrollWheelValue - _lastScroll;
            if (delta != 0)
            {
                _lastScroll = state.ScrollWheelValue;
                CMain_MouseWheel(this, new MouseEventArgs(MouseButtons.None, 0, state.X, state.Y, delta));
            }

            if (state.LeftButton == ButtonState.Pressed && _left == ButtonState.Released)
            {
                CMain_MouseDown(this, new MouseEventArgs(MouseButtons.Left, 1, state.X, state.Y, 0));
            }
            if (state.LeftButton == ButtonState.Released && _left == ButtonState.Pressed)
            {
                // WinForms fired MouseClick before MouseUp (same WM_LBUTTONUP);
                // MouseUp deactivates ActiveControl, which the click routing needs
                CMain_MouseClick(this, new MouseEventArgs(MouseButtons.Left, 1, state.X, state.Y, 0));
                CMain_MouseUp(this, new MouseEventArgs(MouseButtons.Left, 1, state.X, state.Y, 0));
            }

            if (state.RightButton == ButtonState.Pressed && _right == ButtonState.Released)
                CMain_MouseDown(this, new MouseEventArgs(MouseButtons.Right, 1, state.X, state.Y, 0));
            if (state.RightButton == ButtonState.Released && _right == ButtonState.Pressed)
            {
                CMain_MouseClick(this, new MouseEventArgs(MouseButtons.Right, 1, state.X, state.Y, 0));
                CMain_MouseUp(this, new MouseEventArgs(MouseButtons.Right, 1, state.X, state.Y, 0));
            }

            if (state.MiddleButton == ButtonState.Pressed && _middle == ButtonState.Released)
                CMain_MouseDown(this, new MouseEventArgs(MouseButtons.Middle, 1, state.X, state.Y, 0));
            if (state.MiddleButton == ButtonState.Released && _middle == ButtonState.Pressed)
            {
                CMain_MouseClick(this, new MouseEventArgs(MouseButtons.Middle, 1, state.X, state.Y, 0));
                CMain_MouseUp(this, new MouseEventArgs(MouseButtons.Middle, 1, state.X, state.Y, 0));
            }

            _left = state.LeftButton;
            _right = state.RightButton;
            _middle = state.MiddleButton;
        }

        void PumpKeyboard()
        {
            KeyboardState state = Keyboard.GetState();
            XnaKeys[] current = state.GetPressedKeys();

            foreach (XnaKeys key in current)
            {
                if (Array.IndexOf(_pressedKeys, key) >= 0)
                    continue;

                Keys winKey = ToWinForms(key);

                if (winKey == Keys.CapsLock)
                    _capsToggled = !_capsToggled;

                Keys keyData = winKey
                    | (state.IsKeyDown(XnaKeys.LeftShift) || state.IsKeyDown(XnaKeys.RightShift) ? Keys.Shift : 0)
                    | (state.IsKeyDown(XnaKeys.LeftControl) || state.IsKeyDown(XnaKeys.RightControl) ? Keys.Control : 0)
                    | (state.IsKeyDown(XnaKeys.LeftAlt) || state.IsKeyDown(XnaKeys.RightAlt) ? Keys.Alt : 0);

                OnHostKeyDown(keyData);
            }

            foreach (XnaKeys key in _pressedKeys)
            {
                if (Array.IndexOf(current, key) >= 0)
                    continue;

                Keys winKey = ToWinForms(key);
                Keys keyData = winKey
                    | (state.IsKeyDown(XnaKeys.LeftShift) || state.IsKeyDown(XnaKeys.RightShift) ? Keys.Shift : 0)
                    | (state.IsKeyDown(XnaKeys.LeftControl) || state.IsKeyDown(XnaKeys.RightControl) ? Keys.Control : 0)
                    | (state.IsKeyDown(XnaKeys.LeftAlt) || state.IsKeyDown(XnaKeys.RightAlt) ? Keys.Alt : 0);

                OnHostKeyUp(keyData);
            }

            _pressedKeys = current;
        }

        void OnWindowTextInput(object sender, TextInputEventArgs e)
        {
            if (char.IsControl(e.Character))
                return;

            if (ActiveControl is System.Windows.Forms.TextBox textBox &&
                !textBox.IsDisposed && textBox.Visible)
            {
                textBox.ProcessTextInput(e.Character);
            }
        }

        void OnHostKeyDown(Keys keyData)
        {
            // focused software text box consumes control strokes here; printable ASCII
            // and macOS Chinese Pinyin IME characters arrive via Window.TextInput.
            if (ActiveControl is System.Windows.Forms.TextBox textBox &&
                !textBox.IsDisposed && textBox.Visible)
            {
                Keys keyCode = keyData & Keys.KeyCode;
                char controlChar = keyCode switch
                {
                    Keys.Enter => '\r',
                    Keys.Escape => '\x1b',
                    Keys.Back => '\b',
                    Keys.Tab => '\t',
                    _ => '\0',
                };
                textBox.ProcessKey(keyData, controlChar);
                UpdateModifiersFromKey(keyData);
                return;
            }

            CMain_KeyDown(this, new KeyEventArgs(keyData));

            // text-input char for scene key-press handling
            char? c = CharFromKey(keyData, Shift || _capsToggled, Ctrl, Alt);
            if (c != null)
                CMain_KeyPress(this, new KeyPressEventArgs(c.Value));
        }

        void OnHostKeyUp(Keys keyData)
        {
            if (ActiveControl is System.Windows.Forms.TextBox textBox &&
                !textBox.IsDisposed && textBox.Visible)
            {
                textBox.ProcessKeyUp(keyData);
                return;
            }

            CMain_KeyUp(this, new KeyEventArgs(keyData));
        }

        void UpdateModifiersFromKey(Keys keyData)
        {
            Shift = (keyData & Keys.Shift) != 0;
            Alt = (keyData & Keys.Alt) != 0;
            Ctrl = (keyData & Keys.Control) != 0;
        }

        // US-layout character generation for KeyPress synthesis
        static char? CharFromKey(Keys keyData, bool upper, bool ctrl, bool alt)
        {
            if (ctrl || alt) return null;

            Keys keyCode = keyData & Keys.KeyCode;

            int code = (int)keyCode;
            if (code >= 'A' && code <= 'Z')
                return (char)(upper ? code : code + 32);

            if (code >= '0' && code <= '9')
                return upper ? ")!@#$%^&*("[code - '0'] : (char)code;

            switch (keyCode)
            {
                case Keys.Space: return ' ';
                case Keys.Enter: return '\r';
                case Keys.Escape: return '\x1b';
                case Keys.Back: return '\b';
                case Keys.Tab: return '\t';
                case Keys.OemMinus: return upper ? '_' : '-';
                case Keys.Oemplus: return upper ? '+' : '=';
                case Keys.Oemcomma: return upper ? '<' : ',';
                case Keys.OemPeriod: return upper ? '>' : '.';
                case Keys.OemQuestion: return upper ? '?' : '/';
                case Keys.OemSemicolon: return upper ? ':' : ';';
                case Keys.OemQuotes: return upper ? '"' : '\'';
                case Keys.Oemtilde: return upper ? '~' : '`';
                case Keys.OemOpenBrackets: return upper ? '{' : '[';
                case Keys.OemCloseBrackets: return upper ? '}' : ']';
                case Keys.OemPipe: return upper ? '|' : '\\';
                case Keys.NumPad0: return '0';
                case Keys.NumPad1: return '1';
                case Keys.NumPad2: return '2';
                case Keys.NumPad3: return '3';
                case Keys.NumPad4: return '4';
                case Keys.NumPad5: return '5';
                case Keys.NumPad6: return '6';
                case Keys.NumPad7: return '7';
                case Keys.NumPad8: return '8';
                case Keys.NumPad9: return '9';
                default: return null;
            }
        }

        public static bool IsKeyLocked(Keys key)
        {
            if (key == Keys.CapsLock)
                return _capsToggled;
            return false;
        }
        #endregion

        #region Legacy event handlers
        public static void CMain_KeyDown(object sender, KeyEventArgs e)
        {
            Shift = e.Shift;
            Alt = e.Alt;
            Ctrl = e.Control;

            if (!String.IsNullOrEmpty(InputKeys.GetKey(KeybindOptions.TargetSpellLockOn)))
            {
                SpellTargetLock = e.KeyCode == (Keys)Enum.Parse(typeof(Keys), InputKeys.GetKey(KeybindOptions.TargetSpellLockOn), true);
            }
            else
            {
                SpellTargetLock = false;
            }


            if (e.KeyCode == Keys.Oem8)
                CMain.Tilde = true;

            try
            {
                if (e.Alt && e.KeyCode == Keys.Enter)
                {
                    ToggleFullScreen();
                    return;
                }

                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnKeyDown(e);

            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        public static void CMain_MouseMove(object sender, MouseEventArgs e)
        {
            MPoint = new Point(e.X, e.Y);

            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnMouseMove(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        public static void CMain_KeyUp(object sender, KeyEventArgs e)
        {
            Shift = e.Shift;
            Alt = e.Alt;
            Ctrl = e.Control;

            if (!String.IsNullOrEmpty(InputKeys.GetKey(KeybindOptions.TargetSpellLockOn)))
            {
                SpellTargetLock = e.KeyCode == (Keys)Enum.Parse(typeof(Keys), InputKeys.GetKey(KeybindOptions.TargetSpellLockOn), true);
            }
            else
            {
                SpellTargetLock = false;
            }

            if (e.KeyCode == Keys.Oem8)
                CMain.Tilde = false;

            foreach (KeyBind KeyCheck in CMain.InputKeys.Keylist)
            {
                if (KeyCheck.function != KeybindOptions.Screenshot) continue;
                if (KeyCheck.Key != e.KeyCode)
                    continue;
                if ((KeyCheck.RequireAlt != 2) && (KeyCheck.RequireAlt != (Alt ? 1 : 0)))
                    continue;
                if ((KeyCheck.RequireShift != 2) && (KeyCheck.RequireShift != (Shift ? 1 : 0)))
                    continue;
                if ((KeyCheck.RequireCtrl != 2) && (KeyCheck.RequireCtrl != (Ctrl ? 1 : 0)))
                    continue;
                if ((KeyCheck.RequireTilde != 2) && (KeyCheck.RequireTilde != (Tilde ? 1 : 0)))
                    continue;
                Program.Form.CreateScreenShot();
                break;

            }
            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnKeyUp(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        public static void CMain_KeyPress(object sender, KeyPressEventArgs e)
        {
            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnKeyPress(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        public static void CMain_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnMouseClick(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        public static void CMain_MouseUp(object sender, MouseEventArgs e)
        {
            MapControl.MapButtons &= ~e.Button;
            if (e.Button != MouseButtons.Right || !Settings.NewMove)
                GameScene.CanRun = false;

            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnMouseUp(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        private static bool IsVirtualKeypadControl(MirControl control)
        {
            for (var p = control; p != null; p = p.Parent)
                if (p is MirScenes.LoginScene.InputKeyDialog)
                    return true;
            return false;
        }

        public static void CMain_MouseDown(object sender, MouseEventArgs e)
        {
            if (Program.Form.ActiveControl is System.Windows.Forms.TextBox activeTextBox)
            {
                MirTextBox textBox = activeTextBox.Tag as MirTextBox;
                bool keepFocus = MirControl.MouseControl != null &&
                    (MirControl.MouseControl == textBox ||
                     (textBox?.Parent is MirUi.MirSkinInput skinInput && MirControl.MouseControl == skinInput) ||
                     IsVirtualKeypadControl(MirControl.MouseControl));

                if (textBox != null && textBox.CanLoseFocus && !keepFocus)
                    Program.Form.ActiveControl = null;
            }

            if (e.Button == MouseButtons.Right && (GameScene.SelectedCell != null || GameScene.PickedUpGold))
            {
                GameScene.SelectedCell = null;
                GameScene.PickedUpGold = false;
                return;
            }

            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnMouseDown(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        public static void CMain_MouseClick(object sender, MouseEventArgs e)
        {
            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnMouseClick(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }

        public static void CMain_MouseWheel(object sender, MouseEventArgs e)
        {
            try
            {
                if (MirScene.ActiveScene != null)
                    MirScene.ActiveScene.OnMouseWheel(e);
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }
        #endregion

        #region Debug / hint labels
        private static void CreateDebugLabel()
        {
            string text;

            if (MirControl.MouseControl != null)
            {
                text = string.Format("FPS: {0}", FPS);

                text += string.Format(", DPS: {0}", DPS);

                text += string.Format(", Time: {0:HH:mm:ss UTC}", Now);

                if (MirControl.MouseControl is MapControl)
                    text += string.Format(", Co Ords: {0}", MapControl.MapLocation);

                if (MirControl.MouseControl is MirImageControl)
                    text += string.Format(", Control: {0}", MirControl.MouseControl.GetType().Name);

                if (MirScene.ActiveScene is GameScene)
                    text += string.Format(", Objects: {0}", MapControl.Objects.Count);

                if (MirScene.ActiveScene is GameScene && !string.IsNullOrEmpty(DebugText))
                    text += string.Format(", Debug: {0}", DebugText);

                if (MirObjects.MapObject.MouseObject != null)
                {
                    text += string.Format(", Target: {0}", MirObjects.MapObject.MouseObject.Name);
                }
                else
                {
                    text += string.Format(", Target: none");
                }
            }
            else
            {
                text = string.Format("FPS: {0}", FPS);
            }

            text += string.Format(", Ping: {0}", PingTime);

            text += string.Format(", Sent: {0}, Received: {1}", Functions.ConvertByteSize(BytesSent), Functions.ConvertByteSize(BytesReceived));

            text += string.Format(", TLC: {0}", DXManager.TextureList.Count(x => x.TextureValid));
            text += string.Format(", CLC: {0}", DXManager.ControlList.Count(x => x.IsDisposed == false));

            if (Settings.FullScreen)
            {
                if (DebugBaseLabel == null || DebugBaseLabel.IsDisposed)
                {
                    DebugBaseLabel = new MirControl
                    {
                        BackColour = Color.FromArgb(50, 50, 50),
                        Border = true,
                        BorderColour = Color.Black,
                        DrawControlTexture = true,
                        Location = new Point(5, 5),
                        NotControl = true,
                        Opacity = 0.5F
                    };
                }

                if (DebugTextLabel == null || DebugTextLabel.IsDisposed)
                {
                    DebugTextLabel = new MirLabel
                    {
                        AutoSize = true,
                        BackColour = Color.Transparent,
                        ForeColour = Color.White,
                        Parent = DebugBaseLabel,
                    };

                    DebugTextLabel.SizeChanged += (o, e) => DebugBaseLabel.Size = DebugTextLabel.Size;
                }

                DebugTextLabel.Text = text;
            }
            else
            {
                if (DebugBaseLabel != null && DebugBaseLabel.IsDisposed == false)
                {
                    DebugBaseLabel.Dispose();
                    DebugBaseLabel = null;
                }
                if (DebugTextLabel != null && DebugTextLabel.IsDisposed == false)
                {
                    DebugTextLabel.Dispose();
                    DebugTextLabel = null;
                }

                Program.Form.Text = $"{GameLanguage.ClientTextMap.GetLocalization(ClientTextKeys.GameName)} - {text}";
            }
        }

        private static void CreateHintLabel()
        {
            if (HintBaseLabel == null || HintBaseLabel.IsDisposed)
            {
                HintBaseLabel = new Client.MirUi.MirUiKitTooltipBox
                {
                    Parent = MirScene.ActiveScene,
                    BoxOpacity = 0.96f,
                };
            }

            if (HintTextLabel == null || HintTextLabel.IsDisposed)
            {
                HintTextLabel = new MirLabel
                {
                    AutoSize = true,
                    BackColour = Color.Transparent,
                    ForeColour = Color.FromArgb(255, 232, 166),
                    Location = new Point(8, 6),
                    OutLine = true,
                    Parent = HintBaseLabel,
                };

                HintTextLabel.SizeChanged += (o, e) => HintBaseLabel.Size = new System.Drawing.Size(HintTextLabel.Size.Width + 16, HintTextLabel.Size.Height + 12);
            }

            if (MirControl.MouseControl == null || string.IsNullOrEmpty(MirControl.MouseControl.Hint))
            {
                HintBaseLabel.Visible = false;
                return;
            }

            HintBaseLabel.Visible = true;

            HintTextLabel.Text = MirControl.MouseControl.Hint;
            HintBaseLabel.Size = new System.Drawing.Size(HintTextLabel.Size.Width + 16, HintTextLabel.Size.Height + 12);

            Point point = UiMPoint.Add(-HintBaseLabel.Size.Width, 20);

            if (point.X + HintBaseLabel.Size.Width >= Settings.UiScreenWidth)
                point.X = Settings.UiScreenWidth - HintBaseLabel.Size.Width - 1;
            if (point.Y + HintBaseLabel.Size.Height >= Settings.UiScreenHeight)
                point.Y = Settings.UiScreenHeight - HintBaseLabel.Size.Height - 1;

            if (point.X < 0)
                point.X = 0;
            if (point.Y < 0)
                point.Y = 0;

            HintBaseLabel.Location = point;
        }
        #endregion

        #region Screen handling
        public static void ToggleFullScreen()
        {
            Settings.FullScreen = !Settings.FullScreen;

            Program.Form._graphics.ToggleFullScreen();

            DXManager.ResetDevice();

            if (MirScene.ActiveScene == GameScene.Scene)
            {
                GameScene.Scene.MapControl.FloorValid = false;
                GameScene.Scene.TextureValid = false;
            }
        }

        public static void SetResolution(int width, int height)
        {
            if (Settings.ScreenWidth == width && Settings.ScreenHeight == height) return;

            Settings.ScreenWidth = width;
            Settings.ScreenHeight = height;

            Program.Form._graphics.PreferredBackBufferWidth = width;
            Program.Form._graphics.PreferredBackBufferHeight = height;
            Program.Form._graphics.ApplyChanges();

            DXManager.ResetDevice();
        }

        public void CreateScreenShot()
        {
            try
            {
                int width = GraphicsDevice.PresentationParameters.BackBufferWidth;
                int height = GraphicsDevice.PresentationParameters.BackBufferHeight;

                var pixels = new Microsoft.Xna.Framework.Color[width * height];
                GraphicsDevice.GetBackBufferData(pixels);

                var bytes = new byte[width * height * 4];
                for (int i = 0; i < pixels.Length; i++)
                {
                    bytes[i * 4] = pixels[i].R;
                    bytes[i * 4 + 1] = pixels[i].G;
                    bytes[i * 4 + 2] = pixels[i].B;
                    bytes[i * 4 + 3] = pixels[i].A;
                }

                using var image = Image.LoadPixelData<Rgba32>(bytes, width, height);

                string text = string.Format("[{0} Server {1}] {2} {3:hh\\:mm\\:ss}",
                    Settings.P_ServerName.Length > 0 ? Settings.P_ServerName : "Crystal",
                    MapControl.User != null ? MapControl.User.Name : "",
                    Now.ToShortDateString(),
                    Now.TimeOfDay);

                FontFamily family = default;
                foreach (FontFamily f in SystemFonts.Families)
                    if (f.Name == "Arial") { family = f; break; }
                if (family.Name == null)
                {
                    foreach (FontFamily f in SystemFonts.Families)
                    {
                        family = f;
                        break;
                    }
                }

                if (family.Name != null)
                {
                    var font = family.CreateFont(16);
                    image.Mutate(ctx => ctx.DrawText(text, font, SixLabors.ImageSharp.Color.White,
                        new SixLabors.ImageSharp.PointF(width / 2f - text.Length * 4f, 10)));
                }

                string path = Path.Combine(AppContext.BaseDirectory, "Screenshots");
                if (!Directory.Exists(path))
                    Directory.CreateDirectory(path);

                int count = Directory.GetFiles(path, "*.png").Length;
                image.SaveAsPng(Path.Combine(path, string.Format("Image {0}.png", count)));
            }
            catch (Exception ex)
            {
                SaveError(ex.ToString());
            }
        }
        #endregion

        public static void SetMouseCursor(MouseCursor cursor)
        {
            if (!Settings.UseMouseCursors) return;

            if (CurrentCursor != cursor)
            {
                CurrentCursor = cursor;
                Program.Form.Cursor = Cursors[(byte)cursor];
            }
        }

        public static void SaveError(string ex)
        {
            try
            {
                Console.WriteLine("[Error] " + ex);
                if (Settings.RemainingErrorLogs-- > 0)
                {
                    File.AppendAllText("Error.txt",
                                       string.Format("[{0}] {1}{2}", Now, ex, Environment.NewLine));
                }
            }
            catch
            {
            }
        }
    }

    // minimal objc/SDL native access for the macOS window flicker fix
    static class ObjC
    {
        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib")]
        public static extern IntPtr objc_getClass(string name);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib")]
        public static extern IntPtr sel_getUid(string sel);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        public static extern IntPtr MsgSendPtr(IntPtr receiver, IntPtr sel);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        public static extern IntPtr MsgSendPtrPtr(IntPtr receiver, IntPtr sel, IntPtr arg);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        public static extern void MsgSendBool(IntPtr receiver, IntPtr sel, bool value);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        public static extern void MsgSendVoid(IntPtr receiver, IntPtr sel);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend")]
        private static extern double MsgSendDoubleArm64(IntPtr receiver, IntPtr sel);

        [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib", EntryPoint = "objc_msgSend_fpret")]
        private static extern double MsgSendDoubleX64(IntPtr receiver, IntPtr sel);

        public static double GetBackingScaleFactor(IntPtr nsWindow)
        {
            IntPtr sel = sel_getUid("backingScaleFactor");
            return System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64
                ? MsgSendDoubleArm64(nsWindow, sel)
                : MsgSendDoubleX64(nsWindow, sel);
        }
    }

    static class SdlNative
    {
        const string Lib = "libSDL2.dylib";

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct SDL_Rect { public int X, Y, W, H; }

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern void SDL_StartTextInput();

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern void SDL_StopTextInput();

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern void SDL_SetTextInputRect(ref SDL_Rect rect);

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern void SDL_GL_GetDrawableSize(IntPtr window, out int w, out int h);

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern IntPtr SDL_GetKeyboardFocus();

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct SDL_Version { public byte Major, Minor, Patch; }

        // SDL_SysWMinfo: version (3 bytes + pad), subsystem int, then the
        // union starting at offset 8 (pointer-aligned)
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        public struct SDL_SysWMinfo
        {
            public SDL_Version Version;   // offset 0, padded to 4
            public uint Subsystem;        // offset 4
            public IntPtr CocoaWindow;    // offset 8 — union.cocoa.window
            public IntPtr CocoaContext;   // offset 16 — union.cocoa.context
            public ulong Tail1, Tail2, Tail3, Tail4, Tail5, Tail6; // union slack
        }

        public static (IntPtr CocoaWindow, IntPtr CocoaContext) GetWindowWMInfo(IntPtr window)
        {
            // SDL checks version.major/minor on the struct we pass in; the
            // exact minor of the bundled dylib is unknown, so try candidates
            int[] minors = { 32, 31, 30, 28, 26, 24, 22, 20, 19, 18, 16, 12, 10, 8, 6, 5, 4, 2, 0 };
            foreach (int minor in minors)
            {
                var info = new SDL_SysWMinfo { Version = new SDL_Version { Major = 2, Minor = (byte)minor, Patch = 0 } };
                if (SDL_GetWindowWMInfoRaw(window, ref info) == 1)
                    return (info.CocoaWindow, info.CocoaContext);
            }
            return (IntPtr.Zero, IntPtr.Zero);
        }

        [System.Runtime.InteropServices.DllImport(Lib, EntryPoint = "SDL_GetWindowWMInfo")]
        private static extern int SDL_GetWindowWMInfoRaw(IntPtr window, ref SDL_SysWMinfo info);

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern int SDL_GL_GetSwapInterval();

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern int SDL_GL_SetSwapInterval(int interval);

        [System.Runtime.InteropServices.DllImport(Lib)]
        public static extern int SDL_GL_GetAttribute(int attr, out int value);
    }
}
