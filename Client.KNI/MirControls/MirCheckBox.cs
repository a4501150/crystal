using Client.MirSounds;
using Client.MirUi;

namespace Client.MirControls
{
    public class MirCheckBox : MirButton
    {
        protected internal override void DrawControl()
        {
            if (UseUiKit)
            {
                if (!Visible) return;
                int x = DisplayLocation.X;
                int y = DisplayLocation.Y;
                int box = Math.Min(16, Math.Max(14, Size.Height - 2));
                int by = y + (Size.Height - box) / 2;
                UiKit.DrawPart(UiKitTheme, Checked ? "chk_on" : "chk_off", x, by, box, box, useLinear: true);
                if (_label != null && !_label.IsDisposed)
                {
                    _label.Location = new Point(box + 5, Math.Max(0, (Size.Height - _label.Size.Height) / 2));
                    _label.ForeColour = !Enabled ? Color.FromArgb(132, 130, 124) : (MouseControl == this ? Color.FromArgb(255, 242, 198) : Color.FromArgb(228, 222, 206));
                    _label.OutLine = true;
                }
                return;
            }
            base.DrawControl();
        }

        #region TickedIndex
        private int _tickedIndex;
        public int TickedIndex
        {
            get { return _tickedIndex; }
            set { _tickedIndex = value; }
        }
        #endregion

        #region UnTickedIndex
        private int _untickedIndex;
        public int UnTickedIndex
        {
            get { return _untickedIndex; }
            set { _untickedIndex = value; }
        }
        #endregion

        #region Checked
        private bool _checked;
        public bool Checked
        {
            get { return _checked; }
            set { _checked = value; Index = value ? TickedIndex : UnTickedIndex; Redraw(); }
        }
        #endregion

        #region Label
        private new MirLabel _label;
        #endregion

        #region CenterText
        private new bool _center;
        public bool CenterLabelText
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

        #region LabelText
        public string LabelText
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

        public MirCheckBox()
        {
            TickedIndex = -1;
            UnTickedIndex = -1;
            Index = -1;
            HoverIndex = -1;
            PressedIndex = -1;
            DisabledIndex = -1;
            Sound = SoundList.ButtonB;
            Click += MirCheckBox_Click;

            _label = new MirLabel
            {
                AutoSize = true,
                NotControl = true,
                Location = new Point(15, -2),
                Parent = this
            };
        }

        private void MirCheckBox_Click(object sender, EventArgs e)
        {
            Checked = !Checked;
            if (Checked) Index = TickedIndex;
            else Index = UnTickedIndex;
            Redraw();
        }
    }
}
