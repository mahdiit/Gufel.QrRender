using System.Drawing;
using System.Globalization;
using Gufel.QrRender.Models;
using QRCoder;

namespace Gufel.QrRender.Providers;

/// <summary>
/// Non-fatal scannability warnings that can be reported before rendering a QR code.
/// </summary>
public enum QrScannabilityIssue
{
    LowContrast,
    LogoTooLarge,
    LogoWithLowErrorCorrection,
    QuietZoneTooSmall,
    BoxSizeTooSmall
}

/// <summary>
/// A single scannability warning with its machine-readable <see cref="Issue"/> and human-readable <see cref="Message"/>.
/// </summary>
public sealed record QrScannabilityDiagnostic(QrScannabilityIssue Issue, string Message);

/// <summary>
/// Reports opt-in scannability warnings for a <see cref="QrRenderOption"/> without changing rendering or throwing
/// for aesthetic choices. Callers decide whether to log, display, or act on the returned diagnostics.
/// </summary>
public static class QrRenderDiagnostics
{
    /// <summary>Minimum WCAG contrast ratio recommended between modules and background.</summary>
    public const double MinimumContrastRatio = 3.0;

    /// <summary>Recommended maximum logo footprint width as a fraction of <see cref="QrRenderOption.BoxSize"/>.</summary>
    public const double MaximumRecommendedLogoBoxRatio = 0.20;

    /// <summary>Minimum QR specification quiet zone width in modules.</summary>
    public const int MinimumQuietZoneModules = 4;

    /// <summary>Recommended minimum <see cref="QrRenderOption.BoxSize"/> in pixels.</summary>
    public const int MinimumRecommendedBoxSize = 128;

    /// <summary>
    /// Checks <paramref name="option"/> against scannability guidance for the supplied error correction
    /// level. Pass <paramref name="moduleCount"/> as well to evaluate explicit pixel quiet zones.
    /// </summary>
    public static IReadOnlyList<QrScannabilityDiagnostic> Check(
        QrRenderOption option,
        QRCodeGenerator.ECCLevel eccLevel)
        => Check(option, eccLevel, moduleCount: null);

    /// <summary>
    /// Checks <paramref name="option"/> against scannability guidance for the supplied error correction
    /// level and QR matrix size. <paramref name="moduleCount"/> is required to resolve an explicit pixel
    /// <see cref="QrRenderOption.QuietZone"/> into modules.
    /// </summary>
    public static IReadOnlyList<QrScannabilityDiagnostic> Check(
        QrRenderOption option,
        QRCodeGenerator.ECCLevel eccLevel,
        int? moduleCount)
    {
        ArgumentNullException.ThrowIfNull(option);
        option.Validate();
        if (moduleCount is <= 0)
            throw new ArgumentOutOfRangeException(nameof(moduleCount), moduleCount, "Module count must be greater than zero when supplied.");

        var diagnostics = new List<QrScannabilityDiagnostic>();
        var contrast = ComputeMinimumContrastRatio(option.Colors);
        if (contrast < MinimumContrastRatio)
        {
            diagnostics.Add(new QrScannabilityDiagnostic(
                QrScannabilityIssue.LowContrast,
                string.Create(CultureInfo.InvariantCulture,
                    $"Modules have a contrast ratio of {contrast:0.##}:1 against the background; use at least {MinimumContrastRatio:0.##}:1.")));
        }

        if (option.Logo is not null && option.LogoBoxRatio > MaximumRecommendedLogoBoxRatio)
        {
            diagnostics.Add(new QrScannabilityDiagnostic(
                QrScannabilityIssue.LogoTooLarge,
                string.Create(CultureInfo.InvariantCulture,
                    $"Logo width is {option.LogoBoxRatio * 100:0.#}% of BoxSize; keep it at or below {MaximumRecommendedLogoBoxRatio * 100:0.#}%.")));
        }

        if (option.Logo is not null && eccLevel < QRCodeGenerator.ECCLevel.H)
        {
            diagnostics.Add(new QrScannabilityDiagnostic(
                QrScannabilityIssue.LogoWithLowErrorCorrection,
                $"A logo is combined with error correction level {eccLevel}; use ECC level H so covered modules can be recovered."));
        }

        var quietZoneModules = ResolveQuietZoneModules(option, moduleCount);
        if (quietZoneModules is { } resolvedQuietZone && resolvedQuietZone < MinimumQuietZoneModules)
        {
            diagnostics.Add(new QrScannabilityDiagnostic(
                QrScannabilityIssue.QuietZoneTooSmall,
                string.Create(CultureInfo.InvariantCulture,
                    $"Quiet zone is {resolvedQuietZone:0.##} modules; use at least {MinimumQuietZoneModules} modules.")));
        }

        if (option.BoxSize < MinimumRecommendedBoxSize)
        {
            diagnostics.Add(new QrScannabilityDiagnostic(
                QrScannabilityIssue.BoxSizeTooSmall,
                string.Create(CultureInfo.InvariantCulture,
                    $"BoxSize {option.BoxSize} px is below the recommended minimum of {MinimumRecommendedBoxSize} px.")));
        }

        return diagnostics;
    }

    private static double? ResolveQuietZoneModules(QrRenderOption option, int? moduleCount)
    {
        if (!option.HasExplicitQuietZone)
            return option.QuietZoneModules;
        if (moduleCount is null)
            return option.QuietZone == 0 ? 0 : null;

        var pixelsPerModule = option.BoxSize / (double)moduleCount.Value;
        return option.ResolveQuietZone(moduleCount.Value) / pixelsPerModule;
    }

    private static double ComputeMinimumContrastRatio(QrColors colors)
    {
        var minimum = ContrastRatio(colors.Body, colors.Background);
        if (colors.BackgroundType != QrColorType.Solid && colors.Gradient is { } gradient)
            minimum = Math.Min(minimum, ContrastRatio(gradient, colors.Background));
        return minimum;
    }

    private static double ContrastRatio(Color first, Color second)
    {
        var firstLuminance = RelativeLuminance(first);
        var secondLuminance = RelativeLuminance(second);
        var lighter = Math.Max(firstLuminance, secondLuminance);
        var darker = Math.Min(firstLuminance, secondLuminance);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(Color color)
    {
        return 0.2126 * Linearize(color.R) + 0.7152 * Linearize(color.G) + 0.0722 * Linearize(color.B);
    }

    private static double Linearize(byte channel)
    {
        var value = channel / 255d;
        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
