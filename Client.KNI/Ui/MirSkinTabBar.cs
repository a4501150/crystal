using System;
using System.Collections.Generic;
using System.Drawing;
using Client.MirControls;
using Client.MirSounds;

namespace Client.MirUi
{
    /// <summary>
    /// Single 3-slice Mir2 tab item (<c>Prguse2#922/#921</c>).
    /// </summary>
    public class MirSkinTab : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private bool _selected;
        private bool _hover;
        private readonly MirLabel _label;

        public UiThemeKind Theme
        {
            get => _theme;
            set { _theme = value; UpdateColors(); Redraw(); }
        }

        public bool Selected
        {
            get => _selected;
            set { _selected = value; UpdateColors(); Redraw(); }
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

        public MirSkinTab()
        {
            Size = new Size(84, 22);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
            Sound = SoundList.ButtonA;

            _label = new MirLabel
            {
                Parent = this,
                AutoSize = false,
                Location = new Point(4, 0),
                Size = new Size(76, 22),
                BackColour = Color.Transparent,
                DrawFormat = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter,
                Font = new Font(Settings.FontName, 8F, FontStyle.Bold),
                OutLine = true,
                NotControl = true,
            };
            UpdateColors();
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            if (_label != null)
            {
                _label.Location = new Point(4, 0);
                _label.Size = new Size(Math.Max(4, Size.Width - 8), Size.Height);
            }
        }

        protected override void OnMouseEnter() { base.OnMouseEnter(); _hover = true; UpdateColors(); Redraw(); }
        protected override void OnMouseLeave() { base.OnMouseLeave(); _hover = false; UpdateColors(); Redraw(); }

        private void UpdateColors()
        {
            if (_label == null) return;
            if (_selected)
                _label.ForeColour = Color.FromArgb(255, 236, 168);
            else if (_hover)
                _label.ForeColour = Color.FromArgb(228, 226, 218);
            else
                _label.ForeColour = Color.FromArgb(174, 164, 146);
        }

        protected internal override void DrawControl()
        {
            if (!Visible) return;
            string part = _selected ? "tab_active" : (_hover ? "tab_hover" : "tab_inactive");
            UiKit.DrawThreeSliceH(_theme, part, DisplayLocation.X, DisplayLocation.Y, Size.Width, Size.Height);
            base.DrawControl();
        }
    }

    /// <summary>
    /// Horizontal strip of equal-width <see cref="MirSkinTab"/> items with automatic selection management.
    /// </summary>
    public class MirSkinTabBar : MirControl
    {
        private UiThemeKind _theme = UiKit.DefaultTheme;
        private readonly List<MirSkinTab> _tabs = new List<MirSkinTab>();
        private int _selectedIndex;

        public int Gap { get; set; } = 3;
        public event EventHandler<int> SelectedChanged;

        public UiThemeKind Theme
        {
            get => _theme;
            set
            {
                _theme = value;
                foreach (var t in _tabs) t.Theme = value;
                Redraw();
            }
        }

        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                if (_tabs.Count == 0) { _selectedIndex = 0; return; }
                int clamped = Math.Clamp(value, 0, _tabs.Count - 1);
                if (_selectedIndex == clamped && _tabs[clamped].Selected) return;
                _selectedIndex = clamped;
                for (int i = 0; i < _tabs.Count; i++)
                    _tabs[i].Selected = (i == _selectedIndex);
                SelectedChanged?.Invoke(this, _selectedIndex);
                Redraw();
            }
        }

        public IReadOnlyList<MirSkinTab> Tabs => _tabs;

        public MirSkinTabBar()
        {
            Size = new Size(220, 23);
            BackColour = Color.Transparent;
            DrawControlTexture = false;
        }

        public void SetTabs(params string[] labels)
        {
            foreach (var t in _tabs) t.Dispose();
            _tabs.Clear();

            if (labels == null || labels.Length == 0) return;
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var tab = new MirSkinTab
                {
                    Parent = this,
                    Theme = _theme,
                    Text = labels[i],
                    Selected = (i == 0),
                };
                tab.Click += (o, e) => SelectedIndex = idx;
                _tabs.Add(tab);
            }
            _selectedIndex = 0;
            LayoutTabs();
        }

        public void SetTabText(int index, string text)
        {
            if (index >= 0 && index < _tabs.Count)
                _tabs[index].Text = text;
        }

        protected override void OnSizeChanged()
        {
            base.OnSizeChanged();
            LayoutTabs();
        }

        private void LayoutTabs()
        {
            if (_tabs.Count == 0) return;
            int totalGap = Gap * (_tabs.Count - 1);
            int eachW = Math.Max(20, (Size.Width - totalGap) / _tabs.Count);
            int x = 0;
            for (int i = 0; i < _tabs.Count; i++)
            {
                int w = (i == _tabs.Count - 1) ? Math.Max(20, Size.Width - x) : eachW;
                _tabs[i].Location = new Point(x, 0);
                _tabs[i].Size = new Size(w, Size.Height);
                x += w + Gap;
            }
        }
    }
}
