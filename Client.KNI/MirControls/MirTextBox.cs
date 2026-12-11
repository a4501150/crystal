using Client.MirGraphics;
using SlimDX.Direct3D9;
using Font = System.Drawing.Font;
using Graphics = System.Drawing.Graphics;
using Pen = System.Drawing.Pen;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using TextFormatFlags = System.Drawing.TextFormatFlags;
using TextRenderer = System.Drawing.TextRenderer;

namespace Client.MirControls
{
    public sealed class MirTextBox : MirControl
    {
        #region Back Color

        protected override void OnBackColourChanged()
        {
            base.OnBackColourChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                TextBox.BackColor = BackColour;
        }

        #endregion

        #region Enabled

        protected override void OnEnabledChanged()
        {
            base.OnEnabledChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                TextBox.Enabled = Enabled;
        }

        #endregion

        #region Fore Color

        protected override void OnForeColourChanged()
        {
            base.OnForeColourChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                TextBox.ForeColor = ForeColour;
        }

        #endregion

        #region Location

        protected override void OnLocationChanged()
        {
            base.OnLocationChanged();
            ApplyNativeTextBoxState();

            TextureValid = false;
            Redraw();
        }

        #endregion

        #region Max Length

        public int MaxLength
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.MaxLength;
                return -1;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    TextBox.MaxLength = value;
            }
        }

        #endregion

        #region Parent

        protected override void OnParentChanged()
        {
            base.OnParentChanged();
            if (TextBox != null && !TextBox.IsDisposed)
                ApplyNativeTextBoxState();
        }

        #endregion

        #region Password

        public bool Password
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.UseSystemPasswordChar;
                return false;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    TextBox.UseSystemPasswordChar = value;
            }
        }

        #endregion

        #region Font

        public System.Drawing.Font Font
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.Font;
                return null;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    TextBox.Font = ScaleFont(value);
            }
        }

        #endregion

        #region Size

        protected override void OnSizeChanged()
        {
            TextBox.Size = Size;

            DisposeTexture();

            _size = Size;

            if (TextBox != null && !TextBox.IsDisposed)
                base.OnSizeChanged();
        }

        #endregion
        
        #region TextBox

        public bool CanLoseFocus;
        public readonly TextBox TextBox;
        private Pen CaretPen;
        private bool _pendingFocus;
        private bool _inDialogChanged;
        private int _scrollX;
        private long _caretBlinkResetTime;
        private bool _lastCaretVisible = true;

        private static Point HiddenTextBoxLocation
        {
            get { return new Point(-32000, -32000); }
        }

        private void ApplyNativeTextBoxState()
        {
            if (TextBox == null || TextBox.IsDisposed) return;

            if (Parent != null && TextBox.Parent == null && Program.Form != null)
                TextBox.Parent = Program.Form;

            TextBox.Location = HiddenTextBoxLocation;
            TextBox.Visible = Visible && TextBox.Parent != null;
        }

        private bool IsDescendantOf(MirControl ancestor)
        {
            if (ancestor == null) return false;
            for (var p = Parent; p != null; p = p.Parent)
                if (p == ancestor) return true;
            return false;
        }

        public void ResetCaretBlink()
        {
            _caretBlinkResetTime = CMain.Time;
            _lastCaretVisible = true;
        }

        public bool IsCaretVisibleNow()
        {
            if (TextBox == null || TextBox.IsDisposed || !TextBox.Focused)
                return false;
            long elapsed = Math.Max(0, CMain.Time - _caretBlinkResetTime);
            return ((elapsed / 500) % 2) == 0;
        }

        internal static void TickActiveCaretBlink()
        {
            if (Program.Form?.ActiveControl is TextBox tb && !tb.IsDisposed && tb.Tag is MirTextBox mtb && !mtb.IsDisposed)
            {
                bool now = mtb.IsCaretVisibleNow();
                if (now != mtb._lastCaretVisible)
                {
                    mtb._lastCaretVisible = now;
                    mtb.Redraw();
                }
            }
        }

        #endregion

        #region Label

        public string Text
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.Text;
                return null;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                {
                    TextBox.Text = value;
                    TextBox_NeedRedraw(this, EventArgs.Empty);
                }
            }
        }
        public string[] MultiText
        {
            get
            {
                if (TextBox != null && !TextBox.IsDisposed)
                    return TextBox.Lines;
                return null;
            }
            set
            {
                if (TextBox != null && !TextBox.IsDisposed)
                {
                    TextBox.Lines = value;
                    TextBox_NeedRedraw(this, EventArgs.Empty);
                }
            }
        }

        #endregion

        #region Visible

        public override bool Visible
        {
            get
            {
                return base.Visible;
            }
            set
            {
                base.Visible = value;
                OnVisibleChanged();
            }
        }

        protected override void OnVisibleChanged()
        {
            base.OnVisibleChanged();

            ApplyNativeTextBoxState();
        }
        private void TextBox_VisibleChanged(object sender, EventArgs e)
        {
            if (TextBox == null || TextBox.IsDisposed) return;

            DialogChanged();

            if (TextBox.Visible && TextBox.CanFocus && _pendingFocus)
            {
                _pendingFocus = false;
                TextBox.Focus();
            }

            if (!TextBox.Visible)
            {
                if (Program.Form != null && Program.Form.ActiveControl == TextBox)
                    Program.Form.Focus();
            }
        }

        #endregion

        #region MultiLine

        public override void MultiLine()
        {
            TextBox.Multiline = true;
            TextBox.Size = Size;

            DisposeTexture();
            Redraw();
        }

        #endregion

        public MirTextBox()
        {
            BackColour = Color.Black;

            DrawControlTexture = true;
            TextureValid = false;

            TextBox = new TextBox
            {
                BackColor = BackColour,
                BorderStyle = BorderStyle.None,
                Font = new System.Drawing.Font(Settings.FontName, 10F * 96f / FontDpiX),
                ForeColor = ForeColour,
                Location = HiddenTextBoxLocation,
                Size = Size,
                Visible = Visible,
                Tag = this,
                Cursor = CMain.Cursors[(byte)MouseCursor.TextPrompt]
            };

            CaretPen = new Pen(ForeColour, 1);

            TextBox.VisibleChanged += TextBox_VisibleChanged;
            TextBox.ParentChanged += TextBox_VisibleChanged;
            TextBox.KeyUp += TextBoxOnKeyUp;
            TextBox.KeyPress += TextBox_KeyPress;

            TextBox.KeyDown += TextBox_CaretActivity;
            TextBox.KeyPress += TextBox_CaretActivity;
            TextBox.KeyUp += TextBox_CaretActivity;
            TextBox.TextChanged += TextBox_CaretActivity;
            TextBox.SelectionChanged += TextBox_CaretActivity;
            TextBox.MouseDown += TextBox_CaretActivity;
            TextBox.MouseUp += TextBox_NeedRedraw;
            TextBox.LostFocus += TextBox_NeedRedraw;
            TextBox.GotFocus += TextBox_GotFocus;
            TextBox.MouseWheel += TextBox_NeedRedraw;

            Shown += MirTextBox_Shown;
            TextBox.MouseMove += CMain.CMain_MouseMove;
        }

        private void TextBox_GotFocus(object sender, EventArgs e)
        {
            ResetCaretBlink();
            CMain.UpdateTextInputRect(this);
            TextureValid = false;
            Redraw();
        }

        private void TextBox_CaretActivity(object sender, EventArgs e)
        {
            ResetCaretBlink();
            CMain.UpdateTextInputRect(this);
            TextureValid = false;
            Redraw();
        }

        private void TextBox_NeedRedraw(object sender, EventArgs e)
        {
            TextureValid = false;
            Redraw();
        }

        private void UpdateHorizontalScroll()
        {
            if (TextBox == null || TextBox.IsDisposed || TextBox.Multiline || Size.Width <= 6)
            {
                _scrollX = 0;
                return;
            }

            int caretX = GetCaretPosition().X;
            int visibleW = Math.Max(4, Size.Width - 4);
            if (caretX - _scrollX > visibleW)
                _scrollX = caretX - visibleW;
            else if (caretX - _scrollX < 0)
                _scrollX = caretX;

            if (_scrollX < 0) _scrollX = 0;
        }

        protected override void CreateTexture()
        {
            if (Size.IsEmpty)
                return;

            if (TextureSize != Size)
                DisposeTexture();

            if (ControlTexture == null || ControlTexture.Disposed)
            {
                DXManager.ControlList.Add(this);

                TextureSize = Size;
            }

            UpdateHorizontalScroll();

            using (Graphics graphics = new Graphics(Size.Width, Size.Height, DXManager.DpiScale))
            {
                graphics.Clear(BackColour);

                if (!TextBox.Multiline)
                {
                    if (TextBox.Focused && TextBox.SelectionLength > 0)
                    {
                        int selStartX = TextBox.GetPositionFromCharIndex(TextBox.SelectionStart).X - _scrollX + 1;
                        int selEndX = TextBox.GetPositionFromCharIndex(TextBox.SelectionStart + TextBox.SelectionLength).X - _scrollX + 1;
                        int sx = Math.Clamp(Math.Min(selStartX, selEndX), 0, Size.Width);
                        int ex = Math.Clamp(Math.Max(selStartX, selEndX), 0, Size.Width);
                        if (ex > sx)
                        {
                            TextRenderer.GetCaretVerticalMetrics(TextBox.Font, Size.Height, out int cy, out int ch);
                            graphics.FillRectangle(Color.FromArgb(115, 196, 152, 62), sx, cy, ex - sx, ch);
                        }
                    }

                    if (!string.IsNullOrEmpty(TextBox.DisplayText))
                    {
                        float originY = TextRenderer.GetLineOriginY(TextBox.Font, Size.Height, out _);
                        TextRenderer.DrawSpan(graphics, TextBox.DisplayText, TextBox.Font, 1f - _scrollX, originY, TextBox.ForeColor);
                    }
                }
                else
                {
                    var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
                    TextRenderer.DrawText(graphics, TextBox.DisplayText, TextBox.Font,
                        new Rectangle(1, 0, Size.Width, Size.Height), TextBox.ForeColor, flags);
                }

                ControlTexture?.Dispose();
                ControlTexture = new Texture(graphics.ToTexture(DXManager.GraphicsDevice), graphics.Scale);
            }

            TextureValid = true;
        }

        protected internal override void DrawControl()
        {
            base.DrawControl();
            if (!Visible || TextBox == null || TextBox.IsDisposed || !TextBox.Focused)
                return;

            if (!IsCaretVisibleNow())
                return;

            UpdateHorizontalScroll();
            var offset = GetCaretScreenOffset();
            int caretH = GetCaretHeight();
            int cx = DisplayLocation.X + Math.Clamp(offset.X, 1, Math.Max(1, Size.Width - 2));
            int cy = DisplayLocation.Y + Math.Clamp(offset.Y, 0, Math.Max(0, Size.Height - 2));
            int ch = Math.Min(caretH, Math.Max(1, Size.Height - (cy - DisplayLocation.Y)));
            DXManager.FillRect(new Rectangle(cx, cy, 1, ch), Color.FromArgb(255, ForeColour.R, ForeColour.G, ForeColour.B));
        }

        public override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (!Enabled || TextBox == null || TextBox.IsDisposed) return;
            ApplyNativeTextBoxState();

            if (e.Button == MouseButtons.Left)
            {
                Point localPoint = new Point(e.X - DisplayLocation.X + _scrollX, e.Y - DisplayLocation.Y);
                int charIndex = TextBox.GetCharIndexFromPosition(localPoint);
                TextBox.SelectionStart = Math.Max(0, Math.Min(charIndex, TextBox.TextLength));
                TextBox.SelectionLength = 0;
            }

            ResetCaretBlink();
            SetFocus();
        }

        public Point GetCaretPosition()
        {
            if (TextBox == null || TextBox.IsDisposed)
                return Point.Empty;

            return TextBox.GetPositionFromCharIndex(TextBox.SelectionStart);
        }

        internal Point GetCaretScreenOffset()
        {
            Point caret = GetCaretPosition();
            if (TextBox != null && !TextBox.Multiline)
            {
                TextRenderer.GetCaretVerticalMetrics(TextBox.Font, Size.Height, out int cy, out _);
                return new Point(Math.Max(1, caret.X + 1 - _scrollX), cy);
            }
            return new Point(Math.Max(1, caret.X + 1), Math.Max(0, caret.Y));
        }

        internal int GetCaretHeight()
        {
            if (TextBox == null || TextBox.IsDisposed) return Math.Max(8, Size.Height - 2);
            if (!TextBox.Multiline)
            {
                TextRenderer.GetCaretVerticalMetrics(TextBox.Font, Size.Height, out _, out int ch);
                return ch;
            }
            return Math.Max(8, TextBox.Font?.Height ?? 12);
        }

        private void TextBoxOnKeyUp(object sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.PrintScreen:
                    CMain.CMain_KeyUp(sender, e);
                    break;

            }
        }

        void TextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            base.OnKeyPress(e);

            if (e.KeyChar == (char)Keys.Escape)
            {
                if (Program.Form != null)
                    Program.Form.ActiveControl = null;
                e.Handled = true;
            }
        }


        void MirTextBox_Shown(object sender, EventArgs e)
        {
            ApplyNativeTextBoxState();
            CMain.Ctrl = false;
            CMain.Shift = false;
            CMain.Alt = false;
            CMain.Tilde = false;

            TextureValid = false;
        }

        public void SetFocus()
        {
            if (TextBox == null || TextBox.IsDisposed) return;

            ApplyNativeTextBoxState();
            ResetCaretBlink();

            if (!TextBox.Visible || TextBox.Parent == null)
            {
                _pendingFocus = true;
                return;
            }

            _pendingFocus = false;
            TextBox.Focus();
            CMain.UpdateTextInputRect(this);
            Redraw();
        }

        public void DialogChanged()
        {
            if (_inDialogChanged || TextBox == null || TextBox.IsDisposed) return;
            _inDialogChanged = true;
            try
            {
                MirMessageBox box1 = null;
                MirInputBox box2 = null;
                MirAmountBox box3 = null;

                if (MirScene.ActiveScene != null && MirScene.ActiveScene.Controls.Count > 0)
                {
                    box1 = (MirMessageBox)MirScene.ActiveScene.Controls.FirstOrDefault(ob => ob is MirMessageBox);
                    box2 = (MirInputBox)MirScene.ActiveScene.Controls.FirstOrDefault(O => O is MirInputBox);
                    box3 = (MirAmountBox)MirScene.ActiveScene.Controls.FirstOrDefault(ob => ob is MirAmountBox);
                }

                if ((box1 != null && !IsDescendantOf(box1)) || (box2 != null && !IsDescendantOf(box2)) || (box3 != null && !IsDescendantOf(box3)))
                    TextBox.Visible = false;
                else
                    ApplyNativeTextBoxState();
            }
            finally
            {
                _inDialogChanged = false;
            }
        }


        #region Disposable

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposing) return;

            _pendingFocus = false;
            if (TextBox != null && !TextBox.IsDisposed)
                TextBox.Dispose();
        }


        #endregion
    }
}
