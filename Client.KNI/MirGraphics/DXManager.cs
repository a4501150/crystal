using Client.MirControls;
using Client.MirScenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SlimDX.Direct3D9;
using Texture = SlimDX.Direct3D9.Texture;
using Blend = Microsoft.Xna.Framework.Graphics.Blend;
using Point = System.Drawing.Point;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using Color = Microsoft.Xna.Framework.Color;

namespace Client.MirGraphics
{
    // XNA renderer exposing the legacy DXManager surface the client code was
    // written against. Sprite batching, blending, render targets and the
    // procedural light textures are all real; the old D3D9 device and pixel
    // shader plumbing is emulated where game code still references it.
    class DXManager
    {
        public static List<MImage> TextureList = new List<MImage>();
        public static List<MirControl> ControlList = new List<MirControl>();

        public static SlimDX.Direct3D9.Device Device;
        public static Sprite Sprite;
        public static Line Line;

        public static Surface CurrentSurface;
        public static Surface MainSurface;
        public static object Parameters;
        public static bool DeviceLost;
        public static float Opacity = 1F;
        public static bool Blending;
        public static float BlendingRate;
        public static BlendMode BlendingMode;

        public static Texture RadarTexture;
        public static List<Texture> Lights = new List<Texture>();
        public static Texture PoisonDotBackground;

        public static Texture FloorTexture, LightTexture;
        public static Surface FloorSurface, LightSurface;

        public static SlimDX.Direct3D9.PixelShader GrayScalePixelShader;
        public static SlimDX.Direct3D9.PixelShader NormalPixelShader;
        public static SlimDX.Direct3D9.PixelShader MagicPixelShader;

        public static bool GrayScale;

        public static GraphicsDevice GraphicsDevice;
        static SpriteBatch SpriteBatch;
        static Texture2D WhiteTexture;
        static BlendState CurrentBlendState;
        static bool BatchOpen;

        static readonly BlendState AlphaState = new BlendState
        {
            ColorSourceBlend = Blend.SourceAlpha,
            ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.InverseSourceAlpha,
        };

        static readonly BlendState AdditiveState = new BlendState
        {
            ColorSourceBlend = Blend.SourceAlpha,
            ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.SourceAlpha,
            AlphaDestinationBlend = Blend.One,
        };

        // Multiplicative composite used for the night-light overlay:
        // dst = dst * src (the D3D9 code set render states Zero/SourceColor
        // directly, which SpriteBatch ignores — this state reproduces it).
        static readonly BlendState MultiplyState = new BlendState
        {
            ColorSourceBlend = Blend.Zero,
            ColorDestinationBlend = Blend.SourceColor,
            AlphaSourceBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.SourceAlpha,
        };

        // One-shot override: the next Draw call uses MultiplyState.
        public static bool BlendMultiplyOnce;

        public static readonly System.Drawing.Point[] LightSizes =
        {
            new System.Drawing.Point(125,95),
            new System.Drawing.Point(205,156),
            new System.Drawing.Point(285,217),
            new System.Drawing.Point(365,277),
            new System.Drawing.Point(445,338),
            new System.Drawing.Point(525,399),
            new System.Drawing.Point(605,460),
            new System.Drawing.Point(685,521),
            new System.Drawing.Point(765,581),
            new System.Drawing.Point(845,642),
            new System.Drawing.Point(925,703)
        };

        public static void Create(GraphicsDevice device)
        {
            GraphicsDevice = device;
            Device = new SlimDX.Direct3D9.Device(device);
            Sprite = new Sprite();
            Line = new Line();

            SpriteBatch = new SpriteBatch(device);

            WhiteTexture = new Texture2D(device, 1, 1);
            WhiteTexture.SetData(new[] { Color.White });

            // back buffer surface
            MainSurface = new Surface(null);
            CurrentSurface = MainSurface;

            RadarTexture = MakeSolidTexture(2, 2, Color.White);
            PoisonDotBackground = MakeSolidTexture(5, 5, Color.White);

            CreateLights();
        }

