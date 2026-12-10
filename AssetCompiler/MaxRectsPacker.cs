namespace AssetCompiler;

/// <summary>A rectangle in atlas page space (top-left origin, Y grows downward).</summary>
public readonly record struct AtlasRect(int X, int Y, int W, int H)
{
    public int Right => X + W;
    public int Bottom => Y + H;
}

/// <summary>
/// MaxRects (Best Short Side Fit) 2D bin packer for atlas pages up to
/// <see cref="MaxPageSize"/> × <see cref="MaxPageSize"/> (default 2048×2048).
///
/// Every allocation reserves a 1 px spacing gap plus a 1 px edge-bleed ring around the sprite,
/// and returns the rectangle where the sprite's own pixels go; the caller duplicates the sprite's
/// outermost pixels into that ring (<c>edge extrusion</c>) so bilinear/Retina sampling can never
/// bleed a neighbouring atlas entry.
///
/// Frames larger than the standard page are never dropped: the caller allocates a dedicated
/// exact-size page for them via <see cref="DedicatedPageSize"/> + <see cref="StartPage(int, int)"/>
/// + <see cref="InsertDedicated"/>.
/// </summary>
public sealed class MaxRectsPacker
{
    public const int DefaultMaxPageSize = 2048;
    public const int DefaultSpacing = 1;
    public const int DefaultEdgeBleed = 1;

    private readonly int _maxPageSize;
    private readonly int _spacing;
    private readonly int _edgeBleed;
    private readonly List<AtlasRect> _freeRects = new();
    private long _usedArea;
    private int _pageIndex = -1;

    public MaxRectsPacker(int maxPageSize = DefaultMaxPageSize, int spacing = DefaultSpacing, int edgeBleed = DefaultEdgeBleed)
    {
        if (maxPageSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxPageSize), "Page size must be positive.");
        if (spacing < 0)
            throw new ArgumentOutOfRangeException(nameof(spacing), "Spacing must be non-negative.");
        if (edgeBleed < 0)
            throw new ArgumentOutOfRangeException(nameof(edgeBleed), "Edge bleed must be non-negative.");

