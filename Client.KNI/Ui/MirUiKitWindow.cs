using System;
using System.Drawing;
using Client.MirControls;
using Client.MirGraphics;
using Client.MirSounds;

namespace Client.MirUi
{
    /// <summary>
    /// Shared <c>UiKit</c> window chrome &amp; control skinning adapters that allow existing
    /// <see cref="MirImageControl"/> dialogs to render with full 2x Retina 15-slice bronze
    /// frames while preserving every public field, event handler, and <c>MirImageControl</c>
    /// inheritance contract expected by <c>GameScene</c>, <c>DebugServer</c>, and <c>UiDemoData</c>.
    /// </summary>
    public static class UiKitSkin
    {
        public static readonly Color GoldTitleColour = Color.FromArgb(245, 224, 174);
        public static readonly Color WarmBodyColour = Color.FromArgb(232, 228, 218);
        public static readonly Color MutedLabelColour = Color.FromArgb(176, 178, 186);
        public static readonly Color GoldValueColour = Color.FromArgb(255, 224, 118);
        public static readonly Color CreditValueColour = Color.FromArgb(166, 226, 255);
        public static readonly Color PositiveColour = Color.FromArgb(132, 236, 152);
        public static readonly Color DangerColour = Color.FromArgb(255, 118, 108);

        public static bool IsChinese() =>
            string.Equals(Settings.Language, "Chinese", StringComparison.OrdinalIgnoreCase);

        public static string L(string zh, string en) => IsChinese() ? zh : en;

