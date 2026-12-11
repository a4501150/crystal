using Client.MirSounds;
using Client.MirUi;

namespace Client.MirControls
{
    public class MirButton : MirImageControl
    {
        private bool _useUiKit;
        private MirButtonVariant _uiKitVariant = MirButtonVariant.Standard;
        private bool _uiKitSelected;
        private bool _uiKitActive;
        private bool _uiKitCloseButton;
        private MirHudIconKind? _uiKitHudIcon;

        public UiThemeKind UiKitTheme { get; set; } = UiKit.DefaultTheme;

        public MirHudIconKind? UiKitHudIcon
        {
            get => _uiKitHudIcon;
            set
            {
                _uiKitHudIcon = value;
                if (value.HasValue)
                {
                    _useUiKit = true;
                    DrawImage = false;
                    DrawControlTexture = false;
                    BackColour = Color.Transparent;
                }
                Redraw();
            }
        }

        public bool UseUiKit
        {
            get => _useUiKit;
            set
            {
                _useUiKit = value;
                if (value)
                {
                    DrawImage = false;
                    DrawControlTexture = false;
                    BackColour = Color.Transparent;
                    ConfigureUiKitLabel();
                }
                Redraw();
            }
        }

        public MirButtonVariant UiKitVariant
        {
            get => _uiKitVariant;
            set
            {
                _uiKitVariant = value;
                if (_useUiKit) ConfigureUiKitLabel();
                Redraw();
            }
        }

        public bool UiKitSelected
        {
            get => _uiKitSelected;
            set { _uiKitSelected = value; if (_useUiKit) ConfigureUiKitLabel(); Redraw(); }
        }

        public bool UiKitActive
        {
            get => _uiKitActive;
            set { _uiKitActive = value; if (_useUiKit) ConfigureUiKitLabel(); Redraw(); }
        }

        public bool UiKitCloseButton
        {
            get => _uiKitCloseButton;
            set
            {
                _uiKitCloseButton = value;
                if (value) _useUiKit = true;
                if (_useUiKit) ConfigureUiKitLabel();
                Redraw();
            }
        }

        private void ConfigureUiKitLabel()
        {
            if (_label == null || _label.IsDisposed) return;
            _label.AutoSize = false;
            _label.Size = Size;
            _label.Location = Point.Empty;
            _label.BackColour = Color.Transparent;
            _label.DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            _label.OutLine = true;
            _label.OutLineColour = Color.FromArgb(220, 8, 6, 4);
            float fontSize = _uiKitVariant == MirButtonVariant.Slim ? 7.5F : (_uiKitVariant == MirButtonVariant.Hero ? 9.5F : 8.5F);
            _label.Font = new Font(Settings.FontName, fontSize, FontStyle.Bold);
            _label.Visible = !_uiKitCloseButton && !string.IsNullOrEmpty(_label.Text);
        }
        #region Font Colour
        public virtual Color FontColour
        {
            get
            {
                if (_label != null && !_label.IsDisposed)
                    return _label.ForeColour;
                return Color.Empty;
            }
            set
            {
                if (_label != null && !_label.IsDisposed)
                    _label.ForeColour = value;
            }
        }
        #endregion

        #region Hover Index
        private int _hoverIndex;
        public int HoverIndex
        {
            get { return _hoverIndex; }
            set
            {
                if (_hoverIndex == value)
                    return;
                _hoverIndex = value;
                OnHoverIndexChanged();
            }
        }
        public event EventHandler HoverIndexChanged;
        private void OnHoverIndexChanged()
        {
            if (HoverIndexChanged != null)
                HoverIndexChanged.Invoke(this, EventArgs.Empty);
        }
        #endregion

        #region Index
        public override int Index
        {
            get
            {
                if (!Enabled)
                    return _disabledIndex >= 0 ? _disabledIndex : base.Index;

                if (_pressedIndex >= 0 && ActiveControl == this && MouseControl == this)
                    return _pressedIndex;

                if (_hoverIndex >= 0 && MouseControl == this)
                    return _hoverIndex;

                return base.Index;
            }
            set { base.Index = value; }
        }
        #endregion

        #region Label
        protected MirLabel _label;
        #endregion

        #region CenterText
        protected bool _center;
        public virtual bool CenterText
        {
            get
            {
                return _center;
            }
            set
            {
                _center = value;
                if (_center)
                {
                    _label.Size = Size;
                    _label.DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
                }
                else
                    _label.AutoSize = true;
            }
        }
        #endregion

        #region Pressed Index
        private int _pressedIndex;
        public int PressedIndex
        {
            set
            {
                if (_pressedIndex == value)
                    return;
                _pressedIndex = value;
                OnPressedIndexChanged();
            }
            get { return _pressedIndex; }
        }

        public event EventHandler PressedIndexChanged;
        private void OnPressedIndexChanged()
        {
            if (PressedIndexChanged != null)
                PressedIndexChanged.Invoke(this, EventArgs.Empty);
        }
        #endregion

        #region Disabled Index
        private int _disabledIndex;
        public int DisabledIndex
        {
            set
            {
                if (_disabledIndex == value)
                    return;
                _disabledIndex = value;
                OnDisabledIndexChanged();
            }
            get { return _disabledIndex; }
        }

