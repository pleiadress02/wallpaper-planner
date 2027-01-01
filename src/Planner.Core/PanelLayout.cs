using System.Drawing;

namespace Planner.Core;

public static class PanelLayout
{
    private const int IconColumnWidth = 100;
    private const int IconMargin = 10;

    /// <summary>작업 영역에서 왼쪽 아이콘 자리를 뺀 플래너 영역.</summary>
    public static Rectangle PanelBounds(Rectangle workArea, int iconColumns, double scale)
    {
        var reserved = iconColumns == 0
            ? 0
            : (int)Math.Round((iconColumns * IconColumnWidth + IconMargin) * scale);
        return new Rectangle(workArea.X + reserved, workArea.Y, workArea.Width - reserved, workArea.Height);
    }
}
