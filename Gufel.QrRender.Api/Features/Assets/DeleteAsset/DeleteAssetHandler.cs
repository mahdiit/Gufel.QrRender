using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Assets.DeleteAsset;

public sealed class DeleteAssetHandler(CatalogDbContext db)
{
    public async Task<IActionResult> HandleAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!AssetIdentity.TryParseId(id, out _, out _, out _))
            return ApiResults.NotFound($"Asset '{id}' was not found.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.Assets
            .Include(asset => asset.Graphics)
            .SingleOrDefaultAsync(asset => asset.Id == id, cancellationToken);
        if (existing is null)
            return ApiResults.NotFound($"Asset '{id}' was not found.");

        var referenced = await db.Templates.AnyAsync(template =>
                template.FrameAssetId == id
                || template.BallAssetId == id
                || template.BodyAssetId == id
                || template.LogoAssetId == id,
            cancellationToken);
        if (referenced)
            return ApiResults.Conflict($"Asset '{id}' is referenced by a template and cannot be deleted.");

        db.Assets.Remove(existing);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDatabaseErrors.IsConflict(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            return ApiResults.Conflict($"Asset '{id}' is referenced by a template and cannot be deleted.");
        }

        return new NoContentResult();
    }
}
