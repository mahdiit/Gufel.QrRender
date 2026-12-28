using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Assets.GetAsset;

public sealed class GetAssetHandler(CatalogDbContext db)
{
    public async Task<IActionResult> HandleAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!AssetIdentity.TryParseId(id, out _, out _, out _))
            return ApiResults.NotFound($"Asset '{id}' was not found.");

        var asset = await db.Assets
            .AsNoTracking()
            .Include(item => item.Graphics)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

        return asset is null
            ? ApiResults.NotFound($"Asset '{id}' was not found.")
            : new OkObjectResult(AssetResponseMapper.ToDetail(asset));
    }
}
