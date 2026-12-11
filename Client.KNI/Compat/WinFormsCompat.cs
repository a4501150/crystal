// WinForms compatibility surface for the KNI client port.
// Provides the event-arg types, Keys enum and software controls the client
// code was written against, without the Windows-only WinForms assembly.

using System.Text;

namespace System.Windows.Forms
{
    [Flags]
    public enum Keys
    {
        None = 0x00000,
        LButton = 0x00001,
        RButton = 0x00002,
        Cancel = 0x00003,
        MButton = 0x00004,
        XButton1 = 0x00005,
        XButton2 = 0x00006,
        Back = 0x00008,
        Tab = 0x00009,
        LineFeed = 0x0000A,
        Clear = 0x0000C,
        Enter = 0x0000D,
        Return = 0x0000D,
        ShiftKey = 0x00010,
        ControlKey = 0x00011,
        Menu = 0x00012,
        Pause = 0x00013,
        Capital = 0x00014,
        CapsLock = 0x00014,
        KanaMode = 0x00015,
        HanguelMode = 0x00015,
        HangulMode = 0x00015,
        JunjaMode = 0x00017,
        FinalMode = 0x00018,
        KanjiMode = 0x00019,
        HanjaMode = 0x00019,
        Escape = 0x0001B,
        IMEConvert = 0x0001C,
        IMENonconvert = 0x0001D,
        IMEAceept = 0x0001E,
        IMEAccept = 0x0001E,
        IMEModeChange = 0x0001F,
        Space = 0x00020,
        Prior = 0x00021,
        PageUp = 0x00021,
        Next = 0x00022,
        PageDown = 0x00022,
        End = 0x00023,
        Home = 0x00024,
        Left = 0x00025,
        Up = 0x00026,
        Right = 0x00027,
        Down = 0x00028,
        Select = 0x00029,
        Print = 0x0002A,
        Execute = 0x0002B,
        Snapshot = 0x0002C,
        PrintScreen = 0x0002C,
        Insert = 0x0002D,
        Delete = 0x0002E,
        Del = 0x0002E,
        Help = 0x0002F,
        D0 = 0x00030,
        D1 = 0x00031,
        D2 = 0x00032,
        D3 = 0x00033,
        D4 = 0x00034,
        D5 = 0x00035,
        D6 = 0x00036,
        D7 = 0x00037,
        D8 = 0x00038,
        D9 = 0x00039,
        A = 0x00041,
        B = 0x00042,
        C = 0x00043,
        D = 0x00044,
        E = 0x00045,
        F = 0x00046,
        G = 0x00047,
        H = 0x00048,
        I = 0x00049,
        J = 0x0004A,
        K = 0x0004B,
        L = 0x0004C,
        M = 0x0004D,
        N = 0x0004E,
        O = 0x0004F,
        P = 0x00050,
        Q = 0x00051,
        R = 0x00052,
        S = 0x00053,
        T = 0x00054,
        U = 0x00055,
        V = 0x00056,
        W = 0x00057,
        X = 0x00058,
        Y = 0x00059,
        Z = 0x0005A,
        LWin = 0x0005B,
        RWin = 0x0005C,
        Apps = 0x0005D,
        Sleep = 0x0005F,
        NumPad0 = 0x00060,
        NumPad1 = 0x00061,
        NumPad2 = 0x00062,
        NumPad3 = 0x00063,
        NumPad4 = 0x00064,
        NumPad5 = 0x00065,
        NumPad6 = 0x00066,
        NumPad7 = 0x00067,
        NumPad8 = 0x00068,
        NumPad9 = 0x00069,
        Multiply = 0x0006A,
        Add = 0x0006B,
        Separator = 0x0006C,
        Subtract = 0x0006D,
        Decimal = 0x0006E,
        Divide = 0x0006F,
        F1 = 0x00070,
        F2 = 0x00071,
        F3 = 0x00072,
        F4 = 0x00073,
        F5 = 0x00074,
        F6 = 0x00075,
        F7 = 0x00076,
        F8 = 0x00077,
        F9 = 0x00078,
        F10 = 0x00079,
        F11 = 0x0007A,
        F12 = 0x0007B,
        F13 = 0x0007C,
        F14 = 0x0007D,
        F15 = 0x0007E,
        F16 = 0x0007F,
        F17 = 0x00080,
        F18 = 0x00081,
        F19 = 0x00082,
        F20 = 0x00083,
        F21 = 0x00084,
        F22 = 0x00085,
        F23 = 0x00086,
        F24 = 0x00087,
        NumLock = 0x00090,
        Scroll = 0x00091,
        LShiftKey = 0x000A0,
        RShiftKey = 0x000A1,
        LControlKey = 0x000A2,
        RControlKey = 0x000A3,
        LMenu = 0x000A4,
        RMenu = 0x000A5,
        BrowserBack = 0x000A6,
        BrowserForward = 0x000A7,
        BrowserRefresh = 0x000A8,
        BrowserStop = 0x000A9,
        BrowserSearch = 0x000AA,
        BrowserFavorites = 0x000AB,
        BrowserHome = 0x000AC,
        VolumeMute = 0x000AD,
        VolumeDown = 0x000AE,
        VolumeUp = 0x000AF,
        MediaNextTrack = 0x000B0,
        MediaPreviousTrack = 0x000B1,
        MediaStop = 0x000B2,
        MediaPlayPause = 0x000B3,
        LaunchMail = 0x000B4,
        SelectMedia = 0x000B5,
        LaunchApplication1 = 0x000B6,
        LaunchApplication2 = 0x000B7,
        Oem1 = 0x000BA,
        OemSemicolon = 0x000BA,
        Oemplus = 0x000BB,
        Oemcomma = 0x000BC,
        OemMinus = 0x000BD,
        OemPeriod = 0x000BE,
        Oem2 = 0x000BF,
        OemQuestion = 0x000BF,
        Oem3 = 0x000C0,
        Oemtilde = 0x000C0,
        Oem4 = 0x000DB,
        OemOpenBrackets = 0x000DB,
        Oem5 = 0x000DC,
        OemPipe = 0x000DC,
        Oem6 = 0x000DD,
        OemCloseBrackets = 0x000DD,
        Oem7 = 0x000DE,
        OemQuotes = 0x000DE,
        Oem8 = 0x000DF,
        Oem102 = 0x000E2,
        OemBackslash = 0x000E2,
        ProcessKey = 0x000E5,
        Packet = 0x000E7,
        Attn = 0x000F6,
        Crsel = 0x000F7,
        Exsel = 0x000F8,
        EraseEof = 0x000F9,
        Play = 0x000FA,
        Zoom = 0x000FB,
        NoName = 0x000FC,
        Pa1 = 0x000FD,
        OemClear = 0x000FE,

