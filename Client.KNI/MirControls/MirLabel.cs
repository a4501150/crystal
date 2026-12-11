using System.Drawing;
using Client.MirGraphics;
using SlimDX.Direct3D9;
using Font = System.Drawing.Font;

namespace Client.MirControls
{
    public class MirLabel : MirControl
    {
        #region Auto Size
        private bool _autoSize;
        public bool AutoSize
        {
            get { return _autoSize; }
            set
            {
                if (_autoSize == value)
                    return;
                _autoSize = value;
                OnAutoSizeChanged(EventArgs.Empty);
            }
        }
        public event EventHandler AutoSizeChanged;
        private void OnAutoSizeChanged(EventArgs e)
        {
            TextureValid = false;
            GetSize();
            if (AutoSizeChanged != null)
                AutoSizeChanged.Invoke(this, e);
        }
        #endregion

        #region DrawFormat
        private TextFormatFlags _drawFormat;
        public TextFormatFlags DrawFormat
        {
            get { return _drawFormat; }
            set
            {
                _drawFormat = value;
                OnDrawFormatChanged(EventArgs.Empty);
            }
        }
        public event EventHandler DrawFormatChanged;
        private void OnDrawFormatChanged(EventArgs e)
        {
            TextureValid = false;

            if (DrawFormatChanged != null)
                DrawFormatChanged.Invoke(this, e);
        }
        #endregion

        #region Font
        private Font _font;
        public Font Font
        {
            get { return _font; }
            set
            {
                _font = ScaleFont(value);
                OnFontChanged(EventArgs.Empty);
            }
        }
        public event EventHandler FontChanged;
        private void OnFontChanged(EventArgs e)
        {
            TextureValid = false;

            GetSize();

            if (FontChanged != null)
                FontChanged.Invoke(this, e);
        }
        #endregion

        #region Out Line
        private bool _outLine;
        public bool OutLine
        {
            get { return _outLine; }
            set
            {
                if (_outLine == value)
                    return;
                _outLine = value;
                OnOutLineChanged(EventArgs.Empty);
            }
        }
        public event EventHandler OutLineChanged;
        private void OnOutLineChanged(EventArgs e)
        {
            TextureValid = false;
            GetSize();
            
            if (OutLineChanged != null)
                OutLineChanged.Invoke(this, e);
        }
        #endregion

        #region Out Line Colour
        private Color _outLineColour;
        public Color OutLineColour
        {
            get { return _outLineColour; }
            set
            {
                if (_outLineColour == value)
                    return;
                _outLineColour = value;
                OnOutLineColourChanged();
            }
        }
        public event EventHandler OutLineColourChanged;
        private void OnOutLineColourChanged()
        {
            TextureValid = false;

            if (OutLineColourChanged != null)
                OutLineColourChanged.Invoke(this, EventArgs.Empty);
        }
        #endregion

        #region Size

        private void GetSize()
        {
            if (!AutoSize)
                return;

            if (string.IsNullOrEmpty(_text))
                Size = Size.Empty;
            else
            {
                Size = TextRenderer.MeasureText(CMain.Graphics, Text, Font);
                //Size = new Size(Size.Width, Size.Height + 5);

                if (OutLine && Size != Size.Empty)
                    Size = new Size(Size.Width + 2, Size.Height + 2);
            }
        }
        #endregion

        #region Label
        private string _text;
        public string Text
        {
            get { return _text; }
            set
            {
                if (_text == value)
                    return;

                _text = value;
                OnTextChanged(EventArgs.Empty);
            }
        }
        public event EventHandler TextChanged;
        private void OnTextChanged(EventArgs e)
        {
            DrawControlTexture = !string.IsNullOrEmpty(Text);
            TextureValid = false;
            Redraw();

            GetSize();

            if (TextChanged != null)
                TextChanged.Invoke(this, e);
        }
        #endregion

        public MirLabel()
        {
            DrawControlTexture = true;
            _drawFormat = TextFormatFlags.WordBreak;

            _font = ScaleFont(new Font(Settings.FontName, 8F));
            _outLine = true;
            _outLineColour = Color.Black; 
            _text = string.Empty;

        }
        
