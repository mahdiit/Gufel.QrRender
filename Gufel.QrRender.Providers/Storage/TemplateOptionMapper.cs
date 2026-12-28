using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;

namespace Gufel.QrRender.Providers.Storage;

/// <summary>
/// Maps <see cref="TemplateDataItem"/> records to renderer options. Shared by the embedded
/// catalog and database-backed request snapshots.
/// </summary>
public static class TemplateOptionMapper
{
    public static QrRenderOption ToOption(TemplateDataItem template)
        => ToOption(template, logoLoader: null);

    public static QrRenderOption ToOption(TemplateDataItem template, ILogoLoader? logoLoader)
    {
        ArgumentNullException.ThrowIfNull(template);

        Func<string, QrLogo?>? loadLogo = logoLoader is null ? null : logoLoader.Load;
        return ToOption(template, loadLogo);
    }

    public static QrRenderOption ToOption(TemplateDataItem template, Func<string, QrLogo?>? loadLogo)
    {
        ArgumentNullException.ThrowIfNull(template);

        var result = new QrRenderOption(2000);

        if (!string.IsNullOrEmpty(template.BackgroundColor))
            result.Colors.Background = template.BackgroundColor.FromHtml();

        if (!string.IsNullOrEmpty(template.BodyColor))
            result.Colors.Body = template.BodyColor.FromHtml();

        if (!string.IsNullOrEmpty(template.BallColor))
            result.Eyes.SetBallColor(template.BallColor.FromHtml());

        if (!string.IsNullOrEmpty(template.FrameColor))
            result.Eyes.SetFrameColor(template.FrameColor.FromHtml());

        result.Eyes.SetBall(template.Ball);
        result.Body = template.Body;
        result.Eyes.SetFrame(template.Frame);

        if (!string.IsNullOrEmpty(template.BodyColorGradient))
        {
            result.Colors.BackgroundType = template.GradientType switch
            {
                null => QrColorType.LinearGradient,
                (byte)QrColorType.Solid => QrColorType.Solid,
                (byte)QrColorType.LinearGradient => QrColorType.LinearGradient,
                (byte)QrColorType.RadialGradient => QrColorType.RadialGradient,
                _ => throw new InvalidDataException(
                    $"Template {template.Code} has unsupported GradientType {template.GradientType}. Supported values are 0 (Solid), 1 (LinearGradient), and 2 (RadialGradient).")
            };

            result.Colors.Gradient = template.BodyColorGradient.FromHtml();
            result.Eyes.HasGradient = template.GradientOnEyes.GetValueOrDefault() == 1;
        }

        if (template.QuietZonePixel is >= 0)
            result.QuietZone = template.QuietZonePixel.Value;
        else if (template.QuietZoneModules is >= 0)
            result.QuietZoneModules = template.QuietZoneModules.Value;

        if (!string.IsNullOrEmpty(template.LogoBackground))
            result.LogoBackground = template.LogoBackground.FromHtml();
        if (template.LogoPadding is { } logoPadding)
            result.LogoPadding = logoPadding;

        if (string.IsNullOrEmpty(template.Logo))
            return result;

        if (loadLogo is null)
            throw new InvalidOperationException(
                $"Template {template.Code} references logo '{template.Logo}', but no logo loader was provided.");

        result.Logo = loadLogo(template.Logo);

        return result;
    }
}
