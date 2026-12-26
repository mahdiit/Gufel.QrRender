using Gufel.QrRender.Models;
using Xunit;

namespace Gufel.QrRender.Tests;

public class QrRenderOptionTests
{
    [Theory]
    [InlineData(100)]
    [InlineData(512)]
    [InlineData(2000)]
    public void DefaultQuietZoneMatchesBetweenConstructorAndInitializer(int boxSize)
    {
        var constructed = new QrRenderOption(boxSize);
        var initialized = new QrRenderOption { BoxSize = boxSize };

        Assert.Equal((int)Math.Floor(boxSize * 0.07), constructed.QuietZone);
        Assert.Equal(constructed.QuietZone, initialized.QuietZone);
        Assert.Equal(constructed.ViewWidth, initialized.ViewWidth);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    [InlineData(300)]
    public void ExplicitQuietZoneIsPreservedForEveryConstructionPath(int quietZone)
    {
        var initialized = new QrRenderOption { BoxSize = 2000, QuietZone = quietZone };
        var constructed = new QrRenderOption(2000) { QuietZone = quietZone };
        var reordered = new QrRenderOption { QuietZone = quietZone, BoxSize = 2000 };

        Assert.Equal(quietZone, initialized.QuietZone);
        Assert.Equal(quietZone, constructed.QuietZone);
        Assert.Equal(quietZone, reordered.QuietZone);
    }

    [Fact]
    public void QuietZoneSetterOverridesDerivedDefault()
    {
        var option = new QrRenderOption { BoxSize = 2000 };

        option.QuietZone = 0;

        Assert.Equal(0, option.QuietZone);
        Assert.Equal(2000, option.ViewWidth);
    }
}
