using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gufel.QrRender.Api.Features.Assets;
using Gufel.QrRender.Api.Features.Rendering;
using Gufel.QrRender.Api.Features.Rendering.GetByOption;
using Gufel.QrRender.Api.Features.Rendering.GetByTemplateId;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class CatalogRenderingTests
{
    public static TheoryData<StorageProvider> Providers => CatalogProviderTestData.Providers;

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task AllSeededTemplatesRenderLikeEmbeddedBaseline(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        LicenseManager.SetLicense(LicenseType.OpenSource);
        const string payload = "https://github.com/mahdiit";
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var baselineRenderer = new SvgQrCode(
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository())));
        baselineRenderer.SetQRCodeData(data);

        for (var templateId = 1; templateId <= 29; templateId++)
        {
            var response = await host.Client.GetAsync(
                $"/QrCode?templateId={templateId}&exportType=Svg&payload={Uri.EscapeDataString(payload)}&level=M");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
            var actualSvg = await response.Content.ReadAsStringAsync();
            var expectedSvg = baselineRenderer.GetGraphic(templateId: templateId).SvgContent;
            Assert.True(
                NormalizeGeneratedIds(expectedSvg) == NormalizeGeneratedIds(actualSvg),
                $"Template {templateId} rendered differently from the embedded baseline.");
        }
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task TemplateChangesAndDeletionsAreVisibleToRendering(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        var svgLogo = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\">" +
                      "<rect width=\"24\" height=\"24\" fill=\"#ff0000\" /></svg>";
        var createLogo = await CatalogApiTestHelpers.PostJsonAsync(
            host.Client,
            "/api/assets",
            CatalogApiTestHelpers.LogoRequest(
                "logo-dynamic.svg", "dynamic.svg", "image/svg+xml", Encoding.UTF8.GetBytes(svgLogo)));
        Assert.Equal(HttpStatusCode.Created, createLogo.StatusCode);

        var template = CatalogApiTestHelpers.TemplateRequest(
            105, "Dynamic", frame: 0, ball: 0, body: 6, logo: "dynamic.svg") with
        {
            BodyColor = "ABC",
            FrameColor = "#112233",
            BallColor = "#112233",
            BodyColorGradient = "123456",
            GradientType = 1,
            GradientOnEyes = 1
        };
        Assert.Equal(HttpStatusCode.Created,
            (await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", template)).StatusCode);

        var first = await host.Client.GetAsync(
            "/QrCode?templateId=105&exportType=Svg&payload=sample&level=M");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstSvg = await first.Content.ReadAsStringAsync();
        Assert.Contains("#ff0000", firstSvg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("rgb(170, 187, 204)", firstSvg, StringComparison.Ordinal);
        Assert.Contains("rgb(18, 52, 86)", firstSvg, StringComparison.Ordinal);
        Assert.Contains("<linearGradient", firstSvg, StringComparison.Ordinal);

        var newLogoSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\">" +
                         "<rect width=\"24\" height=\"24\" fill=\"#00ff00\" /></svg>";
        Assert.Equal(HttpStatusCode.NoContent, (await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/assets/logo-dynamic.svg",
            CatalogApiTestHelpers.LogoRequest(
                "logo-dynamic.svg", "dynamic.svg", "image/svg+xml",
                Encoding.UTF8.GetBytes(newLogoSvg)))).StatusCode);

        var updatedTemplate = template with
        {
            Name = "Dynamic Updated",
            BodyColor = "#223344",
            FrameColor = "#334455",
            BallColor = "#445566",
            BackgroundColor = "#FAFAFA",
            BodyColorGradient = "#654321",
            GradientType = 2,
            GradientOnEyes = 0,
            QuietZonePixel = 12,
            QuietZoneModules = null,
            Body = 0,
            Logo = null
        };
        Assert.Equal(HttpStatusCode.NoContent, (await CatalogApiTestHelpers.PutJsonAsync(
            host.Client, "/api/templates/105", updatedTemplate)).StatusCode);
        var second = await host.Client.GetAsync(
            "/QrCode?templateId=105&exportType=Svg&payload=sample&level=M");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondSvg = await second.Content.ReadAsStringAsync();
        Assert.DoesNotContain("#ff0000", secondSvg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#00ff00", secondSvg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("rgb(34, 51, 68)", secondSvg, StringComparison.Ordinal);
        Assert.Contains("rgb(101, 67, 33)", secondSvg, StringComparison.Ordinal);
        Assert.Contains("<radialGradient", secondSvg, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NoContent, (await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/templates/105",
            updatedTemplate with { Logo = "dynamic.svg" })).StatusCode);
        var third = await host.Client.GetAsync(
            "/QrCode?templateId=105&exportType=Svg&payload=sample&level=M");
        var thirdSvg = await third.Content.ReadAsStringAsync();
        Assert.Contains("#00ff00", thirdSvg, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.DeleteAsync("/api/templates/105")).StatusCode);
        var deleted = await host.Client.GetAsync(
            "/QrCode?templateId=105&exportType=Svg&payload=sample&level=M");
        Assert.Equal(HttpStatusCode.BadRequest, deleted.StatusCode);
        var deletedErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(deleted);
        Assert.True(deletedErrors.ContainsKey("templateId"));
        Assert.Contains("105", deletedErrors["templateId"][0], StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.DeleteAsync("/api/templates/3")).StatusCode);
        var deletedBuiltIn = await host.Client.GetAsync(
            "/QrCode?templateId=3&exportType=Svg&payload=sample&level=M");
        Assert.Equal(HttpStatusCode.BadRequest, deletedBuiltIn.StatusCode);
        var builtInErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(deletedBuiltIn);
        Assert.True(builtInErrors.ContainsKey("templateId"));
        Assert.Contains("Available template IDs:", builtInErrors["templateId"][0], StringComparison.Ordinal);
        Assert.DoesNotContain("3", builtInErrors["templateId"][0].Split(':').Last()
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task ReplacingBundledLogoUsesDatabaseContentNotEmbeddedCache(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        var replacement = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\">" +
                          "<rect width=\"24\" height=\"24\" fill=\"#abcdef\" /></svg>";
        var replace = await CatalogApiTestHelpers.PutJsonAsync(
            host.Client,
            "/api/assets/logo-facebook.svg",
            CatalogApiTestHelpers.LogoRequest(
                "logo-facebook.svg", "facebook.svg", "image/svg+xml",
                Encoding.UTF8.GetBytes(replacement)));
        Assert.Equal(HttpStatusCode.NoContent, replace.StatusCode);

        var response = await host.Client.GetAsync(
            "/QrCode?templateId=3&exportType=Svg&payload=sample&level=M");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var svg = await response.Content.ReadAsStringAsync();
        Assert.Contains("#abcdef", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#3B5998", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task OptionRenderingUsesLiveCatalogAndValidatesRequests(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        await CreateMarkedEyeAsset(host.Client, "frame-30", "frame-a", QrGraphicType.Frame);
        await CreateMarkedEyeAsset(host.Client, "frame-31", "frame-b", QrGraphicType.Frame);
        await CreateMarkedEyeAsset(host.Client, "frame-32", "frame-c", QrGraphicType.Frame);
        await CreateMarkedEyeAsset(host.Client, "ball-30", "ball-a", QrGraphicType.Ball);
        await CreateMarkedEyeAsset(host.Client, "ball-31", "ball-b", QrGraphicType.Ball);
        await CreateMarkedEyeAsset(host.Client, "ball-32", "ball-c", QrGraphicType.Ball);
        var bodyRequest = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
        {
            for (var index = 0; index < graphics.Count; index++)
                graphics[index] = graphics[index] with
                {
                    GraphicData = $"<rect id=\"body-mark-{index}\" x=\"0\" y=\"0\" width=\"100\" height=\"100\" />"
                };
        });
        Assert.Equal(HttpStatusCode.Created,
            (await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", bodyRequest)).StatusCode);

        var request = CatalogApiTestHelpers.RenderOptionRequest(
            body: 22,
            backgroundType: QrColorType.LinearGradient,
            gradient: "FF0000",
            hasGradient: true,
            boxSize: 512);
        request = request with
        {
            Option = request.Option with
            {
                Eyes = new QrEyesViewModel
                {
                    UpperLeft = Eye(30, 30),
                    UpperRight = Eye(31, 31),
                    LowerLeft = Eye(32, 32),
                    HasGradient = true
                }
            }
        };
        var response = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var svg = await response.Content.ReadAsStringAsync();
        Assert.Contains("frame-a", svg, StringComparison.Ordinal);
        Assert.Contains("frame-b", svg, StringComparison.Ordinal);
        Assert.Contains("frame-c", svg, StringComparison.Ordinal);
        Assert.Contains("ball-a", svg, StringComparison.Ordinal);
        Assert.Contains("ball-b", svg, StringComparison.Ordinal);
        Assert.Contains("ball-c", svg, StringComparison.Ordinal);
        Assert.Contains("body-mark-", svg, StringComparison.Ordinal);
        Assert.Contains("<linearGradient", svg, StringComparison.Ordinal);
        Assert.Contains("rgb(255, 0, 0)", svg, StringComparison.Ordinal);

        var explicitZero = CatalogApiTestHelpers.RenderOptionRequest(
            quietZone: 0, quietZoneModules: 9, boxSize: 512);
        var zeroSvg = await (await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", explicitZero))
            .Content.ReadAsStringAsync();
        var zeroRoot = XElement.Parse(zeroSvg);
        Assert.Equal(512d, double.Parse((string)zeroRoot.Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture), 6);
        Assert.Equal("translate(0,0)", (string?)zeroRoot.Element(XName.Get("g", "http://www.w3.org/2000/svg"))!.Attribute("transform"));

        using var qrData = QRCodeGenerator.GenerateQrCode("sample", QRCodeGenerator.ECCLevel.M);
        var moduleCount = qrData.ModuleMatrix.Count - 8;
        var moduleRequest = CatalogApiTestHelpers.RenderOptionRequest(
            quietZone: null, quietZoneModules: 6, boxSize: 512);
        var moduleSvg = await (await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", moduleRequest))
            .Content.ReadAsStringAsync();
        var moduleRoot = XElement.Parse(moduleSvg);
        var expectedWidth = 512d + 2 * 6 * (512d / moduleCount);
        Assert.Equal(expectedWidth,
            double.Parse((string)moduleRoot.Attribute("width")!, System.Globalization.CultureInfo.InvariantCulture), 6);

        var missingOptionJson = """
            {"payload":"sample","option":null,"exportType":"Svg","level":"M"}
            """;
        var missingOption = await host.Client.PostAsync(
            "/QrCode", new StringContent(missingOptionJson, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, missingOption.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(missingOption)).ContainsKey("Option"));

        var omitted = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode",
            new { payload = "sample", exportType = "Svg", level = "M" });
        Assert.Equal(HttpStatusCode.BadRequest, omitted.StatusCode);
        Assert.Contains("Option", (await CatalogApiTestHelpers.ReadValidationErrorsAsync(omitted)).Keys);

        var incompleteGradient = CatalogApiTestHelpers.RenderOptionRequest(
            backgroundType: QrColorType.RadialGradient, gradient: null);
        var gradientResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", incompleteGradient);
        Assert.Equal(HttpStatusCode.BadRequest, gradientResponse.StatusCode);
        var gradientErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(gradientResponse);
        Assert.True(gradientErrors.ContainsKey("Option.Colors.Gradient"));

        var invalidBackgroundType = CatalogApiTestHelpers.RenderOptionRequest();
        invalidBackgroundType = invalidBackgroundType with
        {
            Option = invalidBackgroundType.Option with
            {
                Colors = new QrColorsViewModel
                {
                    Body = "#000000",
                    Background = "#FFFFFF",
                    BackgroundType = (QrColorType)99
                }
            }
        };
        var backgroundResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", invalidBackgroundType);
        Assert.Equal(HttpStatusCode.BadRequest, backgroundResponse.StatusCode);
        Assert.True((await CatalogApiTestHelpers.ReadValidationErrorsAsync(backgroundResponse))
            .ContainsKey("Option.Colors.BackgroundType"));

        var missingAssets = CatalogApiTestHelpers.RenderOptionRequest(body: 77, frame: 200, ball: 200);
        var missingAssetsResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", missingAssets);
        Assert.Equal(HttpStatusCode.BadRequest, missingAssetsResponse.StatusCode);
        var missingAssetErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(missingAssetsResponse);
        Assert.True(missingAssetErrors.ContainsKey("Option.Body"));
        Assert.True(missingAssetErrors.ContainsKey("Option.Eyes.UpperLeft.Frame"));
        Assert.True(missingAssetErrors.ContainsKey("Option.Eyes.UpperLeft.Ball"));
        Assert.True(missingAssetErrors.ContainsKey("Option.Eyes.UpperRight.Frame"));
        Assert.True(missingAssetErrors.ContainsKey("Option.Eyes.LowerLeft.Ball"));

        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.DeleteAsync("/api/assets/frame-30")).StatusCode);
        var deletedFrame = CatalogApiTestHelpers.RenderOptionRequest(frame: 30);
        deletedFrame = deletedFrame with
        {
            Option = deletedFrame.Option with
            {
                Eyes = new QrEyesViewModel
                {
                    UpperLeft = Eye(30, 0),
                    UpperRight = Eye(0, 0),
                    LowerLeft = Eye(0, 0)
                }
            }
        };
        var deletedFrameResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", deletedFrame);
        Assert.Equal(HttpStatusCode.BadRequest, deletedFrameResponse.StatusCode);
        var deletedFrameErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(deletedFrameResponse);
        Assert.True(deletedFrameErrors.ContainsKey("Option.Eyes.UpperLeft.Frame"));
        Assert.DoesNotContain("30", deletedFrameErrors["Option.Eyes.UpperLeft.Frame"][0]
            .Split(':').Last()
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("31", deletedFrameErrors["Option.Eyes.UpperLeft.Frame"][0]);

        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.DeleteAsync("/api/assets/body-22")).StatusCode);
        var deletedStyle = CatalogApiTestHelpers.RenderOptionRequest(body: 22);
        var deletedStyleResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/QrCode", deletedStyle);
        Assert.Equal(HttpStatusCode.BadRequest, deletedStyleResponse.StatusCode);
        var deletedStyleErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(deletedStyleResponse);
        Assert.True(deletedStyleErrors.ContainsKey("Option.Body"));
        Assert.Contains("0", deletedStyleErrors["Option.Body"][0]);
        Assert.DoesNotContain("22", deletedStyleErrors["Option.Body"][0]
            .Split(':').Last()
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task BothRenderRoutesPreserveExportContracts(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        foreach (var route in new[] { "GET", "POST" })
        {
            foreach (var export in new[]
                     {
                         (UiExportType.Svg, "image/svg+xml", "output.svg", "3C737667"),
                         (UiExportType.Png, "image/png", "output.png", "89504E47"),
                         (UiExportType.Pdf, "application/pdf", "output.pdf", "25504446")
                     })
            {
                var defaultResponse = await SendRenderAsync(host.Client, route, export.Item1, null);
                Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
                Assert.Equal(export.Item2, defaultResponse.Content.Headers.ContentType?.MediaType);
                Assert.Equal(export.Item3, defaultResponse.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
                var bytes = await defaultResponse.Content.ReadAsByteArrayAsync();
                Assert.Equal(export.Item4, Convert.ToHexString(bytes.AsSpan(0, 4)));

                if (export.Item1 != UiExportType.Svg)
                {
                    var magicResponse = await SendRenderAsync(host.Client, route, export.Item1, UiServiceType.MagicNet);
                    Assert.Equal(HttpStatusCode.OK, magicResponse.StatusCode);
                    Assert.Equal(export.Item2, magicResponse.Content.Headers.ContentType?.MediaType);
                    var magicBytes = await magicResponse.Content.ReadAsByteArrayAsync();
                    Assert.Equal(export.Item4, Convert.ToHexString(magicBytes.AsSpan(0, 4)));

                    var skiaResponse = await SendRenderAsync(host.Client, route, export.Item1, UiServiceType.SkiaSharp);
                    Assert.Equal(HttpStatusCode.OK, skiaResponse.StatusCode);
                    Assert.Equal(export.Item2, skiaResponse.Content.Headers.ContentType?.MediaType);
                }
            }

            var inkscape = await SendRenderAsync(host.Client, route, UiExportType.Png, UiServiceType.Inkscape);
            Assert.Equal(HttpStatusCode.NotFound, inkscape.StatusCode);
            Assert.Contains("INKSCAPE_PATH", await inkscape.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task RenderQueryCountIsConstantForShortAndDensePayloads(StorageProvider provider)
    {
        await using var database = await TestDatabase.CreateAsync(provider);
        await using (var setup = database.CreateContext())
        {
            await new CatalogInitializer(setup).InitializeAsync();
        }

        LicenseManager.SetLicense(LicenseType.OpenSource);
        var shortCount = await CountQueriesAsync(database, true, "https://example.com/qr");
        var denseCount = await CountQueriesAsync(
            database, true, string.Concat(Enumerable.Repeat("https://example.com/qr/", 30)));
        Assert.Equal(shortCount, denseCount);
        Assert.Equal(1, shortCount);

        var postShort = await CountQueriesAsync(database, false, "https://example.com/qr");
        var postDense = await CountQueriesAsync(
            database, false, string.Concat(Enumerable.Repeat("https://example.com/qr/", 30)));
        Assert.Equal(postShort, postDense);
        Assert.Equal(1, postShort);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task ConcurrentBodyReplacementNeverMixesVariantsInRenderOutput(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        var generationA = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
        {
            for (var index = 0; index < graphics.Count; index++)
                graphics[index] = graphics[index] with
                {
                    GraphicData = $"<rect id=\"genA-{index}\" x=\"0\" y=\"0\" width=\"100\" height=\"100\" />"
                };
        });
        Assert.Equal(HttpStatusCode.Created,
            (await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/assets", generationA)).StatusCode);

        var densePayload = string.Concat(Enumerable.Repeat("https://example.com/qr/", 30));
        var renderTasks = new List<Task<HttpResponseMessage>>();
        for (var index = 0; index < 12; index++)
        {
            renderTasks.Add(CatalogApiTestHelpers.PostJsonAsync(
                host.Client,
                "/QrCode",
                CatalogApiTestHelpers.RenderOptionRequest(
                    body: 22,
                    payload: densePayload,
                    quietZone: 0,
                    boxSize: 512)));
        }

        var replaceTask = Task.Run(async () =>
        {
            for (var generation = 1; generation <= 4; generation++)
            {
                var marker = $"gen{(char)('A' + generation)}";
                var request = CatalogApiTestHelpers.BodyRequest("body-22", 22, graphics =>
                {
                    for (var index = 0; index < graphics.Count; index++)
                        graphics[index] = graphics[index] with
                        {
                            GraphicData = $"<rect id=\"{marker}-{index}\" x=\"0\" y=\"0\" width=\"100\" height=\"100\" />"
                        };
                });
                var replace = await CatalogApiTestHelpers.PutJsonAsync(host.Client, "/api/assets/body-22", request);
                Assert.Equal(HttpStatusCode.NoContent, replace.StatusCode);
            }
        });

        await Task.WhenAll(renderTasks.Cast<Task>().Append(replaceTask));
        foreach (var renderTask in renderTasks)
        {
            var response = await renderTask;
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var svg = await response.Content.ReadAsStringAsync();
            var markers = Regex.Matches(svg, @"id=""(gen[A-Z])-")
                .Select(match => match.Groups[1].Value)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            Assert.Single(markers);
        }
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task ReadmeRenderExampleKeepsWorkingAfterCatalogChanges(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        var readme = await File.ReadAllTextAsync(Path.Combine(RepositoryPaths.Root, "README.md"));
        var match = Regex.Match(readme, @"GET (?<url>/QrCode\?[^\s`]+)");
        Assert.True(match.Success, "README must contain a GET /QrCode example.");
        var url = match.Groups["url"].Value;

        var template = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/1"));
        var replacement = new TemplateWriteRequest
        {
            Code = template.Code,
            Name = template.Name,
            BodyColor = "#123456",
            FrameColor = template.FrameColor,
            BallColor = template.BallColor,
            BackgroundColor = template.BackgroundColor,
            QuietZonePixel = template.QuietZonePixel,
            QuietZoneModules = template.QuietZoneModules,
            Frame = template.Frame,
            Ball = template.Ball,
            Body = template.Body,
            Logo = template.Logo,
            BodyColorGradient = template.BodyColorGradient,
            GradientOnEyes = template.GradientOnEyes,
            GradientType = template.GradientType
        };
        Assert.Equal(HttpStatusCode.NoContent,
            (await CatalogApiTestHelpers.PutJsonAsync(host.Client, "/api/templates/1", replacement)).StatusCode);

        var response = await host.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("output.png", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal("89504E47", Convert.ToHexString((await response.Content.ReadAsByteArrayAsync()).AsSpan(0, 4)));
    }

    private static async Task CreateMarkedEyeAsset(
        HttpClient client,
        string id,
        string marker,
        QrGraphicType type)
    {
        var key = id[(id.IndexOf('-', StringComparison.Ordinal) + 1)..];
        var request = new AssetWriteRequest
        {
            Id = id,
            Graphics =
            [
                CatalogApiTestHelpers.Graphic(
                    key,
                    $"<rect id=\"{marker}\" x=\"0\" y=\"0\" width=\"100\" height=\"100\" />")
            ]
        };
        var response = await CatalogApiTestHelpers.PostJsonAsync(client, "/api/assets", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        _ = type;
    }

    private static QrEyeViewModel Eye(byte frame, byte ball) => new()
    {
        Frame = frame,
        Ball = ball,
        FrameColor = "#000000",
        BallColor = "#000000"
    };

    private static async Task<HttpResponseMessage> SendRenderAsync(
        HttpClient client,
        string route,
        UiExportType exportType,
        UiServiceType? serviceType)
    {
        if (route == "GET")
        {
            var url = $"/QrCode?templateId=1&exportType={exportType}&payload=sample&level=M";
            if (serviceType is not null)
                url += $"&serviceType={serviceType}";
            return await client.GetAsync(url);
        }

        return await CatalogApiTestHelpers.PostJsonAsync(
            client,
            "/QrCode",
            CatalogApiTestHelpers.RenderOptionRequest(exportType: exportType, serviceType: serviceType));
    }

    private static async Task<int> CountQueriesAsync(
        TestDatabase database,
        bool templateRoute,
        string payload)
    {
        var counter = new CountingCommandInterceptor();
        CatalogDbContext db;
        if (database.Provider == StorageProvider.Sqlite)
        {
            var options = new DbContextOptionsBuilder<SqliteCatalogDbContext>()
                .UseSqlite(TestDatabase.SqliteConnectionString(database.ConnectionString))
                .AddInterceptors(counter)
                .Options;
            db = new SqliteCatalogDbContext(options);
        }
        else
        {
            var options = new DbContextOptionsBuilder<PostgreSqlCatalogDbContext>()
                .UseNpgsql(database.ConnectionString)
                .AddInterceptors(counter)
                .Options;
            db = new PostgreSqlCatalogDbContext(options);
        }

        await using (db)
        {
            var exportService = new QrExportService(new ConfigurationManager());
            if (templateRoute)
            {
                var handler = new GetByTemplateIdHandler(db, new MagickRasterLogoLoader(), exportService);
                var result = await handler.HandleAsync(
                    1, UiExportType.Svg, null, payload, QRCodeGenerator.ECCLevel.M);
                Assert.IsType<Microsoft.AspNetCore.Mvc.FileContentResult>(result);
            }
            else
            {
                var handler = new GetByOptionHandler(db, exportService);
                var request = CatalogApiTestHelpers.RenderOptionRequest(
                    body: 6, payload: payload, exportType: UiExportType.Svg);
                var result = await handler.HandleAsync(request);
                Assert.IsType<Microsoft.AspNetCore.Mvc.FileContentResult>(result);
            }
        }

        return counter.Count;
    }

    private static string NormalizeGeneratedIds(string svg)
        => Regex.Replace(svg, @"([A-Za-z][A-Za-z0-9]*)-[0-9a-f]{32}", "$1-<renderId>");

    private sealed class CountingCommandInterceptor : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }
    }
}
