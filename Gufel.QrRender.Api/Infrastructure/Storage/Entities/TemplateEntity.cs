namespace Gufel.QrRender.Api.Infrastructure.Storage.Entities;

public sealed class TemplateEntity
{
    public int Code { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? BodyColor { get; set; }

    public string? FrameColor { get; set; }

    public string? BallColor { get; set; }

    public string? BackgroundColor { get; set; }

    public int? QuietZonePixel { get; set; }

    public int? QuietZoneModules { get; set; }

    public string? BodyColorGradient { get; set; }

    public byte? GradientOnEyes { get; set; }

    public byte? GradientType { get; set; }

    public string FrameAssetId { get; set; } = string.Empty;

    public AssetKind FrameAssetKind { get; set; } = AssetKind.Frame;

    public AssetEntity FrameAsset { get; set; } = null!;

    public string BallAssetId { get; set; } = string.Empty;

    public AssetKind BallAssetKind { get; set; } = AssetKind.Ball;

    public AssetEntity BallAsset { get; set; } = null!;

    public string? BodyAssetId { get; set; }

    public AssetKind? BodyAssetKind { get; set; }

    public AssetEntity? BodyAsset { get; set; }

    public string? LogoAssetId { get; set; }

    public AssetKind? LogoAssetKind { get; set; }

    public AssetEntity? LogoAsset { get; set; }

    public string? LogoBackground { get; set; }

    public double? LogoPadding { get; set; }
}
