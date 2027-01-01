using System.Drawing;
using Planner.Core;

namespace Planner.Core.Tests;

public class PanelLayoutTests
{
    [Fact]
    public void 아이콘_자리만큼_왼쪽을_비운다()
    {
        Assert.Equal(new Rectangle(110, 0, 1810, 1040),
            PanelLayout.PanelBounds(new Rectangle(0, 0, 1920, 1040), 1, 1.0));
        Assert.Equal(new Rectangle(0, 0, 1920, 1040),
            PanelLayout.PanelBounds(new Rectangle(0, 0, 1920, 1040), 0, 1.0));
        Assert.Equal(new Rectangle(315, 0, 2245, 1400),
            PanelLayout.PanelBounds(new Rectangle(0, 0, 2560, 1400), 2, 1.5));
    }
}