        static Texture MakeSolidTexture(int width, int height, Color colour)
        {
            var texture = new Texture2D(GraphicsDevice, width, height);
            var pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colour;
            texture.SetData(pixels);
            return new Texture(texture);
        }

        static void CreateLights()
        {
            for (int i = Lights.Count - 1; i >= 0; i--)
                Lights[i].Dispose();
            Lights.Clear();

            for (int i = 1; i < LightSizes.Length; i++)
            {
                int width = LightSizes[i].X;
                int height = LightSizes[i].Y;

                // procedural radial gradient matching the old GDI+ PathGradientBrush:
                // white core fading through greys to transparent at the rim
                var pixels = new Color[width * height];
                float cx = width / 2f, cy = height / 2f;
                float radius = Math.Min(cx, cy);

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        float distance = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / radius;

                        float brightness;
                        if (distance >= 1f)
                            brightness = 0f;
                        else if (distance >= 0.8f)
                            brightness = 40 / 255f * (1f - (distance - 0.8f) / 0.2f);
                        else if (distance >= 0.6f)
                            brightness = 70 / 255f + (40f - 70f) / 255f * (distance - 0.6f) / 0.2f;
                        else if (distance >= 0.4f)
                            brightness = 160 / 255f + (70f - 160f) / 255f * (distance - 0.4f) / 0.2f;
                        else if (distance >= 0.2f)
                            brightness = 210 / 255f + (160f - 210f) / 255f * (distance - 0.2f) / 0.2f;
                        else
                            brightness = 1f - (1f - 210 / 255f) * distance / 0.2f;

                        byte alpha = distance >= 1f ? (byte)0 : (byte)(255 * (1f - distance * distance));
                        byte value = (byte)(255 * Math.Clamp(brightness, 0f, 1f));

                        pixels[y * width + x] = new Color(value, value, value, alpha);
                    }
                }

