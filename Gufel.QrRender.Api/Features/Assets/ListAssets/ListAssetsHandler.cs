using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Assets.ListAssets;

public sealed class ListAssetsHandler(CatalogDbContext db)
{
    public async Task<IActionResult> HandleAsync(CancellationToken cancellationToken = default)
    {
        var assets = await db.Assets
            .AsNoTracking()
            .Select(asset => new { asset.Id, asset.Kind })
            .ToListAsync(cancellationToken);

        var summaries = assets
            .OrderBy(asset => asset.Id, StringComparer.Ordinal)
            .Select(asset => new AssetSummaryResponse(asset.Id, asset.Kind))
            .ToList();
        return new OkObjectResult(summaries);
    }
}
