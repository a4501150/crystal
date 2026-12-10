using Client.MirGraphics;
using Client.MirSounds;
using SlimDX.Direct3D9;
using Font = System.Drawing.Font;

namespace Client.MirControls
{
    public sealed class RichTextSpan
    {
        public string Text { get; set; } = string.Empty;
        public Color Color { get; set; } = Color.White;
        public Color? HoverColor { get; set; }
        public Color? PressedColor { get; set; }
        public bool UnderlineOnHover { get; set; }
        public int Sound { get; set; } = SoundList.None;
        public string LinkTag { get; set; }
        public Action OnClick { get; set; }
        public Action<Point> OnMouseEnter { get; set; }
        public Action OnMouseLeave { get; set; }

        public bool IsInteractive => OnClick != null || OnMouseEnter != null || OnMouseLeave != null;
    }

    /// <summary>
    /// Native single-pass inline rich-text line rendered at 2x Retina scale.
    /// Each span (plain text, coloured text, or clickable hyperlink) is laid out sequentially
    /// on a shared baseline and rasterized once in its own color—eliminating the legacy D3D9
    /// overlay-label hack and all text ghosting/misregistration permanently.
    /// </summary>
    public sealed class MirRichTextLine : MirControl
    {
        private readonly List<RichTextSpan> _spans = new List<RichTextSpan>();
        private readonly List<(float X, float Width)> _layout = new List<(float X, float Width)>();

        private Font _font;
        private bool _outLine = true;
        private Color _outLineColour = Color.Black;
        private int _hoveredIndex = -1;
        private int _pressedIndex = -1;
        private bool _hasInteractive;

        public bool CatchLineClick { get; set; }
        public Action<string> OnLineClick { get; set; }

        public Font Font
        {
            get => _font;
            set
            {
                _font = ScaleFont(value);
                RebuildLayout();
            }
        }

        public bool OutLine
        {
            get => _outLine;
            set
            {
                if (_outLine == value) return;
                _outLine = value;
                RebuildLayout();
            }
        }

        public Color OutLineColour
        {
            get => _outLineColour;
            set
            {
                if (_outLineColour == value) return;
                _outLineColour = value;
                TextureValid = false;
            }
        }

        public string PlainText { get; private set; } = string.Empty;

        public IReadOnlyList<RichTextSpan> Spans => _spans;

        public MirRichTextLine()
        {
            DrawControlTexture = true;
            BackColour = Color.Transparent;
            _font = ScaleFont(new Font(Settings.FontName, 9F));
        }

        public void SetSpans(IEnumerable<RichTextSpan> spans)
        {
            ClearHover();
            _spans.Clear();
            if (spans != null)
            {
                foreach (var s in spans)
                {
                    if (s != null && !string.IsNullOrEmpty(s.Text))
                        _spans.Add(s);
                }
            }

            PlainText = string.Concat(_spans.Select(s => s.Text));
            _hasInteractive = _spans.Any(s => s.IsInteractive);
            NotControl = !_hasInteractive && !CatchLineClick;
            DrawControlTexture = _spans.Count > 0;
            RebuildLayout();
        }

        private void RebuildLayout()
        {
            _layout.Clear();
            float cursor = _outLine ? 1f : 0f;
            foreach (var span in _spans)
            {
                float adv = TextRenderer.MeasureAdvance(span.Text, _font);
                _layout.Add((cursor, adv));
                cursor += adv;
            }

            TextureValid = false;
            Redraw();
        }

        public IReadOnlyList<(int Index, string Text, Rectangle Bounds)> GetInteractiveSpans()
        {
            var result = new List<(int, string, Rectangle)>();
            for (int i = 0; i < _spans.Count && i < _layout.Count; i++)
            {
                if (!_spans[i].IsInteractive) continue;
                var (sx, sw) = _layout[i];
                result.Add((i, _spans[i].Text, new Rectangle((int)MathF.Floor(sx), 0, Math.Max(1, (int)MathF.Ceiling(sw)), Size.Height)));
            }
            return result;
        }

        public bool TriggerSpanClick(int spanIndex)
        {
            if (spanIndex < 0 || spanIndex >= _spans.Count)
                return false;
            var span = _spans[spanIndex];
            if (span.OnClick == null) return false;
            if (span.Sound != SoundList.None)
                SoundManager.PlaySound(span.Sound);
            span.OnClick.Invoke();
            return true;
        }

        private int HitTestInteractiveSpan(Point screenPoint)
        {
            if (!_hasInteractive) return -1;
            int localX = screenPoint.X - DisplayLocation.X;
            int localY = screenPoint.Y - DisplayLocation.Y;
            if (localY < 0 || localY >= Size.Height) return -1;

            for (int i = 0; i < _spans.Count && i < _layout.Count; i++)
            {
                if (!_spans[i].IsInteractive) continue;
                var (sx, sw) = _layout[i];
                if (localX >= sx - 1f && localX <= sx + sw + 1f)
                    return i;
            }
            return -1;
        }

        public override bool IsMouseOver(Point p)
        {
            if (!base.IsMouseOver(p))
                return false;

            if (CatchLineClick)
                return true;

            return HitTestInteractiveSpan(p) >= 0;
        }

