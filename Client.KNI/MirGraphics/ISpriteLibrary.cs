using Microsoft.Xna.Framework.Graphics;

namespace Client.MirGraphics
{
    /// <summary>
    /// Render-agnostic-friendly sprite library surface, mirroring the parts of
    /// <see cref="MLibrary"/> that sprite consumers actually use (sizes,
    /// offsets, hit-testing) plus a texture-region accessor so new renderers
    /// (atlas/SpriteBatch, future non-XNA backends) can draw compiled sprites
    /// without touching the legacy <see cref="MLibrary"/> stream code.
    /// </summary>
    public interface ISpriteLibrary
    {
        /// <summary>True once the library's metadata is loaded and usable.</summary>
        bool Initialized { get; }

        /// <summary>Number of frames the library exposes.</summary>
        int Count { get; }

        /// <summary>
        /// Physical-to-logical pixel scale of the compiled art
        /// (2.0 = 2x HD sprites that must draw at 1x logical size).
        /// </summary>
        float PixelScale { get; }

        /// <summary>Logical (1x) size of the frame, mirroring MLibrary.GetSize.</summary>
        System.Drawing.Size GetSize(int index);

        /// <summary>Draw offset of the frame, mirroring MLibrary.GetOffSet.</summary>
        System.Drawing.Point GetOffSet(int index);

        /// <summary>True when the index maps to a compiled frame.</summary>
        bool HasFrame(int index);

        /// <summary>
        /// Resolves a frame into a GPU texture region. The returned texture is
        /// owned by the library (usually a shared atlas page) and must not be
        /// disposed by the caller.
        /// </summary>
        bool TryGetTextureRegion(int index,
            out Microsoft.Xna.Framework.Graphics.Texture2D texture,
            out Microsoft.Xna.Framework.Rectangle sourceRect,
            out System.Drawing.Point offset,
            out float pixelScale);
    }
}
