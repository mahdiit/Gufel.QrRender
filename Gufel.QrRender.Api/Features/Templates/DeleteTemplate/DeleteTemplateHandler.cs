using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Templates.DeleteTemplate;

public sealed class DeleteTemplateHandler(CatalogDbContext db)
{
    public async Task<IActionResult> HandleAsync(int code, CancellationToken cancellationToken = default)
    {
        var existing = await db.Templates.SingleOrDefaultAsync(template => template.Code == code, cancellationToken);
        if (existing is null)
            return ApiResults.NotFound($"Template '{code}' was not found.");

        db.Templates.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);
        return new NoContentResult();
    }
}
