using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;
using AssetCompiler;
using Client.MirControls;
using Client.MirUi;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;
using DrawingPoint = System.Drawing.Point;
using DrawingSize = System.Drawing.Size;

namespace Crystal.Tests;

public sealed class UiKitControlsTests
{
    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void CompiledChkOn_PreservesChkOffBronzeBoxRimAndAddsCheckmarkPixels()
    {
        string bronzeDir = Path.Combine(RepoRoot, "GameData", "Assets", "UiKit", "bronze");
        string offPath = Path.Combine(bronzeDir, "chk_off.png");
        string onPath = Path.Combine(bronzeDir, "chk_on.png");
        Assert.True(File.Exists(offPath), $"Missing {offPath}");
        Assert.True(File.Exists(onPath), $"Missing {onPath}");

        using var offImg = SixLabors.ImageSharp.Image.Load<Rgba32>(offPath);
        using var onImg = SixLabors.ImageSharp.Image.Load<Rgba32>(onPath);

        Assert.Equal(offImg.Width, onImg.Width);
        Assert.Equal(offImg.Height, onImg.Height);
        Assert.True(offImg.Width >= 24 && offImg.Height >= 24, "Expected 2x Retina checkbox dimensions");

        // 1. Outer bronze rim of chk_off must still be opaque in chk_on (never dropped when checked!)
        int offBorderOpaque = 0;
        int onBorderMatching = 0;
        for (int y = 0; y < offImg.Height; y++)
        for (int x = 0; x < offImg.Width; x++)
        {
            bool isRim = x <= 2 || y <= 2 || x >= offImg.Width - 3 || y >= offImg.Height - 3;
            if (!isRim) continue;
            var pOff = offImg[x, y];
            var pOn = onImg[x, y];
            if (pOff.A >= 128)
            {
                offBorderOpaque++;
                if (pOn.A >= 128)
                    onBorderMatching++;
            }
        }
        Assert.True(offBorderOpaque > 40, $"Expected opaque bronze rim pixels in chk_off, got {offBorderOpaque}");
        Assert.True(onBorderMatching >= (int)(offBorderOpaque * 0.90),
            $"chk_on lost bronze rim pixels: {onBorderMatching}/{offBorderOpaque}");

        // 2. Interior of chk_on must contain bright checkmark pixels that differ from chk_off
        int tickDiffPixels = 0;
        for (int y = 3; y < offImg.Height - 3; y++)
        for (int x = 3; x < offImg.Width - 3; x++)
        {
            var pOff = offImg[x, y];
            var pOn = onImg[x, y];
            int diff = Math.Abs(pOn.R - pOff.R) + Math.Abs(pOn.G - pOff.G) + Math.Abs(pOn.B - pOff.B);
            if (pOn.A >= 160 && diff >= 80 && (pOn.R > 120 || pOn.G > 120))
                tickDiffPixels++;
        }
        Assert.True(tickDiffPixels >= 20, $"Expected visible checkmark tick pixels inside chk_on, got {tickDiffPixels}");

        // 3. Verify compiled lossless WebP atlas packs both chk_off and chk_on cleanly
        string atlasDir = Path.Combine(RepoRoot, "GameData", "AssetsCompiled", "atlases", "UiKit");
        string uikitJsonPath = Path.Combine(atlasDir, "uikit.json");
        string atlasJsonPath = Path.Combine(atlasDir, "atlas.json");
        string pagePath = Path.Combine(atlasDir, "page_000.webp");
        Assert.True(File.Exists(uikitJsonPath));
        Assert.True(File.Exists(atlasJsonPath));
        Assert.True(File.Exists(pagePath));

        using var uikitDoc = JsonDocument.Parse(File.ReadAllText(uikitJsonPath));
        var parts = uikitDoc.RootElement.GetProperty("Parts");
        int offIndex = parts.GetProperty("bronze/chk_off").GetProperty("Index").GetInt32();
        int onIndex = parts.GetProperty("bronze/chk_on").GetProperty("Index").GetInt32();
        Assert.NotEqual(offIndex, onIndex);

        var (rgba, pw, ph) = WebPCodec.DecodeRgba(File.ReadAllBytes(pagePath));
        Assert.True(pw > 0 && ph > 0 && rgba.Length == pw * ph * 4);
    }