        _maxPageSize = maxPageSize;
        _spacing = spacing;
        _edgeBleed = edgeBleed;
        StartPage();
    }

    /// <summary>Index of the current page (increments on every <see cref="StartPage"/> call; the constructor starts page 0).</summary>
    public int PageIndex => _pageIndex;

    public int PageWidth { get; private set; }

    public int PageHeight { get; private set; }

    /// <summary>1 px gap kept between allocated rects.</summary>
    public int Spacing => _spacing;

    /// <summary>Width of the extrusion ring reserved around each sprite.</summary>
    public int EdgeBleed => _edgeBleed;

    /// <summary>True while nothing has been placed on the current page.</summary>
    public bool IsEmpty => _usedArea == 0;

    /// <summary>Sum of allocated areas (including bleed rings and spacing) on the current page.</summary>
    public long UsedArea => _usedArea;

    public float FillRatio
    {
        get
        {
            long pageArea = (long)PageWidth * PageHeight;
            return pageArea == 0 ? 0f : (float)_usedArea / pageArea;
        }
    }

    /// <summary>Begins a new standard page of <see cref="MaxPageSize"/> × <see cref="MaxPageSize"/>.</summary>
    public void StartPage() => StartPage(_maxPageSize, _maxPageSize);

    /// <summary>Begins a new page with explicit dimensions (used for dedicated oversized pages).</summary>
    public void StartPage(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Page dimensions must be positive.");

        _pageIndex++;
        PageWidth = width;
        PageHeight = height;
        _usedArea = 0;
        _freeRects.Clear();
        _freeRects.Add(new AtlasRect(0, 0, width, height));
    }

    /// <summary>
    /// True when the sprite cannot fit on a standard page once its bleed ring and spacing are
    /// accounted for — the caller should give it a dedicated page sized by <see cref="DedicatedPageSize"/>.
    /// </summary>
    public bool NeedsDedicatedPage(int width, int height)
    {
        long allocWidth = (long)width + 2L * _edgeBleed + _spacing;
        long allocHeight = (long)height + 2L * _edgeBleed + _spacing;
        return allocWidth > _maxPageSize || allocHeight > _maxPageSize;
    }

    /// <summary>Exact page dimensions (including the bleed ring) for a dedicated single-sprite page.</summary>
    public (int Width, int Height) DedicatedPageSize(int width, int height)
        => (width + 2 * _edgeBleed, height + 2 * _edgeBleed);

    /// <summary>
    /// Allocates a slot for a <c>width × height</c> sprite on the current page.
    /// Returns the rectangle where the sprite's own pixels must be written (the caller should
    /// extrude up to <see cref="EdgeBleed"/> px of edge pixels outward into the reserved ring),
    /// or <c>null</c> when the sprite does not fit and a new page is needed.
    /// </summary>
    public AtlasRect? Insert(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Sprite dimensions must be positive.");

        int allocWidth = width + 2 * _edgeBleed + _spacing;
        int allocHeight = height + 2 * _edgeBleed + _spacing;

        // Best Short Side Fit: prefer the free rect whose smallest leftover side is smallest.
        AtlasRect best = default;
        int bestShortSide = int.MaxValue;
        int bestLongSide = int.MaxValue;
        bool found = false;

        foreach (AtlasRect free in _freeRects)
        {
            if (free.W < allocWidth || free.H < allocHeight)
                continue;

            int leftoverHorizontal = free.W - allocWidth;
            int leftoverVertical = free.H - allocHeight;
            int shortSide = Math.Min(leftoverHorizontal, leftoverVertical);
            int longSide = Math.Max(leftoverHorizontal, leftoverVertical);

            if (!found || shortSide < bestShortSide || (shortSide == bestShortSide && longSide < bestLongSide))
            {
                found = true;
                best = free;
                bestShortSide = shortSide;
                bestLongSide = longSide;
            }
        }

        if (!found)
            return null;

        var allocated = new AtlasRect(best.X, best.Y, allocWidth, allocHeight);
        SplitFreeRects(allocated);
        _usedArea += (long)allocWidth * allocHeight;

        // Content origin sits inside the bleed ring.
        return new AtlasRect(best.X + _edgeBleed, best.Y + _edgeBleed, width, height);
    }

    /// <summary>
    /// Places a sprite on a fresh dedicated page sized exactly by <see cref="DedicatedPageSize"/>,
    /// at the content origin. No free-rect bookkeeping is needed for a single-sprite page.
    /// </summary>
    public AtlasRect InsertDedicated(int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Sprite dimensions must be positive.");

        int allocWidth = width + 2 * _edgeBleed;
        int allocHeight = height + 2 * _edgeBleed;
        if (allocWidth > PageWidth || allocHeight > PageHeight)
            throw new InvalidOperationException(
                $"Dedicated page {PageWidth}x{PageHeight} is too small for sprite {width}x{height} + bleed ring.");

        _usedArea += (long)allocWidth * allocHeight;
        return new AtlasRect(_edgeBleed, _edgeBleed, width, height);
    }

    /// <summary>
    /// Classic MaxRects split: every free rectangle overlapping the placed rect is removed and
    /// replaced by up to four non-overlapping leftovers, then fully-contained rects are pruned.
    /// </summary>
    private void SplitFreeRects(AtlasRect used)
    {
        for (int i = _freeRects.Count - 1; i >= 0; i--)
        {
            AtlasRect free = _freeRects[i];
            bool overlaps =
                used.X < free.Right && used.Right > free.X &&
                used.Y < free.Bottom && used.Bottom > free.Y;
            if (!overlaps)
                continue;

            _freeRects.RemoveAt(i);

            if (used.X > free.X)
                _freeRects.Add(new AtlasRect(free.X, free.Y, used.X - free.X, free.H));
            if (used.Right < free.Right)
                _freeRects.Add(new AtlasRect(used.Right, free.Y, free.Right - used.Right, free.H));
            if (used.Y > free.Y)
                _freeRects.Add(new AtlasRect(free.X, free.Y, free.W, used.Y - free.Y));
            if (used.Bottom < free.Bottom)
                _freeRects.Add(new AtlasRect(free.X, used.Bottom, free.W, free.Bottom - used.Bottom));
        }

        PruneFreeRects();
    }

    private void PruneFreeRects()
    {
        for (int i = 0; i < _freeRects.Count; i++)
        {
            for (int j = i + 1; j < _freeRects.Count; j++)
            {
                if (Contains(_freeRects[j], _freeRects[i]))
                {
                    _freeRects.RemoveAt(i);
                    i--;
                    break;
                }

                if (Contains(_freeRects[i], _freeRects[j]))
                {
                    _freeRects.RemoveAt(j);
                    j--;
                }
            }
        }
    }

    private static bool Contains(AtlasRect outer, AtlasRect inner)
        => inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;
}
