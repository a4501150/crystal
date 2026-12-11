using System;
using System.Drawing;
using Client.MirControls;

namespace Client.MirUi
{
    public enum DividerOrientation
    {
        Horizontal,
        Vertical,
    }

    /// <summary>
    /// Recessed 9-slice dark well with authentic gold/steel inner rim — hosts list boxes,
    /// item grids, descriptions, stat blocks, or map viewports inside a <see cref="MirWindowFrame"/>.
    /// </summary>
    public class MirInsetBox : MirControl
    {
        public UiThemeKind Theme { get; set; } = UiKit.DefaultTheme;
        public float BoxOpacity { get; set; } = 1f;

        public Rectangle InnerBounds
        {
            get
            {
                int m = UiKit.GetMetrics(Theme).InsetMargin;
                return new Rectangle(m, m, Math.Max(0, Size.Width - m * 2), Math.Max(0, Size.Height - m * 2));
            }
        }

        public MirInsetBox()
        {
            Size = new Size(200, 120);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            UiKit.DrawNineSlice(Theme, "inset", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height, opacity: BoxOpacity);
            base.DrawControl();
        }
    }

    /// <summary>
    /// 3-slice ornate horizontal or vertical separator bar with tapered bevel end-caps.
    /// </summary>
    public class MirDivider : MirControl
    {
        public UiThemeKind Theme { get; set; } = UiKit.DefaultTheme;
        public DividerOrientation Orientation { get; set; } = DividerOrientation.Horizontal;

        public MirDivider()
        {
            Size = new Size(160, 6);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            if (Orientation == DividerOrientation.Horizontal)
                UiKit.DrawThreeSliceH(Theme, "divider_h", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            else
                UiKit.DrawThreeSliceV(Theme, "divider_v", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            base.DrawControl();
        }
    }

    /// <summary>
    /// 3-slice textured sub-header band for naming sections inside multi-zone panels.
    /// </summary>
    public class MirSectionHeader : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private readonly MirLabel _label;

        public UiThemeKind Theme
        {
            get => _theme;
            set
            {
                _theme = value;
                _label.ForeColour = Color.FromArgb(240, 214, 152);
                Redraw();
            }
        }

        public string Text
        {
            get => _label.Text;
            set { _label.Text = value ?? string.Empty; Redraw(); }
        }

        public TextFormatFlags DrawFormat
        {
            get => _label.DrawFormat;
            set { _label.DrawFormat = value; Redraw(); }
        }

        public MirSectionHeader()
        {
            Size = new Size(180, 22);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;

            _label = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(8, 1),
                Size = new Size(164, 20),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(240, 214, 152),
                OutLine = true,
                NotControl = true,
            };
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (_label != null)
            {
                _label.Location = new Point(8, 1);
                _label.Size = new Size(Math.Max(8, Size.Width - 16), Math.Max(8, Size.Height - 2));
            }
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            UiKit.DrawThreeSliceH(_theme, "section_bar", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            base.DrawControl();
        }
    }

    /// <summary>
    /// Compact 9-slice dark-gold / cobalt floating tooltip container.
    /// </summary>
    public class MirTooltipFrame : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private readonly MirLabel _titleLabel;
        private readonly MirLabel _bodyLabel;

        public UiThemeKind Theme
        {
            get => _theme;
            set
            {
                _theme = value;
                _titleLabel.ForeColour = Color.FromArgb(255, 224, 136);
                Redraw();
            }
        }

        public string Title
        {
            get => _titleLabel.Text;
            set { _titleLabel.Text = value ?? string.Empty; _titleLabel.Visible = !string.IsNullOrEmpty(value); LayoutLabels(); }
        }

        public string Body
        {
            get => _bodyLabel.Text;
            set { _bodyLabel.Text = value ?? string.Empty; LayoutLabels(); }
        }

        public MirTooltipFrame()
        {
            Size = new Size(200, 76);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            NotControl = true;

            _titleLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                Font = new Font(Settings.FontName, 8.5F, FontStyle.Bold),
                ForeColour = Color.FromArgb(255, 224, 136),
                OutLine = true,
                NotControl = true,
            };

            _bodyLabel = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.Top,
                Font = new Font(Settings.FontName, 8F),
                ForeColour = Color.FromArgb(228, 226, 218),
                OutLine = true,
                NotControl = true,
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
            if (_titleLabel == null || _bodyLabel == null) return;
            int pad = 10;
            int w = Math.Max(16, Size.Width - pad * 2);
            bool hasTitle = !string.IsNullOrEmpty(_titleLabel.Text);
            _titleLabel.Location = new Point(pad, 7);
            _titleLabel.Size = new Size(w, 18);
            int bodyY = hasTitle ? 26 : 8;
            _bodyLabel.Location = new Point(pad, bodyY);
            _bodyLabel.Size = new Size(w, Math.Max(16, Size.Height - bodyY - 8));
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            UiKit.DrawNineSlice(_theme, "tooltip", DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            base.DrawControl();
        }
    }
}