    [Fact]
    public void MirControl_FindMouseTarget_DescendsThroughNotControlInsetBoxToInteractiveChildren()
    {
        var window = new MirWindowFrame
        {
            Location = new DrawingPoint(100, 100),
            Size = new DrawingSize(400, 300),
            Visible = true,
        };

        var inset = new MirInsetBox
        {
            Parent = window,
            Location = new DrawingPoint(20, 40),
            Size = new DrawingSize(360, 220),
            NotControl = true,
            Visible = true,
        };

        var checkBox = new MirSkinCheckBox
        {
            Parent = inset,
            Location = new DrawingPoint(10, 10),
            Size = new DrawingSize(140, 20),
            Text = "Remember",
            Visible = true,
        };

        var button = new MirSkinButton
        {
            Parent = inset,
            Location = new DrawingPoint(10, 50),
            Size = new DrawingSize(100, 24),
            Text = "Submit",
            Visible = true,
        };

        var hiddenBtn = new MirSkinButton
        {
            Parent = inset,
            Location = new DrawingPoint(10, 50),
            Size = new DrawingSize(100, 24),
            Text = "Hidden",
            Visible = false,
        };

        // Click inside checkbox inside NotControl=true MirInsetBox -> resolves to checkBox
        var checkHit = window.FindMouseTarget(new DrawingPoint(100 + 20 + 15, 100 + 40 + 15));
        Assert.Same(checkBox, checkHit);

        // Click inside button (ignoring overlapping invisible hiddenBtn) -> resolves to button
        var btnHit = window.FindMouseTarget(new DrawingPoint(100 + 20 + 20, 100 + 40 + 60));
        Assert.Same(button, btnHit);

        // Click on empty space inside NotControl=true MirInsetBox -> must NOT return inset, falls back to window
        var emptyHit = window.FindMouseTarget(new DrawingPoint(100 + 20 + 300, 100 + 40 + 180));
        Assert.Same(window, emptyHit);
        Assert.NotSame(inset, emptyHit);

        _ = hiddenBtn;
        window.Dispose();
    }

    [Fact]
    public void MirTextBox_CaretPosition_UsesMeasureAdvanceAndShownDoesNotStealFocus()
    {
        // Initialize headless CMain stub without spinning up SDL2/NSWindow on a background thread
        if (Client.Program.Form == null)
        {
            var stub = (Client.CMain)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Client.CMain));
            var controlsField = typeof(Client.CMain).GetField("<Controls>k__BackingField",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            controlsField?.SetValue(stub, new ControlCollection());
            for (int i = 0; i < Client.CMain.Cursors.Length; i++)
                Client.CMain.Cursors[i] ??= new Cursor();
            Client.Program.Form = stub;
        }

        var win = new MirWindowFrame
        {
            Location = new DrawingPoint(50, 50),
            Size = new DrawingSize(400, 200),
            Visible = true,
        };

        var input1 = new MirSkinInput
        {
            Parent = win,
            Location = new DrawingPoint(20, 40),
            Size = new DrawingSize(240, 26),
            Visible = true,
        };
        var input2 = new MirSkinInput
        {
            Parent = win,
            Location = new DrawingPoint(20, 80),
            Size = new DrawingSize(240, 26),
            Visible = true,
        };

        // Pure input_normal/input_focus only: inner textbox never displays legacy WinForms Border
        Assert.False(input1.InnerTextBox.Border);
        Assert.False(input2.InnerTextBox.Border);

        // Explicitly focus input1, then trigger Shown on input2 -> input2 must NOT steal focus!
        input1.SetFocus();
        Assert.True(input1.InnerTextBox.TextBox.Focused);
        Assert.False(input2.InnerTextBox.TextBox.Focused);

        input2.InnerTextBox.Visible = false;
        input2.InnerTextBox.Visible = true;
        Assert.True(input1.InnerTextBox.TextBox.Focused);
        Assert.False(input2.InnerTextBox.TextBox.Focused);

        // Caret position checks: index 0 must stay at X == 0 even when text is non-empty!
        var tb = input1.InnerTextBox;
        tb.Text = "Hello ";
        tb.TextBox.SelectionStart = 0;
        var pos0 = tb.GetCaretPosition();
        Assert.Equal(0, pos0.X);

        tb.TextBox.SelectionStart = 3;
        var posMid = tb.GetCaretPosition();
        int advMid = (int)MathF.Round(TextRenderer.MeasureAdvance("Hel", tb.Font));
        Assert.Equal(advMid, posMid.X);
        Assert.True(posMid.X > pos0.X);

        tb.TextBox.SelectionStart = 5;
        var posBeforeSpace = tb.GetCaretPosition();

