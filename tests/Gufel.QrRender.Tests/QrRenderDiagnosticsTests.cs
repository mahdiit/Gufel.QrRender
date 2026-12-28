using System.Drawing;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.Tests;

public class QrRenderDiagnosticsTests
{
    private static QrLogo CreateLogo() => new()
    {
        IsSvg = true,
        Data = "<rect width=\"24\" height=\"24\" />",
        LogoSize = new SizeF(24, 24)
    };

    [Fact]
    public void CleanOptionWithHighErrorCorrectionHasNoDiagnostics()
    {
        var option = new QrRenderOption(512) { Logo = CreateLogo() };

        var diagnostics = QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void LowContrastBodyColorIsReported()
    {
        var option = new QrRenderOption(512);
        option.Colors.Body = ColorTranslator.FromHtml("#55ACEE");

        var diagnostic = Assert.Single(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));

        Assert.Equal(QrScannabilityIssue.LowContrast, diagnostic.Issue);
        Assert.Contains("2.46", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("3", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LowContrastGradientStopIsReported()
    {
        var option = new QrRenderOption(512);
        option.Colors.BackgroundType = QrColorType.LinearGradient;
        option.Colors.Gradient = Color.FromArgb(204, 204, 204);

        var diagnostic = Assert.Single(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));

        Assert.Equal(QrScannabilityIssue.LowContrast, diagnostic.Issue);
        Assert.Contains("1.61", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GradientWithoutContrastProblemDoesNotWarn()
    {
        var option = new QrRenderOption(512);
        option.Colors.BackgroundType = QrColorType.RadialGradient;
        option.Colors.Gradient = Color.FromArgb(118, 118, 118);

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));
    }

    [Fact]
    public void GradientBackgroundWithoutGradientColorFallsBackToBodyAndBackground()
    {
        var option = new QrRenderOption(512);
        option.Colors.BackgroundType = QrColorType.LinearGradient;

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));
    }

