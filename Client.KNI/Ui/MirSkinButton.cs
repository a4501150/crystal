using System;
using System.Drawing;
using Client.MirControls;
using Client.MirSounds;

namespace Client.MirUi
{
    public enum MirButtonVariant
    {
        /// <summary>Standard textured Mir2 button (Prguse2#920-921).</summary>
        Standard,
        /// <summary>Prominent ornate diamond-cap crest button (Title#841-843).</summary>
        Hero,
        /// <summary>Slim toolbar/chip button (Prguse2#434).</summary>
        Slim,
        /// <summary>Crimson/ruby metallic highlight button for active toggles, lock-in, or destructive actions.</summary>
        Accent,
    }

    /// <summary>
    /// Resizable 3-slice authentic Mir2 button with zero baked text — supports arbitrary width,
    /// crisp 2x Retina EN/ZH text, Normal/Hover/Pressed/Disabled/Active states, and live theme switching.
    /// </summary>
    public class MirSkinButton : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private MirButtonVariant _variant = MirButtonVariant.Standard;
        private bool _hover;
        private bool _pressed;
        private bool _active;
        private bool _selected;
        private bool _forcedState;
        private string _forcedPart;
        private readonly MirLabel _label;

        public UiThemeKind Theme
        {
            get => _theme;
            set { _theme = value; UpdateVisuals(); Redraw(); }
        }

        public MirButtonVariant Variant
        {
            get => _variant;
            set { _variant = value; UpdateVisuals(); Redraw(); }
        }

        public string Text
        {
            get => _label.Text;
            set { _label.Text = value ?? string.Empty; Redraw(); }
        }

        public Font Font
        {
            get => _label.Font;
            set { _label.Font = value; Redraw(); }
        }

        public bool Active
        {
            get => _active;
            set { _active = value; UpdateVisuals(); Redraw(); }
        }

        /// <summary>Lit raised state (uses hover metallic sheen without turning crimson Accent — ideal for active tab/mode buttons).</summary>
        public bool Selected
        {
            get => _selected;
            set { _selected = value; UpdateVisuals(); Redraw(); }
        }

        /// <summary>For component gallery state previews only (pins normal/hover/pressed/disabled look).</summary>
        public void ForcePreviewState(bool hover, bool pressed, bool disabled = false)
        {
            _forcedState = true;
            _hover = hover;
            _pressed = pressed;
            Enabled = !disabled;
            _forcedPart = null;
            UpdateVisuals();
        }

        public MirSkinButton()
        {
            Size = new Size(96, 24);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Sound = SoundList.ButtonA;

            _label = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(242, 224, 178),
                OutLine = true,
                OutLineColour = Color.FromArgb(220, 8, 6, 4),
                NotControl = true,
            };
            LayoutLabel();
            UpdateVisuals();
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            LayoutLabel();
        }

        protected override void OnEnabledChanged()
        {
            base.OnEnabledChanged();
            UpdateVisuals();
        }

        protected override void OnMouseEnter()
        {
            base.OnMouseEnter();
            if (!_forcedState) { _hover = true; UpdateVisuals(); Redraw(); }
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            if (!_forcedState) { _hover = false; _pressed = false; UpdateVisuals(); Redraw(); }
        }

        public override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!_forcedState && Enabled) { _pressed = true; UpdateVisuals(); Redraw(); }
        }

        public override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_forcedState) { _pressed = false; UpdateVisuals(); Redraw(); }
        }

        private void LayoutLabel()
        {
            if (_label == null) return;
            int padX = Size.Width <= 28 ? 0 : 4;
            int yOff = _pressed ? 1 : 0;
            _label.Location = new Point(padX, yOff);
            _label.Size = new Size(Math.Max(4, Size.Width - padX * 2), Math.Max(4, Size.Height));
        }

        private void UpdateVisuals()
        {
            if (_label == null) return;
            LayoutLabel();
            if (!Enabled)
            {
                _label.ForeColour = Color.FromArgb(145, 142, 136);
                return;
            }
            if (_variant == MirButtonVariant.Accent || _active)
            {
                _label.ForeColour = _hover
                    ? Color.FromArgb(255, 246, 206)
                    : Color.FromArgb(255, 226, 172);
                return;
            }
            _label.ForeColour = (_hover || _selected)
                ? Color.FromArgb(255, 238, 166)
                : Color.FromArgb(228, 208, 166);
        }

        private string ResolvePart()
        {
            if (_forcedPart != null) return _forcedPart;
            if (!Enabled) return "btn_disabled";

            MirButtonVariant eff = (_active && _variant == MirButtonVariant.Standard)
                ? MirButtonVariant.Accent
                : _variant;
            bool lit = _hover || _selected;

            return eff switch
            {
                MirButtonVariant.Hero => _pressed ? "btn_hero_pressed" : (lit ? "btn_hero_hover" : "btn_hero_normal"),
                MirButtonVariant.Slim => _pressed ? "btn_slim_pressed" : (lit ? "btn_slim_hover" : "btn_slim_normal"),
                MirButtonVariant.Accent => _pressed ? "btn_accent_pressed" : (lit ? "btn_accent_hover" : "btn_accent_normal"),
                _ => _pressed ? "btn_pressed" : (lit ? "btn_hover" : "btn_normal"),
            };
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            string part = ResolvePart();
            UiKit.DrawThreeSliceH(_theme, part, DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            base.DrawControl();
        }
    }
}
