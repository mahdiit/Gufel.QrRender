using Gufel.QrRender.Api.Features.Assets.Validation;
using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Assets.CreateAsset;

public sealed class CreateAssetHandler(CatalogDbContext db, AssetWriteValidator validator)
{
    public async Task<IActionResult> HandleAsync(
        AssetWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = validator.Validate(request);
        if (!validation.IsValid)
            return ApiResults.Validation(validation.ToErrorDictionary());

        var entity = validation.Entity!;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.Assets.AnyAsync(asset => asset.Id == entity.Id, cancellationToken))
            return ApiResults.Conflict($"Asset '{entity.Id}' already exists.");

        db.Assets.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDatabaseErrors.IsConflict(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            return ApiResults.Conflict($"Asset '{entity.Id}' already exists.");
        }

        return new CreatedResult($"/api/assets/{Uri.EscapeDataString(entity.Id)}", AssetResponseMapper.ToDetail(entity));
    }
}
