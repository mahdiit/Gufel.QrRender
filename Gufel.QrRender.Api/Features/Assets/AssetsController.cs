using Gufel.QrRender.Api.Features.Assets.CreateAsset;
using Gufel.QrRender.Api.Features.Assets.DeleteAsset;
using Gufel.QrRender.Api.Features.Assets.GetAsset;
using Gufel.QrRender.Api.Features.Assets.ListAssets;
using Gufel.QrRender.Api.Features.Assets.ReplaceAsset;
using Microsoft.AspNetCore.Mvc;

namespace Gufel.QrRender.Api.Features.Assets;

[ApiController]
[Route("api/assets")]
public sealed class AssetsController(
    ListAssetsHandler listAssets,
    GetAssetHandler getAsset,
    CreateAssetHandler createAsset,
    ReplaceAssetHandler replaceAsset,
    DeleteAssetHandler deleteAsset) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> List(CancellationToken cancellationToken)
        => listAssets.HandleAsync(cancellationToken);

    [HttpGet("{id}")]
    public Task<IActionResult> Get(string id, CancellationToken cancellationToken)
        => getAsset.HandleAsync(id, cancellationToken);

    [HttpPost]
    [RequestSizeLimit(AssetRequestLimits.MaxRequestBytes)]
    public Task<IActionResult> Create([FromBody] AssetWriteRequest request, CancellationToken cancellationToken)
        => createAsset.HandleAsync(request, cancellationToken);

    [HttpPut("{id}")]
    [RequestSizeLimit(AssetRequestLimits.MaxRequestBytes)]
    public Task<IActionResult> Replace(
        string id,
        [FromBody] AssetWriteRequest request,
        CancellationToken cancellationToken)
        => replaceAsset.HandleAsync(id, request, cancellationToken);

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
        => deleteAsset.HandleAsync(id, cancellationToken);
}