        // Trailing space must advance caret strictly beyond "Hello"
        tb.TextBox.SelectionStart = 6;
        var posAfterSpace = tb.GetCaretPosition();
        int advFull = (int)MathF.Round(TextRenderer.MeasureAdvance("Hello ", tb.Font));
        Assert.Equal(advFull, posAfterSpace.X);
        Assert.True(posAfterSpace.X > posBeforeSpace.X,
            $"Trailing space failed to advance caret: before={posBeforeSpace.X}, after={posAfterSpace.X}");

        // CJK text monotonic caret advance
        tb.Text = "战神无双";
        tb.TextBox.SelectionStart = 0;
        Assert.Equal(0, tb.GetCaretPosition().X);
        int prevX = 0;
        for (int i = 1; i <= tb.Text.Length; i++)
        {
            tb.TextBox.SelectionStart = i;
            int cx = tb.GetCaretPosition().X;
            Assert.True(cx > prevX, $"CJK caret did not advance at char {i}: prev={prevX}, cur={cx}");
            prevX = cx;
        }

        // Clicking inside MirSkinInput padding resolves to MirSkinInput via FindMouseTarget
        var insetHit = win.FindMouseTarget(new DrawingPoint(50 + 20 + 2, 50 + 40 + 13));
        Assert.Same(input1, insetHit);

        win.Dispose();
    }

    [Theory]
    [InlineData("EN", 36, 17, 7.5f)]
    [InlineData("−", 20, 17, 8.5f)]
    [InlineData("▾", 18, 18, 8.5f)]
    [InlineData("耐久", 44, 19, 8.5f)]
    [InlineData("×", 20, 17, 8.5f)]
    [InlineData("中文", 36, 17, 7.5f)]
    public void MirLabel_CenterRasterizedInk_AlignsOutlinedSmallButtonGlyphsToOnePhysicalPixel(
        string text, int boxW, int boxH, float fontSize)
    {
        var font = new System.Drawing.Font("Arial", fontSize, System.Drawing.FontStyle.Bold);
        using var g = new System.Drawing.Graphics(boxW, boxH, 2f);
        g.Clear(System.Drawing.Color.Transparent);

        int iw = Math.Max(1, boxW - 2);
        int ih = Math.Max(1, boxH - 2);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
        var outline = System.Drawing.Color.FromArgb(220, 8, 6, 4);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(0, 0, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(2, 0, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(0, 2, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(2, 2, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(1, 0, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(0, 1, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(2, 1, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(1, 2, iw, ih), outline, flags);
        TextRenderer.DrawText(g, text, font, new System.Drawing.Rectangle(1, 1, iw, ih), System.Drawing.Color.White, flags);

        MirLabel.CenterRasterizedInk(g.Image, centerH: true, centerV: true);

        int minX = g.Image.Width, maxX = -1, minY = g.Image.Height, maxY = -1;
        for (int y = 0; y < g.Image.Height; y++)
        for (int x = 0; x < g.Image.Width; x++)
        {
            if (g.Image[x, y].A > 12)
            {
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        Assert.True(maxX >= minX && maxY >= minY, $"Expected rendered ink pixels for '{text}'");
        int leftMargin = minX;
        int rightMargin = (g.Image.Width - 1) - maxX;
        int topMargin = minY;
        int bottomMargin = (g.Image.Height - 1) - maxY;

        Assert.True(Math.Abs(leftMargin - rightMargin) <= 1,
            $"Horizontal imbalance for '{text}' in {boxW}x{boxH}: left={leftMargin}px right={rightMargin}px (at 2x)");
        Assert.True(Math.Abs(topMargin - bottomMargin) <= 1,
            $"Vertical imbalance for '{text}' in {boxW}x{boxH}: top={topMargin}px bottom={bottomMargin}px (at 2x)");
    }

    [Fact]
    public void Settings_UiScale_DefaultsTo60PercentAndClampsSafely()
    {
        float saved = Client.Settings.UiScale;
        try
        {
            Assert.Equal(0.60f, Client.Settings.DefaultUiScale, 3);

            Client.Settings.UiScale = 0.20f;
            Assert.Equal(Client.Settings.MinUiScale, Client.Settings.UiScale, 3);

            Client.Settings.UiScale = 1.50f;
            Assert.Equal(Client.Settings.MaxUiScale, Client.Settings.UiScale, 3);

            Client.Settings.UiScale = 0.60f;
            Assert.Equal(0.60f, Client.Settings.UiScale, 3);
        }
        finally
        {
            Client.Settings.UiScale = saved;
        }
    }
}