        public event EventHandler DisabledIndexChanged;
        private void OnDisabledIndexChanged()
        {
            if (DisabledIndexChanged != null)
                DisabledIndexChanged.Invoke(this, EventArgs.Empty);
        }
        #endregion

        #region Size
        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();

            if (_label != null && !_label.IsDisposed)
                _label.Size = Size;
        }
        #endregion

        #region Text
        public virtual string Text
        {
            set
            {
                if (_label == null || _label.IsDisposed)
                    return;
                _label.Text = value;
                _label.Visible = !string.IsNullOrEmpty(value);
            }
        }
        #endregion

        public bool OnlyDrawWhenActive;

        public MirButton()
        {
            HoverIndex = -1;
            PressedIndex = -1;
            DisabledIndex = -1;
            Sound = SoundList.ButtonB;

            _label = new MirLabel
                {
                    NotControl = true,
                    Parent = this,
                    //Font = new Font("Constantia", 8, FontStyle.Italic),
                    //OutLine = true,
                    //OutLineColour = Color.FromArgb(255, 70, 50, 30),
                };
        }

        protected internal override void DrawControl()
        {
            if (OnlyDrawWhenActive && ActiveControl != this && MouseControl != this)
                return;

            if (_useUiKit)
            {
                if (!Visible) return;
                bool hover = MouseControl == this;
                bool pressed = ActiveControl == this && MouseControl == this;
                int x = DisplayLocation.X;
                int y = DisplayLocation.Y;

                if (_uiKitCloseButton)
                {
                    string part = !Enabled ? "close_normal" : (pressed ? "close_pressed" : (hover ? "close_hover" : "close_normal"));
                    UiKit.DrawPart(UiKitTheme, part, x, y, Size.Width, Size.Height, useLinear: true);
                    return;
                }

                if (_uiKitHudIcon.HasValue)
                {
                    string prefix = _uiKitHudIcon.Value switch
                    {
                        MirHudIconKind.Inventory => "hud_btn_bag",
                        MirHudIconKind.Skills => "hud_btn_skill",
                        MirHudIconKind.Quests => "hud_btn_quest",
                        MirHudIconKind.Options => "hud_btn_opt",
                        MirHudIconKind.ShopMedallion => "hud_med_shop",
                        MirHudIconKind.MenuMedallion => "hud_med_menu",
                        _ => "hud_btn_char",
                    };
                    string state = !Enabled ? "normal" : (pressed ? "pressed" : (hover ? "hover" : "normal"));
                    UiKit.DrawPart(UiKitTheme, $"{prefix}_{state}", x, y, Size.Width, Size.Height, useLinear: true);
                    return;
                }

                string btnPart;
                if (!Enabled)
                {
                    btnPart = _uiKitVariant == MirButtonVariant.Hero ? "btn_hero_normal" : "btn_disabled";
                }
                else if (_uiKitVariant == MirButtonVariant.Hero)
                {
                    btnPart = pressed ? "btn_hero_pressed" : ((hover || _uiKitSelected) ? "btn_hero_hover" : "btn_hero_normal");
                }
                else if (_uiKitVariant == MirButtonVariant.Slim)
                {
                    btnPart = pressed ? "btn_slim_pressed" : ((hover || _uiKitSelected) ? "btn_slim_hover" : "btn_slim_normal");
                }
                else if (_uiKitVariant == MirButtonVariant.Accent || _uiKitActive)
                {
                    btnPart = pressed ? "btn_accent_pressed" : (hover ? "btn_accent_hover" : "btn_accent_normal");
                }
                else
                {
                    btnPart = pressed ? "btn_pressed" : ((hover || _uiKitSelected) ? "btn_hover" : "btn_normal");
                }

                UiKit.DrawThreeSliceH(UiKitTheme, btnPart, x, y, Size.Width, Size.Height,
                    opacity: !Enabled && _uiKitVariant == MirButtonVariant.Hero ? 0.55f : 1f);

                if (_label != null && !_label.IsDisposed)
                {
                    _label.Location = pressed ? new Point(0, 1) : Point.Empty;
                    _label.ForeColour = !Enabled
                        ? Color.FromArgb(132, 128, 118)
                        : (_uiKitActive || _uiKitVariant == MirButtonVariant.Accent
                            ? Color.FromArgb(255, 240, 210)
                            : (hover || _uiKitSelected ? Color.FromArgb(255, 246, 212) : Color.FromArgb(242, 224, 178)));
                }
                return;
            }

            base.DrawControl();
        }

        protected override void Highlight()
        {
            Redraw();
            base.Highlight();
        }
        protected override void Activate()
        {
            Redraw();
            base.Activate();
        }
        protected override void Dehighlight()
        {
            Redraw();
            base.Dehighlight();
        }
        protected override void Deactivate()
        {
            Redraw();
            base.Deactivate();
        }


        #region Disposable
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposing) return;

            HoverIndexChanged = null;
            _hoverIndex = 0;

            if (_label != null && !_label.IsDisposed)
                _label.Dispose();
            _label = null;

            PressedIndexChanged = null;
            _pressedIndex = 0;

            DisabledIndexChanged = null;
            _disabledIndex = 0;
        }
        #endregion
    }
}
