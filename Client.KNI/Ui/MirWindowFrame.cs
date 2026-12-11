using System;
using System.Drawing;
using Client.MirControls;
using Client.MirSounds;

namespace Client.MirUi
{
    /// <summary>
    /// Modular, arbitrarily resizable Mir2 ornate window container backed by the compiled 2x
    /// <see cref="UiKit"/> atlas (15-slice: Header Bar + Seamless Side Rails + Optional Heavy Footer
    /// or Slim Bottom + Seamless Oiled Leather + Optional Anchored Watermark Decals).
    ///
    /// Provides automatic layout regions (<see cref="HeaderBounds"/>, <see cref="ContentBounds"/>,
    /// <see cref="FooterBounds"/>), built-in title label, and optional authentic close button.
    /// </summary>
    public class MirWindowFrame : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private WindowFooterStyle _footerStyle = WindowFooterStyle.HeavyBar;
        private bool _showHeader = true;
        private bool _showWatermark = true;
        private bool _showCloseButton = true;
        private bool _centerTitle = true;

        private readonly MirLabel _titleLabel;
        private readonly CloseGlyphButton _closeButton;

        public event EventHandler CloseClicked;

        public UiThemeKind Theme
        {
            get => _theme;
            set
            {
                if (_theme == value) return;
                _theme = value;
                _closeButton.Theme = value;
                UpdateChromeLayout();
                Redraw();
            }
        }

        public WindowFooterStyle FooterStyle
        {
            get => _footerStyle;
            set
            {
                if (_footerStyle == value) return;
                _footerStyle = value;
                UpdateChromeLayout();
                Redraw();
            }
        }

        public bool ShowHeader
        {
            get => _showHeader;
            set
            {
                if (_showHeader == value) return;
                _showHeader = value;
                UpdateChromeLayout();
                Redraw();
            }
        }

        public bool ShowWatermark
        {
            get => _showWatermark;
            set { _showWatermark = value; Redraw(); }
        }

        public bool ShowCloseButton
        {
            get => _showCloseButton;
            set
            {
                _showCloseButton = value;
                UpdateChromeLayout();
                Redraw();
            }
        }

        public bool CenterTitle
        {
            get => _centerTitle;
            set
            {
                _centerTitle = value;
                _titleLabel.DrawFormat = value
                    ? (TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter)
                    : (TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                Redraw();
            }
        }

        public string Title
        {
            get => _titleLabel.Text;
            set
            {
                _titleLabel.Text = value ?? string.Empty;
                _titleLabel.Visible = _showHeader && !string.IsNullOrEmpty(value);
                Redraw();
            }
        }

        public Color TitleColour
        {
            get => _titleLabel.ForeColour;
            set { _titleLabel.ForeColour = value; Redraw(); }
        }

        public float FrameOpacity { get; set; } = 1f;

        public WindowLayoutRects LayoutRects =>
            UiKit.GetWindowLayout(_theme, Size.Width, Size.Height, _footerStyle, _showHeader);

        public Rectangle HeaderBounds => LayoutRects.Header;
        public Rectangle ContentBounds => LayoutRects.Content;
        public Rectangle FooterBounds => LayoutRects.Footer;

        public MirWindowFrame()
        {
            Size = new Size(316, 466);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Movable = true;
            Sort = true;

            _titleLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 9.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(244, 224, 174),
                OutLine = true,
                OutLineColour = Color.FromArgb(220, 10, 8, 6),
                NotControl = true,
                Visible = false,
            };

            _closeButton = new CloseGlyphButton
            {
                Parent = this,
                Theme = _theme,
                Visible = true,
            };
            _closeButton.Click += (o, e) =>
            {
                if (CloseClicked != null) CloseClicked.Invoke(this, e);
                else Hide();
            };

            UpdateChromeLayout();
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            UpdateChromeLayout();
        }

        private void UpdateChromeLayout()
        {
            if (_titleLabel == null || _closeButton == null) return;
            var layout = LayoutRects;
            var m = UiKit.GetMetrics(_theme);

            _closeButton.Visible = _showHeader && _showCloseButton && Size.Width >= 72;
            _closeButton.Location = new Point(Size.Width - _closeButton.Size.Width - 6, 4);

            int titleRightPad = _closeButton.Visible ? (_closeButton.Size.Width + 10) : 6;
            int titleLeftPad = _centerTitle ? titleRightPad : (m.SideBorderWidth + 6);
            int titleW = Math.Max(16, Size.Width - titleLeftPad - titleRightPad);
            _titleLabel.Location = new Point(titleLeftPad, 4);
            _titleLabel.Size = new Size(titleW, Math.Max(18, m.HeaderHeight - 12));
            _titleLabel.Visible = _showHeader && !string.IsNullOrEmpty(_titleLabel.Text);
            _titleLabel.ForeColour = Color.FromArgb(244, 224, 174);
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            UiKit.DrawWindowFrame(_theme, DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height,
                _footerStyle, _showWatermark, _showHeader, FrameOpacity);
            base.DrawControl();
        }

        private sealed class CloseGlyphButton : MirControl
        {
            private bool _hover;
            private bool _pressed;
            public UiThemeKind Theme { get; set; } = UiKit.DefaultTheme;

            public CloseGlyphButton()
            {
                Size = new Size(24, 21);
                BackColour = Color.Transparent;
                DrawControlTexture = false;
                Sound = SoundList.ButtonC;
            }

            protected override void OnMouseEnter() { base.OnMouseEnter(); _hover = true; Redraw(); }
            protected override void OnMouseLeave() { base.OnMouseLeave(); _hover = false; _pressed = false; Redraw(); }
            public override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = true; Redraw(); }
            public override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Redraw(); }

            protected internal override void DrawControl()
            {
                if (!Visible) return;
                string part = _pressed ? "close_pressed" : (_hover ? "close_hover" : "close_normal");
                UiKit.DrawPart(Theme, part, DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
                base.DrawControl();
            }
        }
    }
}