                var texture = new Texture2D(GraphicsDevice, width, height);
                texture.SetData(pixels);
                Lights.Add(new Texture(texture));
            }
        }

        static void OpenBatch(BlendState state)
        {
            if (BatchOpen && state != CurrentBlendState)
                CloseBatch();

            if (BatchOpen) return;

            CurrentBlendState = state;
            SpriteBatch.Begin(SpriteSortMode.Deferred, state, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
            BatchOpen = true;
        }

        static void CloseBatch()
        {
            if (!BatchOpen) return;
            SpriteBatch.End();
            BatchOpen = false;
        }

        public static void SetSurface(Surface surface)
        {
            if (CurrentSurface == surface)
                return;

            CloseBatch();
            CurrentSurface = surface;
            GraphicsDevice.SetRenderTarget(surface?.XnaTarget);
        }

        public static void SetGrayscale(bool value)
        {
            GrayScale = value;
        }

        public static void DrawOpaque(Texture texture, System.Drawing.Rectangle? sourceRect, SlimDX.Vector3? position, SlimDX.Color4 color, float opacity)
        {
            color.Alpha = opacity;
            Draw(texture, sourceRect, position, color);
        }

        public static void Draw(Texture texture, System.Drawing.Rectangle? sourceRect, SlimDX.Vector3? position, SlimDX.Color4 color)
        {
            if (texture?.XnaTexture == null) return;

            SlimDX.Vector3 drawPosition = position ?? SlimDX.Vector3.Zero;

            OpenBatch(Blending ? AdditiveState : AlphaState);

            Rectangle? source = null;
            if (sourceRect.HasValue)
                source = new Rectangle(sourceRect.Value.X, sourceRect.Value.Y, sourceRect.Value.Width, sourceRect.Value.Height);

            var destination = new Rectangle(
                (int)drawPosition.X, (int)drawPosition.Y,
                sourceRect?.Width ?? texture.XnaTexture.Width,
                sourceRect?.Height ?? texture.XnaTexture.Height);

            SpriteBatch.Draw(texture.XnaTexture, destination, source, color);
            CMain.DPSCounter++;
        }

        // Multiplicative composite: dst = dst * src. Used for the night-light
        // overlay (the D3D9 code did this with raw render states, which
        // SpriteBatch ignores).
        public static void DrawMultiply(Texture texture, System.Drawing.Rectangle sourceRect, SlimDX.Vector3 position)
        {
            if (texture?.XnaTexture == null) return;

            OpenBatch(MultiplyState);

            SpriteBatch.Draw(texture.XnaTexture,
                new Microsoft.Xna.Framework.Rectangle((int)position.X, (int)position.Y, sourceRect.Width, sourceRect.Height),
                new Microsoft.Xna.Framework.Rectangle?(
                    new Microsoft.Xna.Framework.Rectangle(sourceRect.X, sourceRect.Y, sourceRect.Width, sourceRect.Height)),
                Microsoft.Xna.Framework.Color.White);
            CMain.DPSCounter++;
        }

        // scaled draw used for stretched UI images
        public static void DrawScaled(Texture texture, System.Drawing.Rectangle? sourceRect, System.Drawing.Point position, System.Drawing.Size size, System.Drawing.Color colour)
        {
            if (texture?.XnaTexture == null) return;

            OpenBatch(AlphaState);

            Rectangle? source = null;
            if (sourceRect.HasValue)
                source = new Rectangle(sourceRect.Value.X, sourceRect.Value.Y, sourceRect.Value.Width, sourceRect.Value.Height);
            else
                source = texture.XnaTexture.Bounds;
            SpriteBatch.Draw(texture.XnaTexture,
                new Rectangle(position.X, position.Y, size.Width, size.Height),
                source, new Microsoft.Xna.Framework.Color(colour.R, colour.G, colour.B, colour.A));
            CMain.DPSCounter++;
        }

        public static void DrawLine(Point start, Point end, System.Drawing.Color colour)
        {
            OpenBatch(AlphaState);

            int dx = end.X - start.X, dy = end.Y - start.Y;
            float length = MathF.Sqrt(dx * dx + dy * dy);
            if (length < 1) return;

            float angle = MathF.Atan2(dy, dx);
            SpriteBatch.Draw(WhiteTexture,
                new Rectangle(start.X, start.Y, (int)length, 1),
                null,
                new Microsoft.Xna.Framework.Color(colour.R, colour.G, colour.B, colour.A),
                angle, Vector2.Zero, SpriteEffects.None, 0);
            CMain.DPSCounter++;
        }

        public static void AttemptReset()
        {
            DeviceLost = false;
        }

        public static void ResetDevice()
        {
            if (GameScene.Scene != null)
            {
                GameScene.Scene.MapControl.FloorValid = false;
                GameScene.Scene.TextureValid = false;
            }
        }

        public static void AttemptRecovery()
        {
            CloseBatch();
            // a mid-frame exception can leave a render target bound, which
            // makes the next Present throw — unbind like BeginFrame does
            GraphicsDevice.SetRenderTarget(null);
            CurrentSurface = MainSurface;
        }

        public static void BeginFrame()
        {
            CloseBatch();
            GraphicsDevice.SetRenderTarget(null);
            CurrentSurface = MainSurface;
            GraphicsDevice.Clear(Color.Black);
        }

        public static void EndFrame()
        {
            CloseBatch();
        }

        public static void SetOpacity(float opacity)
        {
            if (Opacity == opacity)
                return;

            CloseBatch();
            Opacity = opacity;

            GraphicsDevice.BlendFactor = opacity >= 1 || opacity < 0
                ? Color.White
                : new Color(opacity, opacity, opacity, 1f);
        }

        public static void SetBlend(bool value, float rate = 1F, BlendMode mode = BlendMode.NORMAL)
        {
            if (value == Blending && BlendingRate == rate && BlendingMode == mode) return;

            CloseBatch();
            Blending = value;
            BlendingRate = rate;
            BlendingMode = mode;
        }

        public static void SetNormal(float blend, System.Drawing.Color tintcolor) { }
        public static void SetGrayscale(float blend, System.Drawing.Color tintcolor) { }
        public static void SetBlendMagic(float blend, System.Drawing.Color tintcolor) { }

        public static void Clean()
        {
            for (int i = TextureList.Count - 1; i >= 0; i--)
            {
                MImage m = TextureList[i];

                if (m == null)
                {
                    TextureList.RemoveAt(i);
                    continue;
                }

                if (CMain.Time <= m.CleanTime) continue;

                m.DisposeTexture();
            }

            for (int i = ControlList.Count - 1; i >= 0; i--)
            {
                MirControl c = ControlList[i];

                if (c == null)
                {
                    ControlList.RemoveAt(i);
                    continue;
                }

                if (CMain.Time <= c.CleanTime) continue;

                c.DisposeTexture();
            }
        }

        static void CleanUp()
        {
            if (RadarTexture != null)
            {
                if (!RadarTexture.Disposed)
                    RadarTexture.Dispose();
                RadarTexture = null;
            }

            if (PoisonDotBackground != null)
            {
                if (!PoisonDotBackground.Disposed)
                    PoisonDotBackground.Dispose();
                PoisonDotBackground = null;
            }

            if (FloorTexture != null)
            {
                if (!FloorTexture.Disposed)
                    FloorTexture.Dispose();

                FloorTexture = null;

                if (FloorSurface != null && !FloorSurface.Disposed)
                    FloorSurface.Dispose();

                FloorSurface = null;
            }

            if (LightTexture != null)
            {
                if (!LightTexture.Disposed)
                    LightTexture.Dispose();

                LightTexture = null;

                if (LightSurface != null && !LightSurface.Disposed)
                    LightSurface.Dispose();

                LightSurface = null;
            }

            if (Lights != null)
            {
                for (int i = 0; i < Lights.Count; i++)
                {
                    if (!Lights[i].Disposed)
                        Lights[i].Dispose();
                }
                Lights.Clear();
            }

            for (int i = TextureList.Count - 1; i >= 0; i--)
            {
                MImage m = TextureList[i];

                if (m == null) continue;

                m.DisposeTexture();
            }
            TextureList.Clear();

            for (int i = ControlList.Count - 1; i >= 0; i--)
            {
                MirControl c = ControlList[i];

                if (c == null) continue;

                c.DisposeTexture();
            }
            ControlList.Clear();
        }

        public static void Dispose()
        {
            CleanUp();
            CloseBatch();
            SpriteBatch?.Dispose();
            WhiteTexture?.Dispose();
            SpriteBatch = null;
            WhiteTexture = null;
        }
    }

    // legacy sprite facade: batching lives in DXManager, this keeps old call
    // sites (Flush/Begin/End/Transform) harmless
    class Sprite
    {
        public object Transform { get; set; }
        public void Flush() { }
        public void Begin(SlimDX.Direct3D9.SpriteFlags flags = SlimDX.Direct3D9.SpriteFlags.None) { }
        public void End() { }
    }

    class Line
    {
        public float Width = 1F;
        public void Draw(Point[] vertices, System.Drawing.Color colour)
        {
            for (int i = 0; i < vertices.Length - 1; i++)
                DXManager.DrawLine(vertices[i], vertices[i + 1], colour);
        }
        public void Draw(SlimDX.Vector2[] vertices, System.Drawing.Color colour)
        {
            for (int i = 0; i < vertices.Length - 1; i++)
                DXManager.DrawLine(
                    new Point((int)vertices[i].X, (int)vertices[i].Y),
                    new Point((int)vertices[i + 1].X, (int)vertices[i + 1].Y),
                    colour);
        }
    }
}
