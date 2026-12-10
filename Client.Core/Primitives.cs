namespace Client.Core;

public readonly record struct CorePoint(int X, int Y)
{
    public static readonly CorePoint Empty = new(0, 0);

    public int ChebyshevDistanceTo(CorePoint other) =>
        Math.Max(Math.Abs(X - other.X), Math.Abs(Y - other.Y));

    public int ManhattanDistanceTo(CorePoint other) =>
        Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

    public CorePoint Offset(int dx, int dy) => new(X + dx, Y + dy);

    public override string ToString() => $"({X},{Y})";
}

public readonly record struct CoreSize(int Width, int Height)
{
    public static readonly CoreSize Empty = new(0, 0);
    public override string ToString() => $"{Width}x{Height}";
}

public readonly record struct CoreRect(float X, float Y, float Width, float Height)
{
    public static readonly CoreRect Empty = new(0, 0, 0, 0);

    public float Left => X;
    public float Top => Y;
    public float Right => X + Width;
    public float Bottom => Y + Height;

    public bool Contains(float px, float py) =>
        px >= X && py >= Y && px < Right && py < Bottom;

    public bool Intersects(CoreRect other) =>
        Width > 0 && Height > 0 && other.Width > 0 && other.Height > 0 &&
        Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

    public override string ToString() => $"({X:0.#},{Y:0.#},{Width:0.#}x{Height:0.#})";
}

public enum ViewportProfile
{
    Desktop = 0,
    Mobile = 1,
}

public readonly record struct ViewportInfo(int LogicalWidth, int LogicalHeight, float DpiScale, ViewportProfile Profile)
{
    public int PhysicalWidth => Math.Max(1, (int)Math.Round(LogicalWidth * DpiScale));
    public int PhysicalHeight => Math.Max(1, (int)Math.Round(LogicalHeight * DpiScale));
}

public enum SessionStage
{
    Disconnected = 0,
    Connecting = 1,
    Login = 2,
    Select = 3,
    InGame = 4,
}
