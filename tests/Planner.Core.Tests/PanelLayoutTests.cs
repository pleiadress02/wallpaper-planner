using System.Drawing;
using Planner.Core;

namespace Planner.Core.Tests;

public class PanelLayoutTests
{
    private static readonly Rectangle Work = new(0, 0, 1920, 1030);

    private static int Reserved(params int[] xs) =>
        PanelLayout.ReservedWidth([.. xs.Select(x => new Point(x, 10))], 87, Work);

    [Fact]
    public void 왼쪽부터_이어진_줄만큼_비운다() => Assert.Equal(261, Reserved(13, 13, 100, 187));

    [Fact]
    public void 아이콘이_없으면_비우지_않는다() => Assert.Equal(0, Reserved());

    [Fact]
    public void 떨어져_있는_아이콘은_세지_않는다() => Assert.Equal(87, Reserved(13, 1800, 700));

    [Fact]
    public void 달력은_화면_폭의_절반_이상을_쓴다() =>
        Assert.Equal(960, Reserved([.. Enumerable.Range(0, 22).Select(i => i * 87 + 13)]));

    [Fact]
    public void 다른_모니터의_아이콘은_세지_않는다()
    {
        var work = new Rectangle(1920, 0, 1920, 1030);
        Assert.Equal(87, PanelLayout.ReservedWidth([new(13, 10), new(1933, 10), new(100, 10)], 87, work));
        Assert.Equal(0, PanelLayout.ReservedWidth([new(1933, 2000)], 87, work));
    }

    [Fact]
    public void 달력_영역은_작업_영역의_나머지다() =>
        Assert.Equal(new Rectangle(261, 0, 1659, 1030), PanelLayout.PanelBounds(Work, 261));
}
