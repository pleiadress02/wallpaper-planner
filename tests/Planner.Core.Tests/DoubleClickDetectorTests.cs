using Planner.Core;

namespace Planner.Core.Tests;

public class DoubleClickDetectorTests
{
    private readonly DoubleClickDetector _d = new(500, 4, 4);

    [Fact]
    public void 가까운_두_번은_더블클릭이고_세_번째는_새로_센다()
    {
        Assert.False(_d.OnDown(100, 100, 0));
        Assert.True(_d.OnDown(102, 101, 300));
        Assert.False(_d.OnDown(102, 101, 400));
        Assert.True(_d.OnDown(102, 101, 500));
    }

    [Theory]
    [InlineData(100, 100, 501)]
    [InlineData(105, 100, 200)]
    [InlineData(100, 95, 200)]
    public void 늦거나_멀면_더블클릭이_아니다(int x, int y, long time)
    {
        Assert.False(_d.OnDown(100, 100, 0));
        Assert.False(_d.OnDown(x, y, time));
        Assert.True(_d.OnDown(x, y, time + 100));
    }
}