        Shift = 0x00100,
        Control = 0x00200,
        Alt = 0x00400,

        Modifiers = 0x0F0000,
        KeyCode = 0x0000FFFF,
    }

    [Flags]
    public enum MouseButtons
    {
        None = 0,
        Left = 0x100000,
        Right = 0x200000,
        Middle = 0x400000,
        XButton1 = 0x800000,
        XButton2 = 0x1000000,
    }

    public class MouseEventArgs : EventArgs
    {
        public MouseButtons Button { get; }
        public int Clicks { get; }
        public int X { get; }
        public int Y { get; }
        public int Delta { get; }
        public System.Drawing.Point Location => new(X, Y);

        public MouseEventArgs(MouseButtons button, int clicks, int x, int y, int delta)
        {
            Button = button; Clicks = clicks; X = x; Y = y; Delta = delta;
        }
    }

    public class KeyEventArgs : EventArgs
    {
        public Keys KeyData { get; }
        public Keys KeyCode => KeyData & Keys.KeyCode;
        public int KeyValue => (int)(KeyData & Keys.KeyCode);
        public Keys Modifiers => KeyData & Keys.Modifiers;
        public bool Shift => (KeyData & Keys.Shift) != 0;
        public bool Alt => (KeyData & Keys.Alt) != 0;
        public bool Control => (KeyData & Keys.Control) != 0;
        public bool Handled { get; set; }
        public bool SuppressKeyPress { get; set; }

