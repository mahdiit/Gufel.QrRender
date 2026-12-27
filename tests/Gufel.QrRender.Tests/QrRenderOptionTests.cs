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

    [Theory]
    [InlineData(128, 25, 20.48, 168.96)]
    [InlineData(512, 25, 81.92, 675.84)]
    [InlineData(512, 57, 35.929824561403508, 583.859649122807)]
    public void ModuleQuietZoneResolvesAgainstFinalModuleSize(
        int boxSize, int moduleCount, double expectedQuietZone, double expectedViewWidth)
    {
        var option = new QrRenderOption(boxSize);

        Assert.Equal(4, option.QuietZoneModules);
        Assert.False(option.HasExplicitQuietZone);
        Assert.Equal(expectedQuietZone, option.ResolveQuietZone(moduleCount), 10);
        Assert.Equal(expectedViewWidth, option.ResolveViewWidth(moduleCount), 10);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    [InlineData(300)]
    public void ExplicitPixelQuietZoneTakesPrecedenceOverModuleMargin(int quietZone)
    {
        var option = new QrRenderOption(512) { QuietZoneModules = 9, QuietZone = quietZone };

        Assert.True(option.HasExplicitQuietZone);
        Assert.Equal(quietZone, option.QuietZone);
        Assert.Equal(quietZone, option.ResolveQuietZone(25), 10);
        Assert.Equal(512 + quietZone * 2, option.ResolveViewWidth(25), 10);
    }

    [Fact]
    public void SelectedModuleMarginChangesResolvedQuietZone()
    {
        var option = new QrRenderOption(512) { QuietZoneModules = 6 };

        Assert.False(option.HasExplicitQuietZone);
        Assert.Equal(6, option.QuietZoneModules);
        Assert.Equal(6 * (512 / 25d), option.ResolveQuietZone(25), 10);
    }
}