        protected override void CreateTexture()
        {
            if (string.IsNullOrEmpty(Text))
                return;

            if (Size.Width == 0 || Size.Height == 0)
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

                if (OutLine)
                {
                    int iw = Math.Max(1, Size.Width - 2);
                    int ih = Math.Max(1, Size.Height - 2);
                    if (graphics.Scale > 1.1f)
                    {
                        TextRenderer.DrawText(graphics, Text, Font, new Rectangle(0, 0, iw, ih), OutLineColour, DrawFormat);
                        TextRenderer.DrawText(graphics, Text, Font, new Rectangle(2, 0, iw, ih), OutLineColour, DrawFormat);
                        TextRenderer.DrawText(graphics, Text, Font, new Rectangle(0, 2, iw, ih), OutLineColour, DrawFormat);
                        TextRenderer.DrawText(graphics, Text, Font, new Rectangle(2, 2, iw, ih), OutLineColour, DrawFormat);
                    }
                    TextRenderer.DrawText(graphics, Text, Font, new Rectangle(1, 0, iw, ih), OutLineColour, DrawFormat);
                    TextRenderer.DrawText(graphics, Text, Font, new Rectangle(0, 1, iw, ih), OutLineColour, DrawFormat);
                    TextRenderer.DrawText(graphics, Text, Font, new Rectangle(2, 1, iw, ih), OutLineColour, DrawFormat);
                    TextRenderer.DrawText(graphics, Text, Font, new Rectangle(1, 2, iw, ih), OutLineColour, DrawFormat);
                    TextRenderer.DrawText(graphics, Text, Font, new Rectangle(1, 1, iw, ih), ForeColour, DrawFormat);
                }
                else
                    TextRenderer.DrawText(graphics, Text, Font, new Rectangle(1, 0, Math.Max(1, Size.Width - 1), Size.Height), ForeColour, DrawFormat);

                bool centerH = (DrawFormat & TextFormatFlags.HorizontalCenter) != 0;
                bool centerV = (DrawFormat & TextFormatFlags.VerticalCenter) != 0;
                if ((centerH || centerV) && BackColour.A == 0 && !Text.Contains('\n') && (DrawFormat & TextFormatFlags.WordBreak) == 0)
                    CenterRasterizedInk(graphics.Image, centerH, centerV);

                ControlTexture?.Dispose();
                ControlTexture = new Texture(graphics.ToTexture(DXManager.GraphicsDevice), graphics.Scale);
            }

            DXManager.Sprite.Flush();
            TextureValid = true;
        }

        /// <summary>
        /// Optically centers single-line rasterized text (including 8-direction outline and fallback
        /// font glyphs) inside its cached label texture using the actual non-transparent pixel bounds.
        /// Guarantees &lt;= 1 physical px horizontal/vertical symmetry on every small button and label.
        /// </summary>
        internal static void CenterRasterizedInk(SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32> img, bool centerH, bool centerV)
        {
            if (img == null || (!centerH && !centerV)) return;
            int w = img.Width, h = img.Height;
            int minX = w, maxX = -1, minY = h, maxY = -1;

            img.ProcessPixelRows(accessor =>
            {
                for (int y = 0; y < h; y++)
                {
                    var row = accessor.GetRowSpan(y);
                    for (int x = 0; x < w; x++)
                    {
                        if (row[x].A > 12)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
            });

            if (maxX < minX || maxY < minY) return;

            int inkW = maxX - minX + 1;
            int inkH = maxY - minY + 1;
            int dx = centerH ? ((w - inkW) / 2 - minX) : 0;
            int dy = centerV ? ((h - inkH) / 2 - minY) : 0;
            if (dx == 0 && dy == 0) return;

            var src = new SixLabors.ImageSharp.PixelFormats.Rgba32[w * h];
            img.CopyPixelDataTo(src);
            img.ProcessPixelRows(accessor =>
            {
                for (int y = 0; y < h; y++)
                {
                    var dstRow = accessor.GetRowSpan(y);
                    int sy = y - dy;
                    if (sy < 0 || sy >= h)
                    {
                        dstRow.Clear();
                        continue;
                    }
                    int srcRowOffset = sy * w;
                    for (int x = 0; x < w; x++)
                    {
                        int sx = x - dx;
                        dstRow[x] = (sx >= 0 && sx < w) ? src[srcRowOffset + sx] : default;
                    }
                }
            });
        }

        #region Disposable
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposing) return;
            
            AutoSizeChanged = null;
            _autoSize = false;

            DrawFormatChanged = null;
            _drawFormat = 0;

            FontChanged = null;
            if (_font != null)
            {
                _font.Dispose();
                _font = null;
            }

            OutLineChanged = null;
            _outLine = false;

            OutLineColourChanged = null;
            _outLineColour = Color.Empty;

            TextChanged = null;
            _text = null;
        }
        #endregion

    }
}
