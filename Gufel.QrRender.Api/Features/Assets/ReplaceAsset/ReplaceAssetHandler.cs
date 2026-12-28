using Gufel.QrRender.Api.Features.Assets.Validation;
using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Assets.ReplaceAsset;

public sealed class ReplaceAssetHandler(CatalogDbContext db, AssetWriteValidator validator)
{
    public async Task<IActionResult> HandleAsync(
        string id,
        AssetWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = validator.Validate(request, routeId: id);
        if (!validation.IsValid)
            return ApiResults.Validation(validation.ToErrorDictionary());

        var incoming = validation.Entity!;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.Assets
            .Include(asset => asset.Graphics)
            .SingleOrDefaultAsync(asset => asset.Id == id, cancellationToken);
        if (existing is null)
            return ApiResults.NotFound($"Asset '{id}' was not found.");

        try
        {
            existing.MediaType = incoming.MediaType;
            existing.Content = incoming.Content;

            if (existing.Kind == AssetKind.Logo)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                db.Graphics.RemoveRange(existing.Graphics);
                existing.Graphics.Clear();
                await db.SaveChangesAsync(cancellationToken);

                foreach (var graphic in incoming.Graphics)
                {
                    graphic.AssetId = existing.Id;
                    graphic.Asset = existing;
                }

                db.Graphics.AddRange(incoming.Graphics);
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDatabaseErrors.IsConflict(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            return ApiResults.Conflict($"Asset '{id}' could not be replaced because of a conflicting write.");
        }

        return new NoContentResult();
    }
}
