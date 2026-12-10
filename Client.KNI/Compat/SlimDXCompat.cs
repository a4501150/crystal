// SlimDX compatibility surface for the KNI client port.
// Only the value types and thin wrappers the client code references are
// provided; the heavy lifting lives in the XNA renderer (DXManager).

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace SlimDX
{
    public struct Vector2
    {
        public float X, Y;
        public Vector2(float x, float y) { X = x; Y = y; }
        public static readonly Vector2 Zero = new(0, 0);

        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.X + b.X, a.Y + b.Y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.X - b.X, a.Y - b.Y);
        public static Vector2 operator *(Vector2 a, float f) => new(a.X * f, a.Y * f);
        public static Vector2 operator *(float f, Vector2 a) => new(a.X * f, a.Y * f);
        public static Vector2 operator /(Vector2 a, float f) => new(a.X / f, a.Y / f);
        public static bool operator ==(Vector2 a, Vector2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public override bool Equals(object obj) => obj is Vector2 v && this == v;
        public override int GetHashCode() => HashCode.Combine(X, Y);
    }

    public struct Vector3
    {
        public float X, Y, Z;
        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public Vector3(float x, float y) { X = x; Y = y; Z = 0; }
        public static readonly Vector3 Zero = new(0, 0, 0);
        public static implicit operator Microsoft.Xna.Framework.Vector3(Vector3 v) => new(v.X, v.Y, v.Z);
    }

    public struct Vector4
    {
        public float X, Y, Z, W;
        public Vector4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
    }

    public struct Color4
    {
        public float Alpha, Red, Green, Blue;

        public Color4(float alpha, float red, float green, float blue)
        { Alpha = alpha; Red = red; Green = green; Blue = blue; }

        public Color4(System.Drawing.Color color)
        { Alpha = color.A / 255f; Red = color.R / 255f; Green = color.G / 255f; Blue = color.B / 255f; }

        public static implicit operator Color4(System.Drawing.Color color) => new(color);

        public static readonly Color4 White = new(1, 1, 1, 1);
        public static readonly Color4 Black = new(1, 0, 0, 0);

        public static implicit operator Microsoft.Xna.Framework.Color(Color4 c)
            => new((byte)(c.Red * 255f), (byte)(c.Green * 255f), (byte)(c.Blue * 255f), (byte)(c.Alpha * 255f));

        public Microsoft.Xna.Framework.Color ToXnaColor() => this;
    }

    public struct Matrix
    {
        // XNA's Matrix covers everything the client does (Scaling/Identity);
        // this wrapper just keeps the SlimDX call sites compiling.
        public Microsoft.Xna.Framework.Matrix Xna;

        public static readonly Matrix Identity = new() { Xna = Microsoft.Xna.Framework.Matrix.Identity };

        public static Matrix Scaling(float sx, float sy, float sz)
            => new() { Xna = Microsoft.Xna.Framework.Matrix.CreateScale(sx, sy, sz) };

        public static implicit operator Microsoft.Xna.Framework.Matrix(Matrix m) => m.Xna;
        public static explicit operator Matrix(Microsoft.Xna.Framework.Matrix m) => new() { Xna = m };
    }

    public struct Result
    {
        public int Code;
        public static readonly Result Success = new() { Code = 0 };
    }

    public static class Configuration
    {
        public static bool EnableObjectTracking;
    }
}

namespace SlimDX.Direct3D9
{
    // Thin wrappers keeping the SlimDX call-site types alive while the real
    // objects are XNA types owned by DXManager.

    public class Texture
    {
        public Texture2D XnaTexture;
        public float ContentScale { get; set; } = 1f;
        public bool Disposed => XnaTexture == null || XnaTexture.IsDisposed;

        public Texture(Texture2D texture, float contentScale = 1f)
        {
            XnaTexture = texture;
            ContentScale = MathF.Max(1f, contentScale);
        }

