using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Templates.ListTemplates;

public sealed class ListTemplatesHandler(CatalogDbContext db)
{
    public async Task<IActionResult> HandleAsync(CancellationToken cancellationToken = default)
    {
        var templates = await db.Templates
            .AsNoTracking()
            .OrderBy(template => template.Code)
            .Select(template => new TemplateSummaryResponse(template.Code, template.Name))
            .ToListAsync(cancellationToken);
        return new OkObjectResult(templates);
    }
}
