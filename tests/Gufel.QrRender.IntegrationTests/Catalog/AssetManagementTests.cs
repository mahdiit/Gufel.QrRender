using System.Net;
using System.Text;
using System.Text.Json;
using Gufel.QrRender.Api.Features.Assets;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Providers.Storage;
using ImageMagick;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class AssetManagementTests
{
    public static TheoryData<StorageProvider> Providers => CatalogProviderTestData.Providers;

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task SeededAssetsListAndDetailExposeOnlyRequestedPayloads(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var listResponse = await host.Client.GetAsync("/api/assets");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var rawList = await listResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("contentBase64", rawList, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("graphicData", rawList, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<svg", rawList, StringComparison.OrdinalIgnoreCase);
        var summaries = JsonSerializer.Deserialize<List<AssetSummaryResponse>>(
            rawList, CatalogApiTestHelpers.JsonOptions)!;
        Assert.Equal(81, summaries.Count);
        Assert.Equal(
            summaries.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal),
            summaries.Select(item => item.Id));
        Assert.Equal(25, summaries.Count(item => item.Kind == AssetKind.Frame));
        Assert.Equal(28, summaries.Count(item => item.Kind == AssetKind.Ball));
        Assert.Equal(21, summaries.Count(item => item.Kind == AssetKind.Body));
        Assert.Equal(7, summaries.Count(item => item.Kind == AssetKind.Logo));

        var frameResponse = await host.Client.GetAsync("/api/assets/frame-0");
        Assert.Equal(HttpStatusCode.OK, frameResponse.StatusCode);
        var frame = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(frameResponse);
        Assert.Equal(AssetKind.Frame, frame.Kind);
        var frameGraphic = Assert.Single(frame.Graphics!);
        Assert.Equal("0", frameGraphic.GraphicId);
        Assert.Equal(100, frameGraphic.GraphicSize);
        Assert.False(string.IsNullOrWhiteSpace(frameGraphic.GraphicData));
        Assert.Null(frame.Logo);

        var bodyResponse = await host.Client.GetAsync("/api/assets/body-6");
        var body = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(bodyResponse);
        Assert.Equal(AssetKind.Body, body.Kind);
        Assert.Equal(16, body.Graphics!.Count);
        Assert.Equal(
            Enumerable.Range(0, 16).Select(index =>
                $"6-{Convert.ToString(index, 2).PadLeft(4, '0')}"),
            body.Graphics.Select(graphic => graphic.GraphicId));

        var logoResponse = await host.Client.GetAsync("/api/assets/logo-facebook.svg");
        var logo = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(logoResponse);
        Assert.Equal(AssetKind.Logo, logo.Kind);
        Assert.Null(logo.Graphics);
        Assert.Equal("facebook.svg", logo.Logo!.FileName);
        Assert.Equal("image/svg+xml", logo.Logo.MediaType);
        Assert.Contains("<svg", Encoding.UTF8.GetString(Convert.FromBase64String(logo.Logo.ContentBase64)),
            StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/frame-200")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/not-an-asset")).StatusCode);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task AssetCrudRoundTripsAndReplacementsAreAtomic(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        var frameRequest = CatalogApiTestHelpers.FrameRequest(
            "frame-30",
            topLeft: "translate(100, 0) scale(-1,1)");
        var createFrame = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", frameRequest);
        Assert.Equal(HttpStatusCode.Created, createFrame.StatusCode);
        Assert.Equal("/api/assets/frame-30", createFrame.Headers.Location?.ToString());
        var createdFrame = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(createFrame);
        var frameGraphic = Assert.Single(createdFrame.Graphics!);
        Assert.Equal("translate(100, 0) scale(-1,1)", frameGraphic.TopLeft);
        Assert.Equal("/api/assets/frame-30", createFrame.Headers.Location?.OriginalString);

        var createBall = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets", CatalogApiTestHelpers.BallRequest("ball-30"));
        Assert.Equal(HttpStatusCode.Created, createBall.StatusCode);

        var bodyRequest = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
        {
            graphics[0] = CatalogApiTestHelpers.Graphic(
                "22-0000", "<circle cx=\"50\" cy=\"50\" r=\"40\" />", code: 42,
                topRight: "translate(0,100) scale(1,-1)");
        });
        var createBody = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", bodyRequest);
        Assert.Equal(HttpStatusCode.Created, createBody.StatusCode);
        var bodyDetail = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/body-22"));
        Assert.Equal(16, bodyDetail.Graphics!.Count);
        var bodyFirst = bodyDetail.Graphics.Single(item => item.GraphicId == "22-0000");
        Assert.Equal(42, bodyFirst.Code);
        Assert.Contains("<circle", bodyFirst.GraphicData, StringComparison.Ordinal);
        Assert.Equal("translate(0,100) scale(1,-1)", bodyFirst.TopRight);

        var logoSvg = CatalogApiTestHelpers.SimpleSvgLogo("#ff0000");
        var logoRequest = CatalogApiTestHelpers.LogoRequest(
            "logo-custom.svg", "custom.svg", "image/svg+xml",
            CatalogApiTestHelpers.SvgLogoBytes(logoSvg));
        var createLogo = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", logoRequest);
        Assert.Equal(HttpStatusCode.Created, createLogo.StatusCode);
        Assert.Equal("/api/assets/logo-custom.svg", createLogo.Headers.Location?.ToString());
        var logoDetail = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/logo-custom.svg"));
        Assert.Equal("custom.svg", logoDetail.Logo!.FileName);
        Assert.Equal("image/svg+xml", logoDetail.Logo.MediaType);
        Assert.Equal(logoSvg, Encoding.UTF8.GetString(Convert.FromBase64String(logoDetail.Logo.ContentBase64)));

        var specialLogo = CatalogApiTestHelpers.LogoRequest(
            "logo-A#1.svg", "A#1.svg", "image/svg+xml", CatalogApiTestHelpers.SvgLogoBytes(logoSvg));
        var created = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", specialLogo);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("/api/assets/logo-A%231.svg", created.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync(created.Headers.Location)).StatusCode);

        var replaceFrame = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/assets/frame-30",
            CatalogApiTestHelpers.FrameRequest(
                "frame-30", graphicData: "<rect x=\"5\" y=\"5\" width=\"90\" height=\"90\" />",
                graphicSize: 120));
        Assert.Equal(HttpStatusCode.NoContent, replaceFrame.StatusCode);
        var replacedFrame = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/frame-30"));
        Assert.Equal(120, replacedFrame.Graphics![0].GraphicSize);
        Assert.Contains("width=\"90\"", replacedFrame.Graphics[0].GraphicData, StringComparison.Ordinal);

        var replacementBody = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
        {
            for (var index = 0; index < graphics.Count; index++)
                graphics[index] = graphics[index] with { Code = 500 + index };
        });
        var replaceBody = await CatalogApiTestHelpers.PutJsonAsync(host.Client, "/api/assets/body-22", replacementBody);
        Assert.Equal(HttpStatusCode.NoContent, replaceBody.StatusCode);
        var replacedBody = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/body-22"));
        Assert.Equal(16, replacedBody.Graphics!.Count);
        Assert.Equal(515, replacedBody.Graphics.Single(item => item.GraphicId == "22-1111").Code);

        var newLogoSvg = CatalogApiTestHelpers.SimpleSvgLogo("#00ff00");
        var replaceLogo = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/assets/logo-custom.svg",
            CatalogApiTestHelpers.LogoRequest(
                "logo-custom.svg", "custom.svg", "image/svg+xml",
                CatalogApiTestHelpers.SvgLogoBytes(newLogoSvg)));
        Assert.Equal(HttpStatusCode.NoContent, replaceLogo.StatusCode);
        var replacedLogo = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
            await host.Client.GetAsync("/api/assets/logo-custom.svg"));
        Assert.Equal(newLogoSvg, Encoding.UTF8.GetString(Convert.FromBase64String(replacedLogo.Logo!.ContentBase64)));

        var duplicate = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", frameRequest);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var identityMismatch = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/assets/frame-30",
            CatalogApiTestHelpers.FrameRequest("frame-31"));
        Assert.Equal(HttpStatusCode.BadRequest, identityMismatch.StatusCode);
        var identityErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(identityMismatch);
        Assert.True(identityErrors.ContainsKey("id"));

        var missingReplace = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/assets/frame-200", CatalogApiTestHelpers.FrameRequest("frame-200"));
        Assert.Equal(HttpStatusCode.NotFound, missingReplace.StatusCode);

        var deleteFrame = await host.Client.DeleteAsync("/api/assets/frame-30");
        Assert.Equal(HttpStatusCode.NoContent, deleteFrame.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/frame-30")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.DeleteAsync("/api/assets/frame-30")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.DeleteAsync("/api/assets/logo-custom.svg")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/logo-custom.svg")).StatusCode);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task InvalidAssetWritesReturnFieldErrorsAndDoNotChangeData(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        foreach (var invalidId in new[] { "frame-256", "frame-01", "body-0", "logo-/evil.svg", "bogus-1", "frame-" })
        {
            var response = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", new AssetWriteRequest
            {
                Id = invalidId,
                Graphics = [CatalogApiTestHelpers.Graphic("1")]
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var errors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(response);
            Assert.True(errors.ContainsKey("id"), $"Expected id error for '{invalidId}'.");
        }

        var zeroSize = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets", CatalogApiTestHelpers.FrameRequest("frame-30", graphicSize: 0));
        Assert.Equal(HttpStatusCode.BadRequest, zeroSize.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(zeroSize))
            .ContainsKey("graphics[0].graphicSize"));

        var unsafeTransform = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets",
            CatalogApiTestHelpers.FrameRequest("frame-30", topLeft: "translate(1,2) url(http://evil)"));
        Assert.Equal(HttpStatusCode.BadRequest, unsafeTransform.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(unsafeTransform))
            .ContainsKey("graphics[0].topLeft"));

        var longTransform = "translate(0)".PadRight(1001);
        var oversized = new AssetWriteRequest
        {
            Id = "frame-30",
            Graphics = [CatalogApiTestHelpers.Graphic("30", topLeft: longTransform,
                topRight: longTransform, bottomLeft: longTransform)]
        };
        var rejected = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", oversized);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var transformErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(rejected);
        foreach (var field in new[] { "topLeft", "topRight", "bottomLeft" })
            Assert.Contains($"graphics[0].{field}", transformErrors.Keys);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/frame-30")).StatusCode);

        var wrongGraphicId = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets", CatalogApiTestHelpers.FrameRequest("frame-30", graphicId: "31"));
        Assert.Equal(HttpStatusCode.BadRequest, wrongGraphicId.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(wrongGraphicId))
            .ContainsKey("graphics[0].graphicId"));

        var tooManyGraphics = CatalogApiTestHelpers.FrameRequest("frame-30");
        tooManyGraphics = tooManyGraphics with
        {
            Graphics = [CatalogApiTestHelpers.Graphic("30"), CatalogApiTestHelpers.Graphic("30")]
        };
        var frameCount = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", tooManyGraphics);
        Assert.Equal(HttpStatusCode.BadRequest, frameCount.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(frameCount)).ContainsKey("graphics"));

        var duplicateBody = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
        {
            graphics[1] = CatalogApiTestHelpers.Graphic("22-0000", code: 2);
        });
        var duplicateResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", duplicateBody);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateResponse.StatusCode);
        var duplicateErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(duplicateResponse);
        Assert.True(duplicateErrors.ContainsKey("graphics[1].graphicId"));
        Assert.True(duplicateErrors.ContainsKey("graphics"));
        Assert.Contains(duplicateErrors["graphics"], message => message.Contains("22-0001", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/body-22")).StatusCode);

        var wrongPrefix = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
        {
            graphics[0] = CatalogApiTestHelpers.Graphic("23-0000");
        });
        var wrongPrefixResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", wrongPrefix);
        Assert.Equal(HttpStatusCode.BadRequest, wrongPrefixResponse.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(wrongPrefixResponse))
            .ContainsKey("graphics[0].graphicId"));

        var missingBody = CatalogApiTestHelpers.BodyRequest("body-22", 22);
        missingBody = missingBody with { Graphics = missingBody.Graphics!.Take(15).ToList() };
        var missingResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", missingBody);
        Assert.Equal(HttpStatusCode.BadRequest, missingResponse.StatusCode);
        var missingErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(missingResponse);
        Assert.True(missingErrors.ContainsKey("graphics"));

        Assert.Equal(HttpStatusCode.NoContent, (await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/assets/frame-0", CatalogApiTestHelpers.FrameRequest("frame-0"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/assets/ball-0", CatalogApiTestHelpers.BallRequest("ball-0"))).StatusCode);

        var before = await host.Client.GetStringAsync("/api/assets/frame-0");
        var rejectedReplace = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/assets/frame-0",
            CatalogApiTestHelpers.FrameRequest("frame-0", topLeft: "rotate(10deg)"));
        Assert.Equal(HttpStatusCode.BadRequest, rejectedReplace.StatusCode);
        Assert.Equal(before, await host.Client.GetStringAsync("/api/assets/frame-0"));

        var pathLogo = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets",
            CatalogApiTestHelpers.LogoRequest(
                "logo-custom.svg", "../custom.svg", "image/svg+xml",
                CatalogApiTestHelpers.SvgLogoBytes(CatalogApiTestHelpers.SimpleSvgLogo())));
        Assert.Equal(HttpStatusCode.BadRequest, pathLogo.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(pathLogo))
            .ContainsKey("logo.fileName"));

        var badBase64 = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", new AssetWriteRequest
        {
            Id = "logo-custom.svg",
            Logo = new LogoWriteRequest
            {
                FileName = "custom.svg",
                MediaType = "image/svg+xml",
                ContentBase64 = "not-base64!"
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, badBase64.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(badBase64))
            .ContainsKey("logo.contentBase64"));

        var missingLogo = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", new AssetWriteRequest
        {
            Id = "logo-custom.svg"
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingLogo.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(missingLogo)).ContainsKey("logo"));

        var missingPut = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/assets/frame-200", CatalogApiTestHelpers.FrameRequest("frame-200"));
        Assert.Equal(HttpStatusCode.NotFound, missingPut.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task ContentValidationRejectsUnsafeUploadsAndAcceptsSupportedRasters(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var rasterCases = new (MagickFormat Format, string Extension, string MediaType)[]
        {
            (MagickFormat.Png, "png", "image/png"),
            (MagickFormat.Jpeg, "jpg", "image/jpeg"),
            (MagickFormat.Gif, "gif", "image/gif"),
            (MagickFormat.Bmp, "bmp", "image/bmp"),
            (MagickFormat.WebP, "webp", "image/webp"),
            (MagickFormat.Tiff, "tiff", "image/tiff")
        };
        foreach (var raster in rasterCases)
        {
            var bytes = CatalogApiTestHelpers.RasterBytes(raster.Format);
            var request = CatalogApiTestHelpers.LogoRequest(
                $"logo-raster.{raster.Extension}",
                $"raster.{raster.Extension}",
                raster.MediaType,
                bytes);
            var response = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var detail = await CatalogApiTestHelpers.ReadAsync<AssetDetailResponse>(
                await host.Client.GetAsync($"/api/assets/logo-raster.{raster.Extension}"));
            Assert.Equal(raster.MediaType, detail.Logo!.MediaType);
            Assert.Equal(bytes, Convert.FromBase64String(detail.Logo.ContentBase64));
        }

        var pngBytes = CatalogApiTestHelpers.RasterBytes(MagickFormat.Png);
        var mismatched = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets",
            CatalogApiTestHelpers.LogoRequest("logo-mismatch.png", "mismatch.png", "image/jpeg", pngBytes));
        Assert.Equal(HttpStatusCode.BadRequest, mismatched.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(mismatched))
            .ContainsKey("logo.mediaType"));

        var unsupported = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets",
            CatalogApiTestHelpers.LogoRequest("logo-bad.png", "bad.png", "image/png", [1, 2, 3]));
        Assert.Equal(HttpStatusCode.BadRequest, unsupported.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(unsupported))
            .ContainsKey("logo.contentBase64"));

        var tooWide = CatalogApiTestHelpers.RasterBytes(MagickFormat.Png, 8193, 16);
        var oversizedDimension = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets",
            CatalogApiTestHelpers.LogoRequest("logo-wide.png", "wide.png", "image/png", tooWide));
        Assert.Equal(HttpStatusCode.BadRequest, oversizedDimension.StatusCode);
        var dimensionErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(oversizedDimension);
        Assert.Contains(dimensionErrors["logo.contentBase64"], message => message.Contains("8192", StringComparison.Ordinal));

        var invalidSvgLogos = new (string Name, string Svg)[]
        {
            ("negative-width.svg", """<svg viewBox="0 0 24 24" width="-1" height="24"/>"""),
            ("zero-height.svg", """<svg viewBox="0 0 24 24" height="0px"/>"""),
            ("malformed.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><rect"),
            ("dtd.svg", "<!DOCTYPE svg [<!ENTITY x \"boom\">]><svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><title>&x;</title></svg>"),
            ("script.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><script>alert(1)</script></svg>"),
            ("event.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" onload=\"alert(1)\"><rect width=\"24\" height=\"24\" /></svg>"),
            ("external.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><image href=\"https://example.com/x.png\" width=\"24\" height=\"24\" /></svg>"),
            ("paint.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><rect width=\"24\" height=\"24\" fill=\"url(https://example.com/x)\" /></svg>"),
            ("transform.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><g transform=\"url(#evil)\"><rect width=\"24\" height=\"24\" /></g></svg>"),
            ("dimensions.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 0 24\"><rect width=\"24\" height=\"24\" /></svg>"),
            ("missing-dimensions.svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"24\" height=\"24\" /></svg>")
        };

        var originalLogo = await host.Client.GetStringAsync("/api/assets/logo-facebook.svg");
        foreach (var (name, svg) in invalidSvgLogos)
        {
            var response = await CatalogApiTestHelpers.PutJsonAsync(
                host.Client,
                "/api/assets/logo-facebook.svg",
                CatalogApiTestHelpers.LogoRequest(
                    "logo-facebook.svg", "facebook.svg", "image/svg+xml", Encoding.UTF8.GetBytes(svg)));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var errors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(response);
            Assert.True(errors.ContainsKey("logo.contentBase64"), $"Expected content error for {name}.");
        }

        Assert.Equal(originalLogo, await host.Client.GetStringAsync("/api/assets/logo-facebook.svg"));

        var hugeSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><title>" +
                      new string('a', 1_000_001) + "</title></svg>";
        var hugeResponse = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/assets/logo-facebook.svg",
            CatalogApiTestHelpers.LogoRequest(
                "logo-facebook.svg", "facebook.svg", "image/svg+xml", Encoding.UTF8.GetBytes(hugeSvg)));
        Assert.Equal(HttpStatusCode.BadRequest, hugeResponse.StatusCode);

        var originalFrame = await host.Client.GetStringAsync("/api/assets/frame-0");
        var invalidGraphic = CatalogApiTestHelpers.FrameRequest(
            "frame-0",
            graphicData: "<script>alert(1)</script>");
        var graphicResponse = await CatalogApiTestHelpers.PutJsonAsync(host.Client, "/api/assets/frame-0", invalidGraphic);
        Assert.Equal(HttpStatusCode.BadRequest, graphicResponse.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(graphicResponse))
            .ContainsKey("graphics[0].graphicData"));
        Assert.Equal(originalFrame, await host.Client.GetStringAsync("/api/assets/frame-0"));

        var excessiveBody = CatalogApiTestHelpers.LogoRequest(
            "logo-huge.svg", "huge.svg", "image/svg+xml", [1]);
        excessiveBody = excessiveBody with
        {
            Logo = excessiveBody.Logo! with { ContentBase64 = new string('A', 2_800_000) }
        };
        var excessiveResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", excessiveBody);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, excessiveResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/logo-huge.svg")).StatusCode);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task DeleteProtectsAssetsReferencedByTemplates(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var referencedSeedDelete = await host.Client.DeleteAsync("/api/assets/frame-0");
        Assert.Equal(HttpStatusCode.Conflict, referencedSeedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/api/assets/frame-0")).StatusCode);

        var createFrame = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client, "/api/assets", CatalogApiTestHelpers.FrameRequest("frame-30"));
        Assert.Equal(HttpStatusCode.Created, createFrame.StatusCode);

        var template = CatalogApiTestHelpers.TemplateRequest(105, "Uses Frame 30", frame: 30);
        var createTemplate = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", template);
        Assert.Equal(HttpStatusCode.Created, createTemplate.StatusCode);

        var protectedDelete = await host.Client.DeleteAsync("/api/assets/frame-30");
        Assert.Equal(HttpStatusCode.Conflict, protectedDelete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/api/assets/frame-30")).StatusCode);

        var deleteTemplate = await host.Client.DeleteAsync("/api/templates/105");
        Assert.Equal(HttpStatusCode.NoContent, deleteTemplate.StatusCode);

        var deleteFrame = await host.Client.DeleteAsync("/api/assets/frame-30");
        Assert.Equal(HttpStatusCode.NoContent, deleteFrame.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/assets/frame-30")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.DeleteAsync("/api/assets/frame-30")).StatusCode);
    }
}
