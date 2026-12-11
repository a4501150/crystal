using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;

namespace Client.MirUi
{
    public enum MirProgressTone
    {
        Hp,
        Mp,
        Xp,
        Gold,
    }

    public enum MirProgressStyle
    {
        Standard,
        Slim,
    }

    /// <summary>
    /// Authentic Mir2 checkbox (<c>Prguse#2086/2087</c>) with crisp 14x14 Retina bronze frame,
    /// hover label highlight, and full-row click hitbox.
    /// </summary>
    public class MirSkinCheckBox : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private bool _checked;
        private bool _hover;
        private readonly MirLabel _label;

        public event EventHandler CheckedChanged;

        public UiThemeKind Theme
        {
            get => _theme;
            set { _theme = value; Redraw(); }
        }

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                CheckedChanged?.Invoke(this, EventArgs.Empty);
                Redraw();
            }
        }

        public string Text
        {
            get => _label.Text;
            set { _label.Text = value ?? string.Empty; Redraw(); }
        }

        public string LabelText
        {
            get => Text;
            set => Text = value;
        }

        public Font Font
        {
            get => _label.Font;
            set { _label.Font = value; Redraw(); }
        }

        public MirSkinCheckBox()
        {
            Size = new Size(140, 18);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Sound = SoundList.ButtonB;

            _label = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(20, 0),
                Size = new Size(120, 18),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F),
                ForeColour = Color.FromArgb(232, 224, 206),
                OutLine = true,
                NotControl = true,
            };
            Click += (o, e) =>
            {
                if (!Enabled) return;
                Checked = !Checked;
            };
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (_label != null)
            {
                _label.Location = new Point(20, 0);
                _label.Size = new Size(Math.Max(10, Size.Width - 20), Size.Height);
            }
        }

        protected override void OnMouseEnter()
        {
            base.OnMouseEnter();
            _hover = true;
            UpdateLabelColour();
            Redraw();
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            _hover = false;
            UpdateLabelColour();
            Redraw();
        }

        protected override void OnEnabledChanged()
        {
            base.OnEnabledChanged();
            UpdateLabelColour();
            Redraw();
        }

        private void UpdateLabelColour()
        {
            if (_label == null || _label.IsDisposed) return;
            _label.ForeColour = !Enabled
                ? Color.FromArgb(132, 130, 124)
                : (_hover ? Color.FromArgb(255, 242, 198) : Color.FromArgb(232, 224, 206));
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            string part = _checked ? "chk_on" : "chk_off";
            const int box = 14;
            int iy = DisplayLocation.Y + Math.Max(0, (Size.Height - box) / 2);
            UiKit.DrawPart(_theme, part, DisplayLocation.X + 1, iy, box, box, useLinear: true);
            UpdateLabelColour();
            base.DrawControl();
        }
    }

    /// <summary>
    /// Authentic Mir2 vertical scrollbar (<c>Prguse2#197-199/207-209/205</c>) with 3-slice recessed track
    /// and draggable thumb.
    /// </summary>
    public class MirSkinScrollBar : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private int _maximum = 10;
        private int _value;
        private bool _dragging;
        private int _dragOffsetY;
        private int _hoverZone; // 0=none, 1=up, 2=down, 3=thumb
        private int _pressedZone;

        public event EventHandler<int> ValueChanged;

        public UiThemeKind Theme
        {
            get => _theme;
            set { _theme = value; Redraw(); }
        }

        public int Maximum
        {
            get => _maximum;
            set
            {
                _maximum = Math.Max(0, value);
                if (_value > _maximum) _value = _maximum;
                Redraw();
            }
        }

        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, 0, _maximum);
                if (_value == clamped) return;
                _value = clamped;
                ValueChanged?.Invoke(this, _value);
                Redraw();
            }
        }

        public MirSkinScrollBar()
        {
            Size = new Size(12, 160);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
        }

        private int TrackTop => 13;
        private int TrackBottom => Math.Max(TrackTop + 18, Size.Height - 13);
        private int ThumbHeight => 18;
        private int ThumbTravel => Math.Max(1, (TrackBottom - TrackTop) - ThumbHeight);
        private int ThumbY => _maximum <= 0 ? TrackTop : TrackTop + (int)MathF.Round((float)_value / _maximum * ThumbTravel);

        private int HitZone(Point screenPoint)
        {
            int ly = screenPoint.Y - DisplayLocation.Y;
            if (ly < 13) return 1;
            if (ly >= Size.Height - 13) return 2;
            int ty = ThumbY;
            if (ly >= ty && ly <= ty + ThumbHeight) return 3;
            return 0;
        }

        public override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && _maximum > 0)
            {
                int ly = e.Location.Y - DisplayLocation.Y - _dragOffsetY;
                float t = Math.Clamp((float)(ly - TrackTop) / ThumbTravel, 0f, 1f);
                Value = (int)MathF.Round(t * _maximum);
                return;
            }
            int z = HitZone(e.Location);
            if (z != _hoverZone) { _hoverZone = z; Redraw(); }
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            if (!_dragging) { _hoverZone = 0; _pressedZone = 0; Redraw(); }
        }

        public override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int z = HitZone(e.Location);
            _pressedZone = z;
            if (z == 1) Value -= 1;
            else if (z == 2) Value += 1;
            else if (z == 3)
            {
                _dragging = true;
                _dragOffsetY = (e.Location.Y - DisplayLocation.Y) - ThumbY;
            }
            else if (_maximum > 0)
            {
                int ly = e.Location.Y - DisplayLocation.Y;
                Value += ly < ThumbY ? -3 : 3;
            }
            Redraw();
        }

        public override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            _pressedZone = 0;
            Redraw();
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            int w = Size.Width;
            int h = Size.Height;

            // Track between up & down buttons
            int trackH = Math.Max(4, h - 24);
            UiKit.DrawThreeSliceV(_theme, "sb_track", x, y + 12, w, trackH);

            string upPart = _pressedZone == 1 ? "sb_up_pressed" : (_hoverZone == 1 ? "sb_up_hover" : "sb_up_normal");
            string dnPart = _pressedZone == 2 ? "sb_down_pressed" : (_hoverZone == 2 ? "sb_down_hover" : "sb_down_normal");
            UiKit.DrawPart(_theme, upPart, x, y, w, 12);
            UiKit.DrawPart(_theme, dnPart, x, y + h - 12, w, 12);

            if (_maximum > 0 && h >= 44)
                UiKit.DrawPart(_theme, "sb_thumb", x, y + ThumbY, w, ThumbHeight);

            base.DrawControl();
        }
    }

    /// <summary>
    /// 9-slice recessed dark Mir2 text input wrapping Crystal's native IME-capable <see cref="MirTextBox"/>
    /// with golden focus border glow (<c>input_focus</c>/<c>input_normal</c>), blinking caret, and optional placeholder text.
    /// </summary>
    public class MirSkinInput : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private bool _forceFocused;
        private readonly MirTextBox _textBox;
        private readonly MirLabel _placeholderLabel;

        public event EventHandler TextChanged;
        public new event KeyPressEventHandler KeyPress;
        public new event KeyEventHandler KeyDown;
        public new event KeyEventHandler KeyUp;

        public UiThemeKind Theme
        {
            get => _theme;
            set { _theme = value; Redraw(); }
        }

        public MirTextBox InnerTextBox => _textBox;
        public TextBox TextBox => _textBox.TextBox;

        public string Text
        {
            get => _textBox.Text;
            set { _textBox.Text = value ?? string.Empty; UpdatePlaceholder(); Redraw(); }
        }

        public string[] MultiText
        {
            get => _textBox.MultiText;
            set { _textBox.MultiText = value; UpdatePlaceholder(); Redraw(); }
        }

        public string Placeholder
        {
            get => _placeholderLabel.Text;
            set { _placeholderLabel.Text = value ?? string.Empty; UpdatePlaceholder(); Redraw(); }
        }

        public int MaxLength
        {
            get => _textBox.MaxLength;
            set => _textBox.MaxLength = value;
        }

        public bool Password
        {
            get => _textBox.Password;
            set => _textBox.Password = value;
        }

        public bool CanLoseFocus
        {
            get => _textBox.CanLoseFocus;
            set => _textBox.CanLoseFocus = value;
        }

        public Font Font
        {
            get => _textBox.Font;
            set { _textBox.Font = value; Redraw(); }
        }

        public bool Focused => _textBox != null && _textBox.TextBox != null && _textBox.TextBox.Focused;

        public bool ForceFocusedPreview
        {
            get => _forceFocused;
            set { _forceFocused = value; Redraw(); }
        }

        public void SetFocus() => _textBox.SetFocus();

        public Point GetCaretPosition() => _textBox.GetCaretPosition();

        public override void MultiLine()
        {
            _textBox.MultiLine();
            LayoutChildren();
            Redraw();
        }

        public MirSkinInput()
        {
            Size = new Size(180, 24);
            BackColour = Color.Transparent;
            ForeColour = Color.FromArgb(240, 236, 224);
            DrawControlTexture = false;

            _textBox = new MirTextBox
            {
                Parent = this,
                Location = new Point(7, 3),
                Size = new Size(166, 18),
                BackColour = Color.Transparent,
                ForeColour = Color.FromArgb(240, 236, 224),
                Font = new Font(Settings.FontName, 8.5F),
                Border = false,
                CanLoseFocus = true,
                MaxLength = 64,
            };
            if (_textBox.TextBox != null)
            {
                _textBox.TextBox.TextChanged += (o, e) => { UpdatePlaceholder(); TextChanged?.Invoke(this, e); };
                _textBox.TextBox.KeyPress += (o, e) => KeyPress?.Invoke(this, e);
                _textBox.TextBox.KeyDown += (o, e) => KeyDown?.Invoke(this, e);
                _textBox.TextBox.KeyUp += (o, e) => KeyUp?.Invoke(this, e);
                _textBox.TextBox.GotFocus += (o, e) => Redraw();
                _textBox.TextBox.LostFocus += (o, e) => Redraw();
            }

            _placeholderLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(7, 2),
                Size = new Size(166, 20),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(128, 128, 134),
                OutLine = false,
                NotControl = true,
                Visible = false,
            };
            LayoutChildren();
        }

        protected override void OnEnabledChanged()
        {
            base.OnEnabledChanged();
            if (_textBox != null) _textBox.Enabled = Enabled;
        }

        protected override void OnForeColourChanged()
        {
            base.OnForeColourChanged();
            if (_textBox != null) _textBox.ForeColour = ForeColour;
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (_textBox != null)
            {
                bool multi = _textBox.TextBox != null && _textBox.TextBox.Multiline;
                if (multi)
                {
                    _textBox.Location = new Point(7, 5);
                    _textBox.Size = new Size(Math.Max(12, Size.Width - 14), Math.Max(14, Size.Height - 10));
                }
                else
                {
                    int boxH = Math.Max(14, Size.Height - 4);
                    _textBox.Location = new Point(7, Math.Max(2, (Size.Height - boxH) / 2));
                    _textBox.Size = new Size(Math.Max(12, Size.Width - 14), boxH);
                }
            }
            if (_placeholderLabel != null)
            {
                _placeholderLabel.Location = new Point(7, 2);
                _placeholderLabel.Size = new Size(Math.Max(12, Size.Width - 14), Math.Max(12, Size.Height - 4));
            }
        }

        public override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || _textBox == null || _textBox.IsDisposed) return;
            _textBox.OnMouseDown(e);
        }

        private void UpdatePlaceholder()
        {
            if (_placeholderLabel == null) return;
            _placeholderLabel.Visible = string.IsNullOrEmpty(_textBox.Text) && !string.IsNullOrEmpty(_placeholderLabel.Text);
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            if (_textBox != null && _textBox.Border)
                _textBox.Border = false;

            bool liveFocused = _textBox != null && _textBox.TextBox != null && _textBox.TextBox.Focused;
            bool focused = _forceFocused || liveFocused;
            string part = focused ? "input_focus" : "input_normal";
            UiKit.DrawNineSlice(_theme, part, DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            UpdatePlaceholder();
            base.DrawControl();

            if (_forceFocused && !liveFocused && _textBox != null && _textBox.TextBox != null && !_textBox.IsDisposed)
            {
                string display = _textBox.TextBox.DisplayText;
                int adv = (int)MathF.Round(TextRenderer.MeasureAdvance(display, _textBox.TextBox.Font));
                TextRenderer.GetCaretVerticalMetrics(_textBox.TextBox.Font, _textBox.Size.Height, out int cy, out int ch);
                int cx = _textBox.DisplayLocation.X + Math.Clamp(adv + 1, 1, Math.Max(1, _textBox.Size.Width - 2));
                int topY = _textBox.DisplayLocation.Y + Math.Clamp(cy, 0, Math.Max(0, _textBox.Size.Height - 2));
                DXManager.FillRect(new Rectangle(cx, topY, 1, Math.Min(ch, Math.Max(1, _textBox.Size.Height - 2))),
                    Color.FromArgb(255, _textBox.ForeColour.R, _textBox.ForeColour.G, _textBox.ForeColour.B));
            }
        }
    }

    /// <summary>
    /// Resizable 3-slice metallic Mir2 progress bar (<c>Prguse2#423</c> standard or slim HUD variant)
    /// with glossy beveled HP/MP/XP/Gold fill and optional centered overlay label.
    /// </summary>
    public class MirSkinProgressBar : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private MirProgressStyle _style = MirProgressStyle.Standard;
        private MirProgressTone _tone = MirProgressTone.Hp;
        private float _ratio = 0.75f;
        private readonly MirLabel _label;

        public UiThemeKind Theme { get => _theme; set { _theme = value; Redraw(); } }
        public MirProgressStyle Style { get => _style; set { _style = value; Redraw(); } }
        public MirProgressTone Tone { get => _tone; set { _tone = value; Redraw(); } }

        public float Ratio
        {
            get => _ratio;
            set { _ratio = Math.Clamp(value, 0f, 1f); Redraw(); }
        }

        public string LabelText
        {
            get => _label.Text;
            set { _label.Text = value ?? string.Empty; _label.Visible = !string.IsNullOrEmpty(value); Redraw(); }
        }

        public MirSkinProgressBar()
        {
            Size = new Size(200, 18);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;

            _label = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = Point.Empty,
                Size = Size,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(248, 244, 232),
                OutLine = true,
                NotControl = true,
                Visible = false,
            };
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (_label != null) _label.Size = Size;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            int w = Size.Width;
            int h = Size.Height;

            string framePart = _style == MirProgressStyle.Slim ? "bar_slim_frame" : "bar_frame";
            UiKit.DrawThreeSliceH(_theme, framePart, x, y, w, h);

            int padX = _style == MirProgressStyle.Slim ? 2 : 4;
            int padTop = _style == MirProgressStyle.Slim ? 2 : Math.Max(2, (int)MathF.Round(h * 3.5f / 22f));
            int padBot = _style == MirProgressStyle.Slim ? 2 : Math.Max(2, (int)MathF.Round(h * 3.0f / 22f));
            int innerW = Math.Max(0, w - padX * 2);
            int innerH = Math.Max(1, h - padTop - padBot);
            int fillW = (int)MathF.Round(innerW * _ratio);
            if (fillW > 0)
            {
                string fillPart = _tone switch
                {
                    MirProgressTone.Mp => "bar_fill_mp",
                    MirProgressTone.Xp => "bar_fill_xp",
                    MirProgressTone.Gold => "bar_fill_gold",
                    _ => "bar_fill_hp",
                };
                UiKit.DrawPart(_theme, fillPart, x + padX, y + padTop, fillW, innerH, useLinear: true);
            }
            base.DrawControl();
        }
    }

    /// <summary>
    /// Authentic Mir2 38x34 bevelled metallic item slot (<c>Title#196</c>) with hover glow
    /// (<c>Prguse#1121</c>), selected rim, optional item sprite, and stack count badge.
    /// </summary>
    public class MirItemSlot : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private bool _hover;
        private bool _selected;
        private readonly MirLabel _countLabel;

        public UiThemeKind Theme { get => _theme; set { _theme = value; Redraw(); } }
        public bool Selected { get => _selected; set { _selected = value; Redraw(); } }
        public bool ForceHoverPreview { get; set; }
        public int ItemImageIndex { get; set; } = -1;

        public int Count
        {
            set
            {
                _countLabel.Text = value > 1 ? value.ToString() : string.Empty;
                _countLabel.Visible = value > 1;
            }
        }

        public MirItemSlot()
        {
            Size = new Size(38, 34);
            BackColour = Color.Transparent;
            DrawControlTexture = false;

            _countLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(2, 18),
                Size = new Size(33, 14),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.Right | TextFormatFlags.Bottom,
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 240, 168),
                OutLine = true,
                NotControl = true,
                Visible = false,
            };
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (_countLabel != null)
            {
                _countLabel.Location = new Point(2, Math.Max(2, Size.Height - 16));
                _countLabel.Size = new Size(Math.Max(10, Size.Width - 5), 14);
            }
        }

        protected override void OnMouseEnter() { base.OnMouseEnter(); _hover = true; Redraw(); }
        protected override void OnMouseLeave() { base.OnMouseLeave(); _hover = false; Redraw(); }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            UiKit.DrawNineSlice(_theme, "slot_bg", x, y, Size.Width, Size.Height);

            if (ItemImageIndex >= 0 && Libraries.Items != null)
            {
                var sz = Libraries.Items.GetTrueSize(ItemImageIndex);
                int ix = x + (Size.Width - sz.Width) / 2;
                int iy = y + (Size.Height - sz.Height) / 2;
                Libraries.Items.Draw(ItemImageIndex, new Point(ix, iy), Color.White, false, 1F);
            }

            if (_hover || ForceHoverPreview)
                UiKit.DrawNineSlice(_theme, "slot_hover", x, y, Size.Width, Size.Height, opacity: 0.85f);
            if (_selected)
                UiKit.DrawNineSlice(_theme, "slot_selected", x, y, Size.Width, Size.Height);

            base.DrawControl();
        }
    }

    /// <summary>
    /// Reusable iconic Mir2 Dragon-Crest HP/MP crystal orb HUD widget quoting the authentic fiery
    /// golden dragon crown &amp; 3D sculpted gold bezel (<c>Prguse#1</c>) layered over dynamic
    /// bottom-up ruby/sapphire crystal spheres (<c>Prguse#4</c> / <c>#6</c>), smoked-obsidian empty
    /// glass backdrop, crisp gold center divider, and centered Retina HP/MP readouts.
    /// </summary>
    public class MirVitalOrb : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private int _hp = 1000, _maxHp = 1000;
        private int _mp = 500, _maxMp = 500;
        private bool _hpOnly;
        private bool _showValues = true;
        private bool _showPrefix = true;
        private readonly MirLabel _hpLabel;
        private readonly MirLabel _mpLabel;

        public UiThemeKind Theme { get => _theme; set { _theme = value; Redraw(); } }
        public bool HpOnly { get => _hpOnly; set { _hpOnly = value; RefreshLabels(); Redraw(); } }
        public bool ShowValues { get => _showValues; set { _showValues = value; RefreshLabels(); Redraw(); } }
        public bool ShowPrefix { get => _showPrefix; set { _showPrefix = value; RefreshLabels(); Redraw(); } }

        public int Hp { get => _hp; set { _hp = Math.Max(0, value); RefreshLabels(); Redraw(); } }
        public int MaxHp { get => _maxHp; set { _maxHp = Math.Max(1, value); RefreshLabels(); Redraw(); } }
        public int Mp { get => _mp; set { _mp = Math.Max(0, value); RefreshLabels(); Redraw(); } }
        public int MaxMp { get => _maxMp; set { _maxMp = Math.Max(1, value); RefreshLabels(); Redraw(); } }

        public void SetVitals(int hp, int maxHp, int mp, int maxMp, bool hpOnly = false)
        {
            _hp = Math.Max(0, hp);
            _maxHp = Math.Max(1, maxHp);
            _mp = Math.Max(0, mp);
            _maxMp = Math.Max(1, maxMp);
            _hpOnly = hpOnly;
            RefreshLabels();
            Redraw();
        }

        public MirVitalOrb()
        {
            Size = new Size(104, 124);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;

            _hpLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 244, 240),
                OutLine = true,
                OutLineColour = Color.FromArgb(245, 0, 0, 0),
                NotControl = true,
            };

            _mpLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 7.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(236, 246, 255),
                OutLine = true,
                OutLineColour = Color.FromArgb(245, 0, 0, 0),
                NotControl = true,
            };

            RefreshLabels();
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            if (_hpLabel == null || _mpLabel == null) return;
            _hpLabel.Visible = _showValues;
            _mpLabel.Visible = _showValues && !_hpOnly;
            _hpLabel.Text = _showPrefix ? $"HP {_hp}/{_maxHp}" : $"{_hp}/{_maxHp}";
            _mpLabel.Text = _showPrefix ? $"MP {_mp}/{_maxMp}" : $"{_mp}/{_maxMp}";

            float sy = Size.Height / 124f;
            int lw = Math.Max(20, Size.Width - 14);
            int lx = (Size.Width - lw) / 2;
            int cy = (int)MathF.Round(71f * sy);
            _hpLabel.Size = new Size(lw, 16);
            _mpLabel.Size = new Size(lw, 16);
            _hpLabel.Location = new Point(lx, _hpOnly ? cy - 8 : cy - 16);
            _mpLabel.Location = new Point(lx, cy + 1);
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            float sx = Size.Width / 104f;
            float sy = Size.Height / 124f;

            // 1. Smoked-obsidian empty glass dome behind the liquid
            UiKit.DrawPart(_theme, "orb_back", x, y, Size.Width, Size.Height, useLinear: true);

            // 2. Dynamic bottom-up ruby/sapphire liquid sphere centered at (52, 71) inside the bezel
            string orbPart = _hpOnly ? "orb_hp_only" : "orb_hpmp";
            if (UiKit.TryGetPart(_theme, orbPart, out var tex, out var fr, out var entry, out float scale))
            {
                int orbLogicalW = entry.LogicalW; // 82
                int orbLogicalH = entry.LogicalH; // 82
                float padX = 52f - orbLogicalW * 0.5f; // 11
                float padY = 71f - orbLogicalH * 0.5f; // 30
                int splitX = orbLogicalW / 2;

                float hpRatio = Math.Clamp((float)_hp / Math.Max(1, _maxHp), 0f, 1f);
                int hpH = (int)MathF.Round(orbLogicalH * hpRatio);
                if (hpH > 0)
                {
                    int srcTop = orbLogicalH - hpH;
                    int srcW = _hpOnly ? orbLogicalW : splitX;
                    var srcRect = new Microsoft.Xna.Framework.Rectangle(
                        fr.X,
                        fr.Y + (int)MathF.Round(srcTop * scale),
                        Math.Clamp((int)MathF.Round(srcW * scale), 1, fr.Width),
                        Math.Clamp((int)MathF.Round(hpH * scale), 1, fr.Height));
                    var dstRect = new Microsoft.Xna.Framework.Rectangle(
                        x + (int)MathF.Round(padX * sx),
                        y + (int)MathF.Round((padY + srcTop) * sy),
                        Math.Max(1, (int)MathF.Round(srcW * sx)),
                        Math.Max(1, (int)MathF.Round(hpH * sy)));
                    DXManager.DrawAtlas(tex, srcRect, dstRect, Color.White, 1f, useLinear: true);
                }

                if (!_hpOnly)
                {
                    float mpRatio = Math.Clamp((float)_mp / Math.Max(1, _maxMp), 0f, 1f);
                    int mpH = (int)MathF.Round(orbLogicalH * mpRatio);
                    if (mpH > 0)
                    {
                        int srcTop = orbLogicalH - mpH;
                        int srcW = Math.Max(1, orbLogicalW - splitX);
                        var srcRect = new Microsoft.Xna.Framework.Rectangle(
                            fr.X + (int)MathF.Round(splitX * scale),
                            fr.Y + (int)MathF.Round(srcTop * scale),
                            Math.Clamp((int)MathF.Round(srcW * scale), 1, fr.Width),
                            Math.Clamp((int)MathF.Round(mpH * scale), 1, fr.Height));
                        var dstRect = new Microsoft.Xna.Framework.Rectangle(
                            x + (int)MathF.Round((padX + splitX) * sx),
                            y + (int)MathF.Round((padY + srcTop) * sy),
                            Math.Max(1, (int)MathF.Round(srcW * sx)),
                            Math.Max(1, (int)MathF.Round(mpH * sy)));
                        DXManager.DrawAtlas(tex, srcRect, dstRect, Color.White, 1f, useLinear: true);
                    }

                    // Crisp warm-gold vertical center seam separating HP and MP halves
                    int divX = x + (int)MathF.Round(52f * sx);
                    int divTop = y + (int)MathF.Round(34f * sy);
                    int divH = Math.Max(1, (int)MathF.Round(75f * sy));
                    DXManager.FillRect(new Rectangle(divX, divTop, 1, divH), Color.FromArgb(220, 178, 152, 84));
                }
            }

            // 3. Foreground fiery golden Dragon-Crest + sculpted 3D gold bezel sealing the glass edge
            UiKit.DrawPart(_theme, "orb_frame", x, y, Size.Width, Size.Height, useLinear: true);

            base.DrawControl();
        }
    }

    public enum MirHudIconKind
    {
        Character,
        Inventory,
        Skills,
        Quests,
        Options,
        ShopMedallion,
        MenuMedallion,
    }

    /// <summary>
    /// Authentic Mir2 HUD icon button (square sapphire toolbar glyphs <c>Prguse#1900-1914</c>
    /// or circular gold-rimmed medallions <c>Prguse#826-828</c> / <c>#1960-1962</c>), scalable
    /// for both desktop HUD strips and touch-friendly mobile action clusters.
    /// </summary>
    public class MirHudIconButton : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private MirHudIconKind _kind = MirHudIconKind.Character;
        private bool _hover;
        private bool _pressed;
        private bool _forcedState;

        public UiThemeKind Theme { get => _theme; set { _theme = value; Redraw(); } }

        public MirHudIconKind Kind
        {
            get => _kind;
            set
            {
                _kind = value;
                bool isMedallion = value == MirHudIconKind.ShopMedallion || value == MirHudIconKind.MenuMedallion;
                Sound = isMedallion ? SoundList.ButtonC : SoundList.ButtonA;
                Redraw();
            }
        }

        public void ForcePreviewState(bool hover, bool pressed)
        {
            _forcedState = true;
            _hover = hover;
            _pressed = pressed;
            Redraw();
        }

        public MirHudIconButton()
        {
            Size = new Size(22, 22);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Sound = SoundList.ButtonA;
        }

        protected override void OnMouseEnter() { base.OnMouseEnter(); if (!_forcedState) { _hover = true; Redraw(); } }
        protected override void OnMouseLeave() { base.OnMouseLeave(); if (!_forcedState) { _hover = false; _pressed = false; Redraw(); } }
        public override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (!_forcedState && Enabled) { _pressed = true; Redraw(); } }
        public override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (!_forcedState) { _pressed = false; Redraw(); } }

        private string ResolvePart()
        {
            string prefix = _kind switch
            {
                MirHudIconKind.Inventory => "hud_btn_bag",
                MirHudIconKind.Skills => "hud_btn_skill",
                MirHudIconKind.Quests => "hud_btn_quest",
                MirHudIconKind.Options => "hud_btn_opt",
                MirHudIconKind.ShopMedallion => "hud_med_shop",
                MirHudIconKind.MenuMedallion => "hud_med_menu",
                _ => "hud_btn_char",
            };
            string state = _pressed ? "pressed" : (_hover ? "hover" : "normal");
            return $"{prefix}_{state}";
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            UiKit.DrawPart(_theme, ResolvePart(), DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, useLinear: true);
            base.DrawControl();
        }
    }

    public enum MirStatBadgeKind
    {
        Weight,
        Gold,
        Credit,
    }

    /// <summary>
    /// Compact Mir2 HUD status pill pairing an authentic circular bronze-rimmed icon
    /// (<c>ico_weight</c> pouch, <c>ico_gold</c> coins from <c>Prguse#1</c>, or <c>ico_credit</c>
    /// sapphire crystal yuanbao from <c>Title#749</c>) with a gold-rimmed recessed numeric readout
    /// (supports single value or split primary | secondary columns).
    /// </summary>
    public class MirStatBadge : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private MirStatBadgeKind _kind = MirStatBadgeKind.Gold;
        private bool _bold;
        private readonly MirLabel _primaryLabel;
        private readonly MirLabel _secondaryLabel;

        public UiThemeKind Theme { get => _theme; set { _theme = value; Redraw(); } }
        public MirStatBadgeKind Kind { get => _kind; set { _kind = value; Redraw(); } }

        public Color PrimaryColour
        {
            get => _primaryLabel.ForeColour;
            set { _primaryLabel.ForeColour = value; Redraw(); }
        }

        public bool Bold
        {
            get => _bold;
            set
            {
                _bold = value;
                _primaryLabel.Font = new Font(Settings.FontName, 8F, value ? FontStyle.Bold : FontStyle.Regular);
                Redraw();
            }
        }

        public string Text
        {
            get => _primaryLabel.Text;
            set { _primaryLabel.Text = value ?? string.Empty; LayoutLabels(); Redraw(); }
        }

        public string SecondaryText
        {
            get => _secondaryLabel.Text;
            set
            {
                _secondaryLabel.Text = value ?? string.Empty;
                _secondaryLabel.Visible = !string.IsNullOrEmpty(value);
                LayoutLabels();
                Redraw();
            }
        }

        public MirStatBadge()
        {
            Size = new Size(124, 19);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;

            _primaryLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 8F, FontStyle.Regular),
                ForeColour = Color.FromArgb(242, 236, 224),
                OutLine = true,
                NotControl = true,
            };

            _secondaryLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                Font = new Font(Settings.FontName, 8F, FontStyle.Regular),
                ForeColour = Color.FromArgb(242, 236, 224),
                OutLine = true,
                NotControl = true,
                Visible = false,
            };

            LayoutLabels();
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            LayoutLabels();
        }

        private void LayoutLabels()
        {
            if (_primaryLabel == null || _secondaryLabel == null) return;
            int icoD = Math.Max(16, Size.Height);
            int textX = icoD + 4;
            int availW = Math.Max(10, Size.Width - textX - 4);
            if (_secondaryLabel.Visible)
            {
                int secW = Math.Clamp(availW / 3, 24, 38);
                _primaryLabel.Location = new Point(textX, 0);
                _primaryLabel.Size = new Size(Math.Max(8, availW - secW - 4), Size.Height);
                _secondaryLabel.Location = new Point(Size.Width - secW - 2, 0);
                _secondaryLabel.Size = new Size(secW, Size.Height);
            }
            else
            {
                _primaryLabel.Location = new Point(textX, 0);
                _primaryLabel.Size = new Size(availW, Size.Height);
            }
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            int icoD = Math.Max(16, Size.Height);

            // Recessed dark bronze-gold pill behind the right side of the circular icon
            int pillX = x + icoD / 2;
            int pillW = Math.Max(12, Size.Width - icoD / 2);
            int pillH = Math.Max(14, Size.Height - 2);
            int pillY = y + (Size.Height - pillH) / 2;
            var pillRect = new Rectangle(pillX, pillY, pillW, pillH);

            DXManager.FillRect(pillRect, Color.FromArgb(232, 18, 10, 7));
            DXManager.StrokeRect(pillRect, Color.FromArgb(235, 162, 134, 68), 1);

            if (_secondaryLabel.Visible)
            {
                int divX = _secondaryLabel.DisplayLocation.X - 3;
                DXManager.FillRect(new Rectangle(divX, pillY + 1, 1, pillH - 2), Color.FromArgb(190, 146, 118, 58));
            }

            string icoPart = _kind switch
            {
                MirStatBadgeKind.Weight => "ico_weight",
                MirStatBadgeKind.Credit => "ico_credit",
                _ => "ico_gold",
            };
            UiKit.DrawPart(_theme, icoPart, x, y + (Size.Height - icoD) / 2, icoD, icoD, useLinear: true);

            base.DrawControl();
        }
    }

    /// <summary>
    /// Reusable dark-bronze selectable row/card (<c>inset</c> idle, warm gold <c>input_focus</c>
    /// highlight when <see cref="Selected"/> or hovered). Shared across Skill, Shop, Quest, Mail,
    /// Guild, Social, and Market lists.
    /// </summary>
    public class MirHighlightCard : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private bool _selected;
        private bool _empty;
        private bool _hoverable = true;

        public UiThemeKind Theme { get => _theme; set { _theme = value; Redraw(); } }
        public bool Selected { get => _selected; set { _selected = value; Redraw(); } }
        public bool Empty { get => _empty; set { _empty = value; Redraw(); } }
        public bool Hoverable { get => _hoverable; set { _hoverable = value; Redraw(); } }

        public MirHighlightCard()
        {
            BackColour = Color.Transparent;
            DrawControlTexture = false;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            bool hovered = _hoverable && (MouseControl == this || (MouseControl != null && MouseControl.Parent == this));
            UiKit.DrawNineSlice(_theme, _selected ? "input_focus" : "inset", x, y, Size.Width, Size.Height, opacity: _empty ? 0.65f : 1f);
            if (_selected)
            {
                DXManager.FillRect(
                    new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)),
                    Color.FromArgb(62, 168, 124, 46));
            }
            else if (hovered)
            {
                DXManager.FillRect(
                    new Rectangle(x + 3, y + 3, Math.Max(1, Size.Width - 6), Math.Max(1, Size.Height - 6)),
                    Color.FromArgb(34, 152, 118, 56));
            }
            base.DrawControl();
        }
    }

    /// <summary>
    /// Renders an equipped Mir2 character paperdoll (<c>paperdoll_male/female</c> +
    /// <see cref="Libraries.StateItems"/> Armour/Wings, Weapon, and Helmet or Hair) inside a
    /// recessed warm-lit golden alcove. Shared by <c>CharacterDialog</c> and <c>InspectDialog</c>.
    /// </summary>
    public class MirPaperdollStage : MirControl
    {
        public UiThemeKind Theme { get; set; } = UiKit.DefaultTheme;
        public bool Female { get; set; }
        public bool HideHelmet { get; set; }
        public MirClass CharacterClass { get; set; } = MirClass.Warrior;
        public int ArmourImage { get; set; } = -1;
        public int ArmourEffect { get; set; }
        public int WeaponImage { get; set; } = -1;
        public int WeaponEffect { get; set; }
        public int HelmetImage { get; set; } = -1;
        public int HairIndex { get; set; } = 1;

        public MirPaperdollStage()
        {
            BackColour = Color.Transparent;
            DrawControlTexture = false;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            UiKit.DrawNineSlice(Theme, "inset", x, y, Size.Width, Size.Height);

            // Warm golden alcove spotlight behind the equipped paperdoll
            int cx = x + Size.Width / 2;
            int cy = y + Size.Height / 2 - 14;
            int maxW = Math.Max(20, Size.Width - 104);
            int maxH = Math.Max(20, Size.Height - 104);
            for (int step = 5; step >= 1; step--)
            {
                float frac = step / 5f;
                int rw = (int)(maxW * frac);
                int rh = (int)(maxH * frac);
                byte alpha = (byte)(16 + (6 - step) * 8);
                DXManager.FillRect(new Rectangle(cx - rw / 2, cy - rh / 2, rw, rh), Color.FromArgb(alpha, 152, 114, 62));
            }

            // StateItems offsets assume base body sits at origin+(88,160) (96x166)
            int bodyX = cx - 48;
            int bodyY = y + Math.Max(34, (Size.Height - 196) / 2);
            var origin = new Point(bodyX - 88, bodyY - 160);

            UiKit.DrawPart(Theme, Female ? "paperdoll_female" : "paperdoll_male", bodyX, bodyY, 96, 166, useLinear: true);

            if (Libraries.StateItems != null)
            {
                if (ArmourImage >= 0)
                {
                    if (ArmourEffect > 0)
                    {
                        int wingOffset = ArmourEffect == 1 ? 2 : 4;
                        int genderOffset = Female ? 1 : 0;
                        Libraries.Prguse2?.DrawBlend(1200 + wingOffset + genderOffset, origin, Color.White, true, 1F);
                    }
                    Libraries.StateItems.Draw(ArmourImage, origin, Color.White, true, 1F);
                }

                if (WeaponImage >= 0)
                    Libraries.StateItems.Draw(WeaponImage, origin, Color.White, true, 1F);

                if (HelmetImage >= 0 && !HideHelmet)
                {
                    Libraries.StateItems.Draw(HelmetImage, origin, Color.White, true, 1F);
                }
                else
                {
                    int hair = 441 + HairIndex + (CharacterClass == MirClass.Assassin ? 20 : 0) + (Female ? 40 : 0);
                    int offX = CharacterClass == MirClass.Assassin ? (Female ? 4 : 6) : 0;
                    int offY = CharacterClass == MirClass.Assassin ? (Female ? 18 : 25) : 0;
                    Libraries.Prguse?.Draw(hair, new Point(origin.X + offX, origin.Y + offY), Color.White, true, 1F);
                }
            }

            base.DrawControl();
        }
    }

    /// <summary>
    /// Renders an atlas sprite centered (or scale-to-fit) inside an optional inset/spotlight container.
    /// </summary>
    public class MirSpriteBox : MirControl
    {
        public MLibrary Library;
        public int Index = -1;
        public bool ScaleToFit;
        public bool AllowUpscale;
        public float Pad = 4f;
        public bool DrawInsetBg;
        public bool DrawSpotlight;
        public UiThemeKind Theme = UiKit.DefaultTheme;

        public MirSpriteBox()
        {
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            if (DrawInsetBg)
                UiKit.DrawNineSlice(Theme, "inset", x, y, Size.Width, Size.Height);

            if (DrawSpotlight)
            {
                int cx = x + Size.Width / 2;
                int cy = y + Size.Height / 2;
                int maxW = Math.Max(20, Size.Width - 28);
                int maxH = Math.Max(20, Size.Height - 48);
                for (int step = 5; step >= 1; step--)
                {
                    float frac = step / 5f;
                    int rw = (int)(maxW * frac);
                    int rh = (int)(maxH * frac);
                    byte alpha = (byte)(18 + (6 - step) * 9);
                    DXManager.FillRect(
                        new Rectangle(cx - rw / 2, cy - rh / 2, rw, rh),
                        Color.FromArgb(alpha, 152, 114, 62));
                }
            }

            if (Library != null && Index >= 0)
            {
                if (ScaleToFit && Library.TryGetAtlasFrameRegion(Index, out var tex, out var fr, out float sc))
                {
                    float lw = fr.Width / sc;
                    float lh = fr.Height / sc;
                    float fit = Math.Min((Size.Width - Pad * 2) / Math.Max(1f, lw), (Size.Height - Pad * 2) / Math.Max(1f, lh));
                    if (!AllowUpscale) fit = Math.Min(fit, 1.0f);
                    int dw = Math.Max(1, (int)MathF.Round(lw * fit));
                    int dh = Math.Max(1, (int)MathF.Round(lh * fit));
                    int dx = x + (Size.Width - dw) / 2;
                    int dy = y + (Size.Height - dh) / 2;
                    DXManager.DrawAtlas(tex, fr, new Microsoft.Xna.Framework.Rectangle(dx, dy, dw, dh), Color.White, 1f, useLinear: true);
                }
                else
                {
                    var sz = Library.GetTrueSize(Index);
                    int dx = x + (Size.Width - sz.Width) / 2;
                    int dy = y + (Size.Height - sz.Height) / 2;
                    Library.Draw(Index, new Point(dx, dy), Color.White, false, 1F);
                }
            }
            base.DrawControl();
        }
    }

    /// <summary>
    /// Renders a single <see cref="UiKit"/> atlas part (e.g., class emblem <c>cls_warrior</c>)
    /// optionally mounted inside a recessed 9-slice medallion frame.
    /// </summary>
    public class MirUiKitPartBox : MirControl
    {
        public UiThemeKind Theme { get; set; } = UiKit.DefaultTheme;
        public string Part { get; set; }
        public bool DrawMedallionBg { get; set; }

        public MirUiKitPartBox()
        {
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            int x = DisplayLocation.X;
            int y = DisplayLocation.Y;
            if (DrawMedallionBg)
            {
                UiKit.DrawNineSlice(Theme, "inset", x, y, Size.Width, Size.Height);
                int pad = 6;
                if (!string.IsNullOrEmpty(Part))
                    UiKit.DrawPart(Theme, Part, x + pad, y + pad, Math.Max(1, Size.Width - pad * 2), Math.Max(1, Size.Height - pad * 2), useLinear: true);
            }
            else if (!string.IsNullOrEmpty(Part))
            {
                UiKit.DrawPart(Theme, Part, x, y, Size.Width, Size.Height, useLinear: true);
            }
            base.DrawControl();
        }
    }
}