        public KeyEventArgs(Keys keyData) { KeyData = keyData; }
    }

    public class KeyPressEventArgs : EventArgs
    {
        public char KeyChar { get; set; }
        public bool Handled { get; set; }

        public KeyPressEventArgs(char keyChar) { KeyChar = keyChar; }
    }

    public enum MessageBoxButtons { OK, OKCancel, YesNo, YesNoCancel }
    public enum MessageBoxIcon { None, Error, Warning, Information }
    public enum MessageBoxDefaultButton { Button1, Button2, Button3 }
    public enum DialogResult { None, OK, Cancel, Yes, No }
    public enum BorderStyle { None, FixedSingle, Fixed3D }

    public delegate void MouseEventHandler(object sender, MouseEventArgs e);

    public static class Control
    {
        public static Keys ModifierKeys
        {
            get
            {
                Keys keys = Keys.None;
                if (Client.CMain.Shift) keys |= Keys.Shift;
                if (Client.CMain.Alt) keys |= Keys.Alt;
                if (Client.CMain.Ctrl) keys |= Keys.Control;
                return keys;
            }
        }
    }

    /// <summary>
    /// Minimal child-control list for the host form: message boxes and input
    /// boxes iterate it to find the live software TextBoxes.
    /// </summary>
    public class ControlCollection
    {
        readonly List<object> _items = new();

        public int Count => _items.Count;

        public object this[int index] => _items[index];

        public void Add(object control) { if (!_items.Contains(control)) _items.Add(control); }
        public void Remove(object control) { _items.Remove(control); }
        public void Clear() { _items.Clear(); }
    }

    public static class MessageBox
    {
        public static DialogResult Show(string text, string caption = "",
            MessageBoxButtons buttons = MessageBoxButtons.OK,
            MessageBoxIcon icon = MessageBoxIcon.None,
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            Console.WriteLine($"[MessageBox] ({icon}) {caption}: {text}");
            return DialogResult.OK;
        }
    }

    public static class Application
    {
        public static string StartupPath => AppContext.BaseDirectory;

        public static string ExecutablePath =>
            Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? "";

        public static string ProductVersion =>
            System.Diagnostics.FileVersionInfo.GetVersionInfo(ExecutablePath).ProductVersion ?? "1.0.0";

        private static bool _exiting;
        public static void Exit()
        {
            _exiting = true;
            Environment.Exit(0);
        }

        public static bool IsExiting => _exiting;

        public static void DoEvents() { }
    }

    public class Cursor
    {
        public static Cursor Current { get; set; }
    }

    public static class SystemInformation
    {
        public const int DoubleClickTime = 500;
        public const int MouseWheelScrollDelta = 120;
    }

    /// <summary>
    /// Software text control mirroring the WinForms TextBox API the client uses.
    /// MirTextBox owns and renders one of these; text input comes from the
    /// host's synthesized key events via ProcessKey.
    /// </summary>
    public class TextBox
    {
        public event EventHandler TextChanged;
        public event EventHandler SelectionChanged;
        public event EventHandler VisibleChanged;
        public event EventHandler ParentChanged;
        public event EventHandler GotFocus;
        public event EventHandler LostFocus;
        public event KeyPressEventHandler KeyPress;
        public event KeyEventHandler KeyDown;
        public event KeyEventHandler KeyUp;
        public event MouseEventHandler MouseDown;
        public event MouseEventHandler MouseUp;
        public event MouseEventHandler MouseMove;
        public event MouseEventHandler MouseWheel;

        string _text = string.Empty;
        int _selectionStart;
        int _selectionLength;

