namespace Gufel.QrRender.Api.Infrastructure.Storage.Entities;

public sealed class GraphicEntity
{
    public const int MaxTransformLength = 1000;

    public string AssetId { get; set; } = string.Empty;

    public AssetEntity Asset { get; set; } = null!;

    public string GraphicId { get; set; } = string.Empty;

    public int Code { get; set; }

    public string GraphicData { get; set; } = string.Empty;

    public int GraphicSize { get; set; }

    public string? TopLeft { get; set; }

    public string? TopRight { get; set; }

    public string? BottomLeft { get; set; }
}