        // legacy D3D9-style construction: render-target or plain texture
        public Texture(Device device, int width, int height, int levels, Usage usage, Format format, Pool pool)
        {
            if (usage == Usage.RenderTarget)
            {
                float scale = MathF.Max(1f, Client.MirGraphics.DXManager.DpiScale);
                int maxDim = device.GraphicsDevice.GraphicsProfile == GraphicsProfile.Reach ? 2048 : 4096;
                int lw = Math.Max(1, width);
                int lh = Math.Max(1, height);
                if (lw * scale > maxDim || lh * scale > maxDim)
                    scale = MathF.Max(1f, MathF.Min((float)maxDim / lw, (float)maxDim / lh));

                int pw = Math.Clamp((int)MathF.Round(lw * scale), 1, maxDim);
                int ph = Math.Clamp((int)MathF.Round(lh * scale), 1, maxDim);
                ContentScale = (float)pw / lw;

                // D3D9 render targets keep their contents between frames
                XnaTexture = new RenderTarget2D(device.GraphicsDevice, pw, ph, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            }
            else
            {
                ContentScale = 1f;
                XnaTexture = new Texture2D(device.GraphicsDevice, Math.Max(1, width), Math.Max(1, height));
            }
        }

        public Surface GetSurfaceLevel(int level)
        {
            if (XnaTexture is RenderTarget2D target)
                return new Surface(target, false, ContentScale);
            return new Surface(null, false, ContentScale);
        }

        public void Dispose() { XnaTexture?.Dispose(); XnaTexture = null; }
    }

    public class Surface
    {
        public RenderTarget2D XnaTarget;
        public float ContentScale { get; set; } = 1f;
        // D3D9 GetSurfaceLevel hands out an extra reference; disposing it must
        // not destroy the render target the owning Texture keeps using.
        private readonly bool _ownsTarget;

        public bool Disposed => XnaTarget == null || XnaTarget.IsDisposed;

        public Surface(RenderTarget2D target, bool ownsTarget = true, float contentScale = 1f)
        {
            XnaTarget = target;
            _ownsTarget = ownsTarget;
            ContentScale = MathF.Max(1f, contentScale);
        }

        public void Dispose()
        {
            if (_ownsTarget) XnaTarget?.Dispose();
            XnaTarget = null;
        }
    }
    public enum Blend
    {
        One,
        Zero,
        SourceColor,
        InverseSourceColor,
        SourceAlpha,
        InverseSourceAlpha,
        DestinationColor,
        InverseDestinationColor,
        BlendFactor,
        InverseBlendFactor,
    }

    public enum BlendOperation
    {
        Add,
        Subtract,
        ReverseSubtract,
        Max,
        Min,
    }

    public enum SpriteFlags
    {
        None = 0,
        AlphaBlend = 1,
        DoNotSaveState = 2,
        DoNotModifyRenderState = 4,
    }

    public enum Usage { None, RenderTarget }
    public enum Pool { Managed, Default }
    public enum RenderState { SourceBlend, DestinationBlend, AlphaBlendEnable }
    public enum Format { A8R8G8B8, X8R8G8B8 }
    public enum LockFlags { Discard }
    public enum ClearFlags { Target }
    public enum DeviceType { Hardware, Reference }
    public enum CreateFlags { HardwareVertexProcessing, SoftwareVertexProcessing, PureDevice }

    /// <summary>
    /// No-op D3D9 device facade. The XNA renderer owns the real device; this
    /// exists only so legacy call sites (render-state toggles, scene brackets)
    /// compile and behave sanely.
    /// </summary>
    public class Device
    {
        public GraphicsDevice GraphicsDevice;

        public Device(GraphicsDevice device) { GraphicsDevice = device; }

        public void Clear() { }
        public void Clear(ClearFlags flags, System.Drawing.Color colour, float z, int stencil)
        {
            GraphicsDevice.Clear(new Microsoft.Xna.Framework.Color(colour.R, colour.G, colour.B, colour.A));
        }
        public void BeginScene() { }
        public void EndScene() { }
        public void Present() { }
        public void SetDialogBoxMode(bool value) { }
        public void SetPixelShaderConstant(int index, Vector4[] constants) { }
        public void SetRenderState(int state, int value) { }
        public void SetRenderState(RenderState state, Blend blend) { }
        public void SetRenderState(RenderState state, bool value) { }
        public Result TestCooperativeLevel() => Result.Success;
        public void Reset(object parameters) { }
    }

    public class PixelShader
    {
        public bool Disposed;
        public void Dispose() { Disposed = true; }
    }

    public class ShaderBytecode
    {
        public static object AssembleFromFile(string path, object flags) => null;
    }
}
