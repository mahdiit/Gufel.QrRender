using Gufel.QrRender.Api.Features.Templates.Validation;
using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Templates.CreateTemplate;

public sealed class CreateTemplateHandler(CatalogDbContext db, TemplateWriteValidator validator)
{
    public async Task<IActionResult> HandleAsync(
        TemplateWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validation = await validator.ValidateAsync(request, cancellationToken: cancellationToken);
        if (!validation.IsValid)
            return ApiResults.Validation(validation.ToErrorDictionary());

        var entity = validation.Entity!;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.Templates.AnyAsync(template => template.Code == entity.Code, cancellationToken))
            return ApiResults.Conflict($"Template code {entity.Code} already exists.");

        db.Templates.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (CatalogDatabaseErrors.IsConflict(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            return ApiResults.Conflict($"Template code {entity.Code} already exists or references a conflicting asset.");
        }

        return new CreatedResult(
            $"/api/templates/{entity.Code}",
            TemplateResponseMapper.ToResponse(entity));
    }
}