        public string Text
        {
            get => _text;
            set
            {
                string v = value ?? string.Empty;
                if (_text != v)
                {
                    _text = v;
                    ClampSelection();
                    OnTextChanged();
                }
            }
        }

        public bool Visible { get => _visible; set { if (_visible != value) { _visible = value; OnVisibleChanged(); } } }
        bool _visible = true;
        public bool Enabled { get; set; } = true;
        public bool ReadOnly { get; set; }
        public bool Multiline { get; set; }
        public bool WordWrap { get; set; } = true;
        public bool UseSystemPasswordChar { get; set; }
        public int MaxLength { get; set; } = 32767;
        public bool Focused { get; private set; }
        public bool IsDisposed { get; private set; }
        public bool CanFocus => !IsDisposed;

        public System.Drawing.Point Location { get; set; }
        public System.Drawing.Size Size { get; set; }
        public System.Drawing.Color BackColor { get; set; }
        public System.Drawing.Color ForeColor { get; set; } = System.Drawing.Color.White;
        public System.Drawing.Font Font { get; set; }
        public BorderStyle BorderStyle { get; set; }
        public Cursor Cursor { get; set; }
        public object Tag { get; set; }

        public object Parent
        {
            get => _parent;
            set
            {
                if (ReferenceEquals(_parent, value)) return;
                if (_parent is Client.CMain oldForm) oldForm.Controls.Remove(this);
                _parent = value;
                if (value is Client.CMain form) form.Controls.Add(this);
                OnParentChanged();
            }
        }
        object _parent;

        public int TextLength => _text.Length;
        public int SelectionStart
        {
            get => _selectionStart;
            set
            {
                int clamped = Math.Clamp(value, 0, _text.Length);
                if (_selectionStart != clamped || _selectionLength != 0)
                {
                    _selectionStart = clamped;
                    _selectionLength = 0;
                    OnSelectionChanged();
                }
            }
        }
        public int SelectionLength
        {
            get => _selectionLength;
            set
            {
                int clamped = Math.Clamp(value, 0, _text.Length - _selectionStart);
                if (_selectionLength != clamped)
                {
                    _selectionLength = clamped;
                    OnSelectionChanged();
                }
            }
        }

        public string SelectedText => _text.Substring(_selectionStart, _selectionLength);

        public string[] Lines
        {
            get => _text.Split('\n');
            set => Text = string.Join("\n", value ?? Array.Empty<string>());
        }

        /// <summary>Text as drawn: password-masked when required.</summary>
        public string DisplayText => UseSystemPasswordChar ? new string('*', _text.Length) : _text;

        public void Focus()
        {
            if (IsDisposed) return;
            if (!Focused)
            {
                Focused = true;
                GotFocus?.Invoke(this, EventArgs.Empty);
            }

            // WinForms makes a focused control the form's ActiveControl; the
            // host input pump routes keystrokes through ActiveControl
            if (Client.Program.Form != null)
                Client.Program.Form.ActiveControl = this;
        }

        public void Unfocus()
        {
            if (Focused)
            {
                Focused = false;
                LostFocus?.Invoke(this, EventArgs.Empty);
            }
        }

        public void ScrollToCaret() { }
        public void SelectAll()
        {
            if (_selectionStart != 0 || _selectionLength != _text.Length)
            {
                _selectionStart = 0;
                _selectionLength = _text.Length;
                OnSelectionChanged();
            }
        }
        public void Clear() => Text = string.Empty;
        public void AppendText(string t) => Text += t;

        public int GetLineFromCharIndex(int index)
        {
            index = Math.Clamp(index, 0, _text.Length);
            int line = 0;
            for (int i = 0; i < index; i++)
                if (_text[i] == '\n') line++;
            return line;
        }

        public int GetFirstCharIndexFromLine(int line)
        {
            if (line <= 0) return 0;
            int current = 0, index = 0;
            while (current < line && index < _text.Length)
            {
                if (_text[index] == '\n') current++;
                index++;
            }
            return Math.Min(index, _text.Length);
        }

