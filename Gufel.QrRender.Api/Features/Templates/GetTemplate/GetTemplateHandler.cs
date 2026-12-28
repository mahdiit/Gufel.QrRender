using Gufel.QrRender.Api.Infrastructure;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Gufel.QrRender.Api.Features.Templates.GetTemplate;

public sealed class GetTemplateHandler(CatalogDbContext db)
{
    public async Task<IActionResult> HandleAsync(int code, CancellationToken cancellationToken = default)
    {
        var template = await db.Templates
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Code == code, cancellationToken);
        return template is null
            ? ApiResults.NotFound($"Template '{code}' was not found.")
            : new OkObjectResult(TemplateResponseMapper.ToResponse(template));
    }
}
