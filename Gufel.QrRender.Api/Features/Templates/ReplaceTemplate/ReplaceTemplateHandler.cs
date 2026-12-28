using Gufel.QrRender.Api.Features.Templates.Validation;
using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Templates.ReplaceTemplate;

public sealed class ReplaceTemplateHandler(CatalogDbContext db, TemplateWriteValidator validator)
{
    public async Task<IActionResult> HandleAsync(
        int code,
        TemplateWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = await validator.ValidateAsync(request, routeCode: code, cancellationToken);
        if (!validation.IsValid)
            return ApiResults.Validation(validation.ToErrorDictionary());

        var incoming = validation.Entity!;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var existing = await db.Templates.SingleOrDefaultAsync(template => template.Code == code, cancellationToken);
        if (existing is null)
            return ApiResults.NotFound($"Template '{code}' was not found.");

        existing.Name = incoming.Name;
        existing.BodyColor = incoming.BodyColor;
        existing.FrameColor = incoming.FrameColor;
        existing.BallColor = incoming.BallColor;
        existing.BackgroundColor = incoming.BackgroundColor;
        existing.QuietZonePixel = incoming.QuietZonePixel;
        existing.QuietZoneModules = incoming.QuietZoneModules;
        existing.BodyColorGradient = incoming.BodyColorGradient;
        existing.GradientOnEyes = incoming.GradientOnEyes;
        existing.GradientType = incoming.GradientType;
        existing.FrameAssetId = incoming.FrameAssetId;
        existing.FrameAssetKind = incoming.FrameAssetKind;
        existing.BallAssetId = incoming.BallAssetId;
        existing.BallAssetKind = incoming.BallAssetKind;
        existing.BodyAssetId = incoming.BodyAssetId;
        existing.BodyAssetKind = incoming.BodyAssetKind;
        existing.LogoAssetId = incoming.LogoAssetId;
        existing.LogoAssetKind = incoming.LogoAssetKind;
        existing.LogoBackground = incoming.LogoBackground;
        existing.LogoPadding = incoming.LogoPadding;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDatabaseErrors.IsConflict(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            return ApiResults.Conflict($"Template '{code}' could not be replaced because of a conflicting write.");
        }

        return new NoContentResult();
    }
}