    [Fact]
    public void ContrastAtThresholdDoesNotWarn()
    {
        var body = Color.FromArgb(148, 148, 148);
        var ratio = ComputeContrast(body, Color.White);
        Assert.InRange(ratio, 3.0, 3.05);
        var option = new QrRenderOption(512);
        option.Colors.Body = body;

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));
    }

    [Theory]
    [InlineData(QRCodeGenerator.ECCLevel.L)]
    [InlineData(QRCodeGenerator.ECCLevel.M)]
    [InlineData(QRCodeGenerator.ECCLevel.Q)]
    public void LogoWithErrorCorrectionBelowHighIsReported(QRCodeGenerator.ECCLevel level)
    {
        var option = new QrRenderOption(512) { Logo = CreateLogo() };

        var diagnostic = Assert.Single(QrRenderDiagnostics.Check(option, level));

        Assert.Equal(QrScannabilityIssue.LogoWithLowErrorCorrection, diagnostic.Issue);
        Assert.Contains(level.ToString(), diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("H", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LogoBoxRatioAboveTwentyPercentIsReported()
    {
        var option = new QrRenderOption(512)
        {
            Logo = CreateLogo(),
            LogoBoxRatio = 0.25
        };

        var diagnostic = Assert.Single(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));

        Assert.Equal(QrScannabilityIssue.LogoTooLarge, diagnostic.Issue);
        Assert.Contains("25%", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("20%", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LogoBoxRatioAtTwentyPercentDoesNotWarn()
    {
        var option = new QrRenderOption(512)
        {
            Logo = CreateLogo(),
            LogoBoxRatio = 0.20
        };

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));
    }

    [Fact]
    public void LargeLogoBoxRatioWithoutLogoIsNotReported()
    {
        var option = new QrRenderOption(512) { LogoBoxRatio = 0.30 };

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void QuietZoneModulesBelowFourAreReported(int modules)
    {
        var option = new QrRenderOption(512) { QuietZoneModules = modules };

        var diagnostic = Assert.Single(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));

        Assert.Equal(QrScannabilityIssue.QuietZoneTooSmall, diagnostic.Issue);
        Assert.Contains("4 modules", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void QuietZoneModulesAtFourDoNotWarn()
    {
        var option = new QrRenderOption(512) { QuietZoneModules = 4 };

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));
    }

    [Theory]
    [InlineData(30, 3.75)]
    [InlineData(0, 0)]
    public void ExplicitPixelQuietZoneIsResolvedAgainstModuleCount(int quietZonePixels, double expectedModules)
    {
        var option = new QrRenderOption(200) { QuietZone = quietZonePixels };

        var diagnostic = Assert.Single(
            QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H, moduleCount: 25));

        Assert.Equal(QrScannabilityIssue.QuietZoneTooSmall, diagnostic.Issue);
        Assert.Contains(expectedModules.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ExplicitPixelQuietZoneAtFourModulesDoesNotWarn()
    {
        var option = new QrRenderOption(200) { QuietZone = 32 };

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H, moduleCount: 25));
    }

    [Fact]
    public void ExplicitPixelQuietZoneWithoutModuleCountIsOnlyJudgedWhenZero()
    {
        var zero = new QrRenderOption(200) { QuietZone = 0 };
        var positive = new QrRenderOption(200) { QuietZone = 10 };

        Assert.Equal(QrScannabilityIssue.QuietZoneTooSmall,
            Assert.Single(QrRenderDiagnostics.Check(zero, QRCodeGenerator.ECCLevel.H)).Issue);
        Assert.Empty(QrRenderDiagnostics.Check(positive, QRCodeGenerator.ECCLevel.H));
    }

    [Theory]
    [InlineData(127)]
    [InlineData(64)]
    public void SmallBoxSizeIsReported(int boxSize)
    {
        var option = new QrRenderOption(boxSize);

        var diagnostic = Assert.Single(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));

        Assert.Equal(QrScannabilityIssue.BoxSizeTooSmall, diagnostic.Issue);
        Assert.Contains("128", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BoxSizeAtRecommendedMinimumDoesNotWarn()
    {
        var option = new QrRenderOption(128);

        Assert.Empty(QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H));
    }

    [Fact]
    public void AllIssuesAreReportedInStableOrder()
    {
        var option = new QrRenderOption(64)
        {
            Logo = CreateLogo(),
            LogoBoxRatio = 0.25,
            QuietZoneModules = 2
        };
        option.Colors.Body = ColorTranslator.FromHtml("#55ACEE");

        var diagnostics = QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.M);

        Assert.Equal(
            [
                QrScannabilityIssue.LowContrast,
                QrScannabilityIssue.LogoTooLarge,
                QrScannabilityIssue.LogoWithLowErrorCorrection,
                QrScannabilityIssue.QuietZoneTooSmall,
                QrScannabilityIssue.BoxSizeTooSmall
            ],
            diagnostics.Select(diagnostic => diagnostic.Issue));
        Assert.All(diagnostics, diagnostic => Assert.False(string.IsNullOrWhiteSpace(diagnostic.Message)));
    }

    [Fact]
    public void ThresholdConstantsMatchDocumentedValues()
    {
        Assert.Equal(3.0, QrRenderDiagnostics.MinimumContrastRatio);
        Assert.Equal(0.20, QrRenderDiagnostics.MaximumRecommendedLogoBoxRatio);
        Assert.Equal(4, QrRenderDiagnostics.MinimumQuietZoneModules);
        Assert.Equal(128, QrRenderDiagnostics.MinimumRecommendedBoxSize);
    }

    [Fact]
    public void NullOptionAndInvalidModuleCountAreRejected()
    {
        var option = new QrRenderOption(512);

        Assert.Throws<ArgumentNullException>("option",
            () => QrRenderDiagnostics.Check(null!, QRCodeGenerator.ECCLevel.H));
        Assert.Throws<ArgumentOutOfRangeException>("moduleCount",
            () => QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H, 0));
        Assert.Throws<ArgumentOutOfRangeException>("moduleCount",
            () => QrRenderDiagnostics.Check(option, QRCodeGenerator.ECCLevel.H, -1));
    }

    private static double ComputeContrast(Color first, Color second)
    {
        var firstLuminance = Luminance(first);
        var secondLuminance = Luminance(second);
        var lighter = Math.Max(firstLuminance, secondLuminance);
        var darker = Math.Min(firstLuminance, secondLuminance);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255d;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
}
