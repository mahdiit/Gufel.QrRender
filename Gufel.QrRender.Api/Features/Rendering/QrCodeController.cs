using System.ComponentModel.DataAnnotations;
using Gufel.QrRender.Api.Features.Rendering.GetByOption;
using Gufel.QrRender.Api.Features.Rendering.GetByTemplateId;
using Microsoft.AspNetCore.Mvc;
using QRCoder;

namespace Gufel.QrRender.Api.Features.Rendering;

[ApiController]
[Route("[controller]")]
public sealed class QrCodeController(
    GetByTemplateIdHandler getByTemplateId,
    GetByOptionHandler getByOption) : ControllerBase
{
    [HttpGet(Name = "GetByTemplateId")]
    public Task<IActionResult> GetByTemplateId(
        int templateId,
        [Required] UiExportType exportType,
        UiServiceType? serviceType,
        [Required] string payload,
        [Required] QRCodeGenerator.ECCLevel level)
    {
        return getByTemplateId.HandleAsync(
            templateId,
            exportType,
            serviceType,
            payload,
            level,
            HttpContext.RequestAborted);
    }

    [HttpPost(Name = "GetByOption")]
    public Task<IActionResult> GetByOption(QrRenderByOption request)
    {
        return getByOption.HandleAsync(request, HttpContext.RequestAborted);
    }
}
