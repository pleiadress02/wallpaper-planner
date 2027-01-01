namespace Planner.Core;

/// <summary>마우스 누름 두 번이 더블클릭인지 판정한다.</summary>
public sealed class DoubleClickDetector(int maxMs, int maxDx, int maxDy)
{
    private (int X, int Y, long Time)? _previous;

    public bool OnDown(int x, int y, long timeMs)
    {
        var isDouble = _previous is { } p
            && timeMs - p.Time <= maxMs
            && Math.Abs(x - p.X) <= maxDx
            && Math.Abs(y - p.Y) <= maxDy;
        _previous = isDouble ? null : (x, y, timeMs);
        return isDouble;
    }
}
