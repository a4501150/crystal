using Client.Core.State;

namespace Client.Core.Services;

/// <summary>
/// Pure A* path finder over <see cref="IMapGrid"/> with 8-directional movement
/// (cardinal cost 10, diagonal cost 14, octile heuristic). Uses a binary min-heap
/// open set and a flat array node store, so it allocates only per call.
/// </summary>
public sealed class LocalPathFinder : ILocalPathFinder
{
    private const int CardinalCost = 10;
    private const int DiagonalCost = 14;

    private static readonly (int Dx, int Dy)[] Directions =
    {
        (0, -1), (1, 0), (0, 1), (-1, 0), // cardinals first
        (1, -1), (1, 1), (-1, 1), (-1, -1), // then diagonals
    };

    public IReadOnlyList<CorePoint> FindPath(IMapGrid grid, CorePoint start, CorePoint target, int maxNodes = 4096, Func<int, int, bool>? isBlocked = null)
    {
        if (grid is null)
            return Array.Empty<CorePoint>();
        if (start == target)
            return Array.Empty<CorePoint>();
        if (!grid.IsInBounds(start.X, start.Y) || !grid.IsInBounds(target.X, target.Y))
            return Array.Empty<CorePoint>();
        if (!grid.IsWalkable(start.X, start.Y) || !grid.IsWalkable(target.X, target.Y))
            return Array.Empty<CorePoint>();

        int width = grid.Width;
        int height = grid.Height;
        int nodeCount = width * height;

        var gScore = new int[nodeCount];
        var parent = new int[nodeCount];
        var nodeState = new byte[nodeCount]; // 0 = untouched, 1 = open, 2 = closed
        Array.Fill(gScore, int.MaxValue);

        int startIndex = start.Y * width + start.X;
        int targetIndex = target.Y * width + target.X;
        gScore[startIndex] = 0;

        var open = new MinHeap();
        open.Push(0, OctileDistance(start, target), startIndex);
        nodeState[startIndex] = 1;

        int expanded = 0;
        bool reached = false;

        while (open.Count > 0)
        {
            var current = open.Pop();
            int index = current.Index;
            if (nodeState[index] == 2 || current.G > gScore[index])
                continue; // stale heap entry

            nodeState[index] = 2;
            expanded++;
            if (expanded > maxNodes)
                return Array.Empty<CorePoint>();

            if (index == targetIndex)
            {
                reached = true;
                break;
            }

            int x = index % width;
            int y = index / width;
            int g = current.G;

            foreach (var (dx, dy) in Directions)
            {
                int nx = x + dx;
                int ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    continue;

                bool diagonal = dx != 0 && dy != 0;
                if (diagonal && (!grid.IsWalkable(x + dx, y) || !grid.IsWalkable(x, y + dy)))
                    continue; // never cut corners between two blocked cells

                if (!grid.IsWalkable(nx, ny))
                    continue;

                bool isTargetCell = nx == target.X && ny == target.Y;
                // The target cell is allowed even when an NPC/monster stands on it
                // (start != target here), so the actor can walk up to it; every
                // intermediate cell must be free of blocking entities.
                if (!isTargetCell && isBlocked != null && isBlocked(nx, ny))
                    continue;

                int neighborIndex = ny * width + nx;
                if (nodeState[neighborIndex] == 2)
                    continue;

                int newG = g + (diagonal ? DiagonalCost : CardinalCost);
                if (newG >= gScore[neighborIndex])
                    continue;

                gScore[neighborIndex] = newG;
                parent[neighborIndex] = index;
                nodeState[neighborIndex] = 1;
                open.Push(newG, OctileDistance(new CorePoint(nx, ny), target), neighborIndex);
            }
        }

        if (!reached)
            return Array.Empty<CorePoint>();

        var path = new List<CorePoint>();
        int cursor = targetIndex;
        while (cursor != startIndex)
        {
            path.Add(new CorePoint(cursor % width, cursor / width));
            cursor = parent[cursor];
        }
        path.Reverse(); // excludes the start cell: first move .. target
        return path;
    }

    /// <summary>
    /// Cheap re-validation of an existing local path so callers do not re-run A*
    /// on every single step. Returns true when the first remaining step is within
    /// Chebyshev distance 2 of <paramref name="current"/> and the next 3 steps
    /// (or all of them, if fewer) are still walkable. The final step of the path
    /// may be entity-blocked — matching <see cref="FindPath"/>, which allows
    /// ending on an occupied target cell (the actor stops adjacent to it).
    /// </summary>
    public bool ValidateRemainingPath(IMapGrid grid, CorePoint current, IReadOnlyList<CorePoint> remaining, Func<int, int, bool>? isBlocked = null)
    {
        if (grid is null || remaining is null || remaining.Count == 0)
            return false;
        if (current.ChebyshevDistanceTo(remaining[0]) > 2)
            return false;

        int checkCount = Math.Min(3, remaining.Count);
        for (int i = 0; i < checkCount; i++)
        {
            CorePoint step = remaining[i];
            if (!grid.IsWalkable(step.X, step.Y))
                return false;
            bool isFinalStep = i == remaining.Count - 1;
            if (!isFinalStep && isBlocked != null && isBlocked(step.X, step.Y))
                return false;
        }
        return true;
    }

    private static int OctileDistance(CorePoint from, CorePoint to)
    {
        int dx = Math.Abs(from.X - to.X);
        int dy = Math.Abs(from.Y - to.Y);
        return dx > dy
            ? DiagonalCost * dy + CardinalCost * (dx - dy)
            : DiagonalCost * dx + CardinalCost * (dy - dx);
    }

    private readonly struct HeapEntry
    {
        public HeapEntry(int g, int h, int index)
        {
            G = g;
            H = h;
            Index = index;
        }

        public int G { get; }
        public int H { get; }
        public int Index { get; }
        public int F => G + H;
    }

    /// <summary>Binary min-heap ordered by F, tie-broken on H (prefer straighter paths).</summary>
    private sealed class MinHeap
    {
        private HeapEntry[] _items = Array.Empty<HeapEntry>();

        public int Count { get; private set; }

        public void Push(int g, int h, int index)
        {
            if (Count == _items.Length)
                Array.Resize(ref _items, Math.Max(16, _items.Length * 2));

            int child = Count++;
            _items[child] = new HeapEntry(g, h, index);
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (Compare(_items[child], _items[parent]) >= 0)
                    break;
                (_items[child], _items[parent]) = (_items[parent], _items[child]);
                child = parent;
            }
        }

        public HeapEntry Pop()
        {
            var first = _items[0];
            Count--;
            if (Count > 0)
            {
                _items[0] = _items[Count];
                int parent = 0;
                while (true)
                {
                    int left = parent * 2 + 1;
                    if (left >= Count)
                        break;
                    int best = left;
                    int right = left + 1;
                    if (right < Count && Compare(_items[right], _items[left]) < 0)
                        best = right;
                    if (Compare(_items[parent], _items[best]) <= 0)
                        break;
                    (_items[parent], _items[best]) = (_items[best], _items[parent]);
                    parent = best;
                }
            }
            _items[Count] = default;
            return first;
        }

        private static int Compare(HeapEntry a, HeapEntry b)
        {
            int compare = a.F.CompareTo(b.F);
            return compare != 0 ? compare : a.H.CompareTo(b.H);
        }
    }
}
