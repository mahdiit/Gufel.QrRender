using Gufel.QrRender.Api.Infrastructure.Storage.Entities;

namespace Gufel.QrRender.Api.Features.Templates;

public static class TemplateResponseMapper
{
    public static TemplateResponse ToResponse(TemplateEntity template)
    {
        ArgumentNullException.ThrowIfNull(template);

        return new TemplateResponse
        {
            Code = template.Code,
            Name = template.Name,
            BodyColor = template.BodyColor,
            FrameColor = template.FrameColor,
            BallColor = template.BallColor,
            BackgroundColor = template.BackgroundColor,
            QuietZonePixel = template.QuietZonePixel,
            QuietZoneModules = template.QuietZoneModules,
            Frame = ParseByteKey(template.FrameAssetId, "frame-"),
            Ball = ParseByteKey(template.BallAssetId, "ball-"),
            Body = template.BodyAssetId is null ? 0 : ParseByteKey(template.BodyAssetId, "body-"),
            Logo = template.LogoAssetId is null ? null : StripPrefix(template.LogoAssetId, "logo-"),
            LogoBackground = template.LogoBackground,
            LogoPadding = template.LogoPadding,
            BodyColorGradient = template.BodyColorGradient,
            GradientOnEyes = template.GradientOnEyes,
            GradientType = template.GradientType
        };
    }

    private static int ParseByteKey(string assetId, string prefix)
    {
        var key = StripPrefix(assetId, prefix);
        return byte.TryParse(key, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;
    }

    private static string StripPrefix(string assetId, string prefix)
        => assetId.StartsWith(prefix, StringComparison.Ordinal) ? assetId[prefix.Length..] : assetId;
}