        public System.Drawing.Point GetPositionFromCharIndex(int index)
        {
            string display = DisplayText;
            index = Math.Clamp(index, 0, display.Length);
            int line = GetLineFromCharIndex(index);
            int lineStart = GetFirstCharIndexFromLine(line);

            string prefix = display.Substring(lineStart, Math.Max(0, index - lineStart));
            int x = (int)MathF.Round(TextRenderer.MeasureAdvance(prefix, Font));
            int lineHeight = FontHeight();
            return new System.Drawing.Point(x, line * lineHeight);
        }

        public int GetCharIndexFromPosition(System.Drawing.Point point)
        {
            string display = DisplayText;
            if (display.Length == 0) return 0;

            int lineHeight = FontHeight();
            int line = Multiline ? Math.Clamp(point.Y / lineHeight, 0, LineCount() - 1) : 0;
            int lineStart = GetFirstCharIndexFromLine(line);
            int lineEnd = display.IndexOf('\n', lineStart);
            if (lineEnd < 0) lineEnd = display.Length;

            float targetX = MathF.Max(0f, point.X - 1f);
            int best = lineStart;
            float bestDistance = float.MaxValue;
            for (int i = lineStart; i <= lineEnd && i <= display.Length; i++)
            {
                float adv = TextRenderer.MeasureAdvance(display.Substring(lineStart, i - lineStart), Font);
                float distance = MathF.Abs(adv - targetX);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return Math.Min(best, _text.Length);
        }

        int LineCount()
        {
            int count = 1;
            for (int i = 0; i < _text.Length; i++)
                if (_text[i] == '\n') count++;
            return count;
        }

        int FontHeight()
        {
            var size = TextRenderer.MeasureText("Ag", Font);
            return Math.Max(1, size.Height - 1);
        }

        void ClampSelection()
        {
            _selectionStart = Math.Clamp(_selectionStart, 0, _text.Length);
            _selectionLength = Math.Clamp(_selectionLength, 0, _text.Length - _selectionStart);
        }

        /// <summary>
        /// Host input entry point: KeyDown, edit, TextChanged and KeyPress
        /// consumers for one stroke. KeyUp is raised separately via ProcessKeyUp.
        /// </summary>
        public void ProcessKey(Keys keyData, char keyChar)
        {
            if (IsDisposed) return;

            var downArgs = new KeyEventArgs(keyData);
            KeyDown?.Invoke(this, downArgs);
            if (downArgs.Handled) return;

            if (keyChar != '\0')
            {
                var pressArgs = new KeyPressEventArgs(keyChar);
                KeyPress?.Invoke(this, pressArgs);

                if (!pressArgs.Handled && !ReadOnly)
                {
                    if (keyChar == '\b')
                        ApplyControlKey(Keys.Back, downArgs.Control, downArgs.Shift);
                    else
                        ApplyChar(keyChar);

                    if (keyChar == '\r' && Multiline)
                        ApplyControlKey(Keys.Enter, false, false);
                }
            }
            else
            {
                ApplyControlKey(downArgs.KeyCode, downArgs.Control, downArgs.Shift);
            }
        }

        /// <summary>
        /// Native SDL2/IME text input entry point (macOS Pinyin CJK + Unicode + printable ASCII).
        /// </summary>
        public void ProcessTextInput(char c)
        {
            if (IsDisposed || c < ' ') return;

            var pressArgs = new KeyPressEventArgs(c);
            KeyPress?.Invoke(this, pressArgs);

            if (!pressArgs.Handled && !ReadOnly)
                ApplyChar(c);
        }

        public void ProcessKeyUp(Keys keyData)
        {
            if (IsDisposed) return;
            KeyUp?.Invoke(this, new KeyEventArgs(keyData));
        }

        void ApplyChar(char c)
        {
            if (c < ' ') return;
            if (MaxLength > 0 && _text.Length >= MaxLength) return;

            DeleteSelection();
            _text = _text.Insert(_selectionStart, c.ToString());
            _selectionStart++;
            OnTextChanged();
        }

        void ApplyControlKey(Keys keyCode, bool control, bool shift)
        {
            if (control && keyCode == Keys.A)
            {
                SelectAll();
                return;
            }

            int prevStart = _selectionStart;
            int prevLen = _selectionLength;

            switch (keyCode)
            {
                case Keys.Back:
                    if (!ReadOnly)
                    {
                        if (_selectionLength > 0) { DeleteSelection(); OnTextChanged(); }
                        else if (_selectionStart > 0)
                        {
                            _text = _text.Remove(_selectionStart - 1, 1);
                            _selectionStart--;
                            OnTextChanged();
                        }
                    }
                    break;

                case Keys.Delete:
                    if (!ReadOnly)
                    {
                        if (_selectionLength > 0) { DeleteSelection(); OnTextChanged(); }
                        else if (_selectionStart < _text.Length)
                        {
                            _text = _text.Remove(_selectionStart, 1);
                            OnTextChanged();
                        }
                    }
                    break;

                case Keys.Left:
                    if (shift)
                    {
                        if (_selectionStart > 0) { _selectionStart--; _selectionLength++; }
                    }
                    else if (_selectionLength > 0)
                    {
                        _selectionLength = 0;
                    }
                    else
                    {
                        _selectionStart = Math.Max(0, _selectionStart - 1);
                    }
                    break;

                case Keys.Right:
                    if (shift)
                    {
                        _selectionLength = Math.Min(_text.Length - _selectionStart, _selectionLength + 1);
                    }
                    else if (_selectionLength > 0)
                    {
                        _selectionStart = Math.Min(_text.Length, _selectionStart + _selectionLength);
                        _selectionLength = 0;
                    }
                    else
                    {
                        _selectionStart = Math.Min(_text.Length, _selectionStart + 1);
                    }
                    break;

                case Keys.Home:
                    if (shift) { _selectionLength = _selectionStart + _selectionLength; _selectionStart = 0; }
                    else { _selectionStart = 0; _selectionLength = 0; }
                    break;

                case Keys.End:
                    if (shift) { _selectionLength = _text.Length - _selectionStart; }
                    else { _selectionStart = _text.Length; _selectionLength = 0; }
                    break;

                case Keys.Enter:
                    if (Multiline && !ReadOnly && (MaxLength <= 0 || _text.Length < MaxLength))
                    {
                        DeleteSelection();
                        _text = _text.Insert(_selectionStart, "\n");
                        _selectionStart++;
                        OnTextChanged();
                    }
                    break;

                case Keys.A:
                    if (control) SelectAll();
                    break;
            }
            ClampSelection();
            if (_selectionStart != prevStart || _selectionLength != prevLen)
                OnSelectionChanged();
        }

        void DeleteSelection()
        {
            if (_selectionLength <= 0) return;
            _text = _text.Remove(_selectionStart, _selectionLength);
            _selectionLength = 0;
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            if (Client.Program.Form != null && ReferenceEquals(Client.Program.Form.ActiveControl, this))
                Client.Program.Form.ActiveControl = null;
            else
                Unfocus();
            if (_parent is Client.CMain form)
                form.Controls.Remove(this);
            _parent = null;
        }

        protected void OnTextChanged() => TextChanged?.Invoke(this, EventArgs.Empty);
        protected void OnSelectionChanged() => SelectionChanged?.Invoke(this, EventArgs.Empty);
        protected void OnVisibleChanged() => VisibleChanged?.Invoke(this, EventArgs.Empty);
        protected void OnParentChanged() => ParentChanged?.Invoke(this, EventArgs.Empty);
    }

    public delegate void KeyPressEventHandler(object sender, KeyPressEventArgs e);
    public delegate void KeyEventHandler(object sender, KeyEventArgs e);
}
