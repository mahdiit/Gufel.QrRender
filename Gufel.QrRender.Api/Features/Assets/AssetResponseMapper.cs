using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;

namespace Gufel.QrRender.Api.Features.Assets;

public static class AssetResponseMapper
{
    public static AssetDetailResponse ToDetail(AssetEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (entity.Kind == AssetKind.Logo)
        {
            return new AssetDetailResponse
            {
                Id = entity.Id,
                Kind = entity.Kind,
                Logo = new LogoResponse
                {
                    FileName = entity.Key,
                    MediaType = entity.MediaType ?? string.Empty,
                    ContentBase64 = Convert.ToBase64String(entity.Content ?? [])
                }
            };
        }

        return new AssetDetailResponse
        {
            Id = entity.Id,
            Kind = entity.Kind,
            Graphics = entity.Graphics
                .OrderBy(graphic => graphic.GraphicId, StringComparer.Ordinal)
                .Select(graphic => new GraphicResponse
                {
                    GraphicId = graphic.GraphicId,
                    Code = graphic.Code,
                    GraphicData = graphic.GraphicData,
                    GraphicSize = graphic.GraphicSize,
                    TopLeft = graphic.TopLeft,
                    TopRight = graphic.TopRight,
                    BottomLeft = graphic.BottomLeft
                })
                .ToList()
        };
    }
}
