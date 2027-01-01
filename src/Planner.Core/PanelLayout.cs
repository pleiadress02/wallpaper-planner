using System.Drawing;

namespace Planner.Core;

public static class PanelLayout
{
    /// <summary>작업 영역 왼쪽 끝부터 이어진 아이콘 줄이 차지하는 폭. 달력 몫으로 절반은 남긴다.</summary>
    public static int ReservedWidth(IReadOnlyCollection<Point> icons, int spacingX, Rectangle workArea)
    {
        var columns = icons.Where(workArea.Contains)
            .Select(p => (p.X - workArea.X) / spacingX)
            .ToHashSet();
        var count = 0;
        while (columns.Contains(count)) count++;
        return Math.Min(count * spacingX, workArea.Width / 2);
    }

    public static Rectangle PanelBounds(Rectangle workArea, int reserved) =>
        new(workArea.X + reserved, workArea.Y, workArea.Width - reserved, workArea.Height);
}