        /// <summary>
        /// Converts a <see cref="MirImageControl"/> dialog into a 15-slice <c>UiKit</c> window
        /// rendered directly on the backbuffer (<c>DrawImage = false</c>). Returns the computed
        /// layout bounds (<c>Header</c>, <c>Content</c>, <c>Footer</c>) and creates an optional
        /// title label.
        /// </summary>
        public static WindowLayoutRects ApplyWindow(
            MirImageControl dialog,
            int width,
            int height,
            string title,
            out MirLabel titleLabel,
            WindowFooterStyle footer = WindowFooterStyle.HeavyBar,
            bool showWatermark = true,
            bool showHeader = true,
            bool centerTitle = true,
            UiThemeKind theme = UiThemeKind.OrnateBronze)
        {
            dialog.DrawImage = false;
            dialog.DrawControlTexture = false;
            dialog.BackColour = Color.Transparent;
            dialog.Size = new Size(width, height);

            dialog.BeforeDraw += (o, e) =>
            {
                if (!dialog.Visible) return;
                UiKit.DrawWindowFrame(theme, dialog.DisplayLocation.X, dialog.DisplayLocation.Y,
                    dialog.Size.Width, dialog.Size.Height, footer, showWatermark, showHeader);
            };

            var layout = UiKit.GetWindowLayout(theme, width, height, footer, showHeader);

            if (showHeader && !string.IsNullOrEmpty(title))
            {
                int sideInset = centerTitle ? 32 : 16;
                titleLabel = new MirLabel
                {
                    Parent = dialog,
                    AutoSize = false,
                    Location = new Point(sideInset, 4),
                    Size = new Size(Math.Max(40, width - sideInset * 2), Math.Max(18, layout.Header.Height)),
                    BackColour = Color.Transparent,
                    DrawFormat = (centerTitle ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter,
                    Font = new Font(Settings.FontName, 9.5F, FontStyle.Bold),
                    ForeColour = GoldTitleColour,
                    OutLine = true,
                    OutLineColour = Color.FromArgb(230, 8, 6, 4),
                    NotControl = true,
                    Text = title,
                };
            }
            else
            {
                titleLabel = null;
            }

            return layout;
        }

        /// <summary>
        /// Creates a <see cref="MirButton"/> configured with the authentic 2x <c>UiKit</c> close X
        /// glyph anchored to the top-right header corner of a window.
        /// </summary>
        public static MirButton CreateCloseButton(MirControl parent, int windowWidth, Action onClick = null)
        {
            var btn = new MirButton
            {
                Parent = parent,
                UseUiKit = true,
                UiKitCloseButton = true,
                Size = new Size(20, 20),
                Location = new Point(windowWidth - 28, 5),
                Sound = SoundList.ButtonA,
            };
            if (onClick != null)
                btn.Click += (o, e) => onClick();
            return btn;
        }

        /// <summary>
        /// Creates a <see cref="MirButton"/> skinned with 3-slice <c>UiKit</c> bronze/accent/hero/slim
        /// art while preserving exact <see cref="MirButton"/> type compatibility for existing fields.
        /// </summary>
        public static MirButton CreateButton(
            MirControl parent,
            Point location,
            Size size,
            string text,
            MirButtonVariant variant = MirButtonVariant.Standard,
            Action onClick = null)
        {
            var btn = new MirButton
            {
                Parent = parent,
                UseUiKit = true,
                UiKitVariant = variant,
                Location = location,
                Size = size,
                Text = text,
                Sound = variant == MirButtonVariant.Hero ? SoundList.ButtonC : SoundList.ButtonA,
            };
            if (onClick != null)
                btn.Click += (o, e) => onClick();
            return btn;
        }

        /// <summary>
        /// Applies 3-slice <c>UiKit</c> styling onto an already constructed <see cref="MirButton"/>.
        /// </summary>
        public static MirButton SkinButton(
            MirButton btn,
            Point location,
            Size size,
            string text,
            MirButtonVariant variant = MirButtonVariant.Standard)
        {
            btn.UseUiKit = true;
            btn.UiKitVariant = variant;
            btn.Location = location;
            btn.Size = size;
            btn.Text = text;
            return btn;
        }

        /// <summary>
        /// Creates a <see cref="MirCheckBox"/> rendered with crisp 2x <c>chk_off</c>/<c>chk_on</c>
        /// sprites and Retina outlined text.
        /// </summary>
        public static MirCheckBox CreateCheckBox(MirControl parent, Point location, Size size, string text, bool isChecked = false)
        {
            return new MirCheckBox
            {
                Parent = parent,
                UseUiKit = true,
                Location = location,
                Size = size,
                LabelText = text,
                Checked = isChecked,
                Sound = SoundList.ButtonA,
            };
        }

        /// <summary>
        /// Creates a recessed <see cref="MirInsetBox"/> wrapping a real <see cref="MirTextBox"/>
        /// for native macOS IME text input while preserving the existing <see cref="MirTextBox"/> field.
        /// </summary>
        public static MirTextBox CreateInputBox(
            MirControl parent,
            Point location,
            Size size,
            out MirInsetBox frame,
            int maxLength = 50,
            bool password = false)
        {
            frame = new MirInsetBox
            {
                Parent = parent,
                Location = location,
                Size = size,
                NotControl = true,
            };

            var tb = new MirTextBox
            {
                Parent = parent,
                Location = new Point(location.X + 6, location.Y + Math.Max(2, (size.Height - 16) / 2)),
                Size = new Size(Math.Max(20, size.Width - 12), Math.Max(16, size.Height - 4)),
                BackColour = Color.Transparent,
                ForeColour = Color.FromArgb(246, 240, 224),
                Font = new Font(Settings.FontName, 8.5F),
                MaxLength = maxLength,
                Password = password,
                CanLoseFocus = true,
            };
            return tb;
        }

        /// <summary>
        /// Draws a subtle recessed dark-bronze pill box (useful for list headers, status chips, and cards).
        /// </summary>
        public static void DrawListRow(Rectangle rect, bool selected, bool hovered)
        {
            if (selected)
            {
                DXManager.FillRect(rect, Color.FromArgb(148, 86, 62, 24));
                DXManager.StrokeRect(rect, Color.FromArgb(230, 218, 178, 92), 1);
            }
            else if (hovered)
            {
                DXManager.FillRect(rect, Color.FromArgb(92, 54, 42, 22));
                DXManager.StrokeRect(rect, Color.FromArgb(160, 146, 118, 66), 1);
            }
        }
    }
}