        public override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateHover(new Point(e.X, e.Y));
        }

        protected override void OnMouseLeave()
        {
            base.OnMouseLeave();
            ClearHover();
            _pressedIndex = -1;
        }

        public override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            int hit = HitTestInteractiveSpan(new Point(e.X, e.Y));
            if (hit != _pressedIndex)
            {
                _pressedIndex = hit;
                TextureValid = false;
            }
        }

        public override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressedIndex != -1)
            {
                _pressedIndex = -1;
                TextureValid = false;
            }
        }

        public override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            int hit = HitTestInteractiveSpan(new Point(e.X, e.Y));
            if (hit >= 0)
            {
                TriggerSpanClick(hit);
                return;
            }

            if (CatchLineClick)
                OnLineClick?.Invoke(PlainText);
        }

        private void UpdateHover(Point screenPoint)
        {
            int hit = HitTestInteractiveSpan(screenPoint);
            if (hit == _hoveredIndex)
                return;

            if (_hoveredIndex >= 0 && _hoveredIndex < _spans.Count)
                _spans[_hoveredIndex].OnMouseLeave?.Invoke();

            _hoveredIndex = hit;

            if (_hoveredIndex >= 0 && _hoveredIndex < _spans.Count)
            {
                var (sx, _) = _layout[_hoveredIndex];
                var anchor = new Point(DisplayLocation.X + (int)MathF.Round(sx), DisplayLocation.Y);
                _spans[_hoveredIndex].OnMouseEnter?.Invoke(anchor);
            }

            TextureValid = false;
        }

        private void ClearHover()
        {
            if (_hoveredIndex >= 0 && _hoveredIndex < _spans.Count)
                _spans[_hoveredIndex].OnMouseLeave?.Invoke();
            if (_hoveredIndex != -1)
            {
                _hoveredIndex = -1;
                TextureValid = false;
            }
        }

        protected override void CreateTexture()
        {
            if (_spans.Count == 0 || Size.Width <= 0 || Size.Height <= 0)
                return;

            if (TextureSize != Size)
                DisposeTexture();

            if (ControlTexture == null || ControlTexture.Disposed)
            {
                DXManager.ControlList.Add(this);
                TextureSize = Size;
            }

            using (Graphics graphics = new Graphics(Size.Width, Size.Height, DXManager.DpiScale))
            {
                graphics.Clear(BackColour);

                int innerH = _outLine ? Math.Max(1, Size.Height - 2) : Size.Height;
                float baseY = TextRenderer.GetLineOriginY(_font, innerH, out float underlineY);
                float yOffset = _outLine ? 1f : 0f;

                for (int i = 0; i < _spans.Count && i < _layout.Count; i++)
                {
                    var span = _spans[i];
                    var (sx, sw) = _layout[i];

                    Color activeColor = span.Color;
                    if (i == _pressedIndex && span.PressedColor.HasValue)
                        activeColor = span.PressedColor.Value;
                    else if (i == _hoveredIndex && span.HoverColor.HasValue)
                        activeColor = span.HoverColor.Value;

                    if (_outLine)
                    {
                        if (graphics.Scale > 1.1f)
                        {
                            TextRenderer.DrawSpan(graphics, span.Text, _font, sx - 1f, baseY + yOffset - 1f, _outLineColour);
                            TextRenderer.DrawSpan(graphics, span.Text, _font, sx + 1f, baseY + yOffset - 1f, _outLineColour);
                            TextRenderer.DrawSpan(graphics, span.Text, _font, sx - 1f, baseY + yOffset + 1f, _outLineColour);
                            TextRenderer.DrawSpan(graphics, span.Text, _font, sx + 1f, baseY + yOffset + 1f, _outLineColour);
                        }
                        TextRenderer.DrawSpan(graphics, span.Text, _font, sx, baseY + yOffset - 1f, _outLineColour);
                        TextRenderer.DrawSpan(graphics, span.Text, _font, sx - 1f, baseY + yOffset, _outLineColour);
                        TextRenderer.DrawSpan(graphics, span.Text, _font, sx + 1f, baseY + yOffset, _outLineColour);
                        TextRenderer.DrawSpan(graphics, span.Text, _font, sx, baseY + yOffset + 1f, _outLineColour);
                    }

                    TextRenderer.DrawSpan(graphics, span.Text, _font, sx, baseY + yOffset, activeColor);

                    if (i == _hoveredIndex && span.UnderlineOnHover && sw >= 2f)
                    {
                        int uy = Math.Clamp((int)MathF.Round(underlineY + yOffset), 0, Size.Height - 1);
                        graphics.FillRectangle(activeColor, (int)MathF.Floor(sx), uy, Math.Max(1, (int)MathF.Ceiling(sw)), 1);
                    }
                }

                ControlTexture?.Dispose();
                ControlTexture = new Texture(graphics.ToTexture(DXManager.GraphicsDevice), graphics.Scale);
            }

            TextureValid = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearHover();
                _spans.Clear();
                _layout.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
