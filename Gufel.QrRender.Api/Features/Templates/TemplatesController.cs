using Gufel.QrRender.Api.Features.Templates.CreateTemplate;
using Gufel.QrRender.Api.Features.Templates.DeleteTemplate;
using Gufel.QrRender.Api.Features.Templates.GetTemplate;
using Gufel.QrRender.Api.Features.Templates.ListTemplates;
using Gufel.QrRender.Api.Features.Templates.ReplaceTemplate;
using Microsoft.AspNetCore.Mvc;

namespace Gufel.QrRender.Api.Features.Templates;

[ApiController]
[Route("api/templates")]
public sealed class TemplatesController(
    ListTemplatesHandler listTemplates,
    GetTemplateHandler getTemplate,
    CreateTemplateHandler createTemplate,
    ReplaceTemplateHandler replaceTemplate,
    DeleteTemplateHandler deleteTemplate) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken cancellationToken)
        => listTemplates.HandleAsync(cancellationToken);

    [HttpGet("{code:int}")]
    public Task<IActionResult> Get(int code, CancellationToken cancellationToken)
        => getTemplate.HandleAsync(code, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Create([FromBody] TemplateWriteRequest request, CancellationToken cancellationToken)
        => createTemplate.HandleAsync(request, cancellationToken);

    [HttpPut("{code:int}")]
    public Task<IActionResult> Replace(
        int code,
        [FromBody] TemplateWriteRequest request,
        CancellationToken cancellationToken)
        => replaceTemplate.HandleAsync(code, request, cancellationToken);

    [HttpDelete("{code:int}")]
    public Task<IActionResult> Delete(int code, CancellationToken cancellationToken)
        => deleteTemplate.HandleAsync(code, cancellationToken);
}
