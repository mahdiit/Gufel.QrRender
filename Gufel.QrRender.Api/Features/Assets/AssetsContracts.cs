using Gufel.QrRender.Api.Infrastructure.Storage;

namespace Gufel.QrRender.Api.Features.Assets;

public sealed record AssetSummaryResponse(string Id, AssetKind Kind);

public sealed record AssetDetailResponse
{
    public required string Id { get; init; }

    public AssetKind Kind { get; init; }

    public IReadOnlyList<GraphicResponse>? Graphics { get; init; }

    public LogoResponse? Logo { get; init; }
}

public sealed record GraphicResponse
{
    public required string GraphicId { get; init; }

    public int Code { get; init; }

    public required string GraphicData { get; init; }

    public int GraphicSize { get; init; }

    public string? TopLeft { get; init; }

    public string? TopRight { get; init; }

    public string? BottomLeft { get; init; }
}

public sealed record LogoResponse
{
    public required string FileName { get; init; }

    public required string MediaType { get; init; }

    public required string ContentBase64 { get; init; }
}

public sealed record AssetWriteRequest
{
    public string? Id { get; init; }

    public IReadOnlyList<GraphicWriteRequest>? Graphics { get; init; }

    public LogoWriteRequest? Logo { get; init; }
}

public sealed record GraphicWriteRequest
{
    public string? GraphicId { get; init; }

    public int Code { get; init; }

    public string? GraphicData { get; init; }

    public int GraphicSize { get; init; }

    public string? TopLeft { get; init; }

    public string? TopRight { get; init; }

    public string? BottomLeft { get; init; }
}

public sealed record LogoWriteRequest
{
    public string? FileName { get; init; }

    public string? MediaType { get; init; }

    public string? ContentBase64 { get; init; }
}
