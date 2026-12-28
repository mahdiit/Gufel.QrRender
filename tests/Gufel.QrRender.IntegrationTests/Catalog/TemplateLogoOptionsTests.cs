using System.Drawing;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Api.Infrastructure.Storage;
using Gufel.QrRender.Models;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public class TemplateLogoOptionsTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    public static TheoryData<StorageProvider> Providers => CatalogProviderTestData.Providers;

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task SeededTemplatesExposeLogoOptionsAndAccessibleTwitterColor(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var vk = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/7"));
        Assert.Equal("VK", vk.Name);
        Assert.Equal("instagram.svg", vk.Logo);
        Assert.Equal("#FFFFFF", vk.LogoBackground);
        Assert.Equal(2, vk.LogoPadding);

        var twitter = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/5"));
        Assert.Equal("Twitter", twitter.Name);
        Assert.Equal("twitter.svg", twitter.Logo);
        Assert.Equal("#1A91DA", twitter.BodyColor);
        Assert.Equal("#1A91DA", twitter.FrameColor);
        Assert.Equal("#1A91DA", twitter.BallColor);
        Assert.Null(twitter.LogoBackground);
        Assert.Null(twitter.LogoPadding);
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task TemplateLogoOptionsRoundTripThroughCrudAndRender(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);
        var request = CatalogApiTestHelpers.TemplateRequest(
            105, "Logo Plate", frame: 0, ball: 0, body: 6, logo: "facebook.svg") with
        {
            BodyColor = "#112233",
            FrameColor = "#223344",
            BallColor = "#334455",
            BackgroundColor = "#FFFFFF",
            QuietZonePixel = 60,
            LogoBackground = "#FFFFFF",
            LogoPadding = 1.5
        };

        var create = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", request);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(create);
        Assert.Equal("#FFFFFF", created.LogoBackground);
        Assert.Equal(1.5, created.LogoPadding);

        var detail = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/105"));
        Assert.Equal("#FFFFFF", detail.LogoBackground);
        Assert.Equal(1.5, detail.LogoPadding);

        var render = await host.Client.GetAsync(
            "/QrCode?templateId=105&exportType=Svg&payload=sample&level=M");
        Assert.Equal(HttpStatusCode.OK, render.StatusCode);
        var actualSvg = await render.Content.ReadAsStringAsync();
        var plate = Assert.Single(XElement.Parse(actualSvg).Descendants(Svg + "rect"),
            rect => (string?)rect.Attribute("width") == "400" && (string?)rect.Attribute("height") == "400");
        Assert.Equal("rgb(255, 255, 255)", (string?)plate.Attribute("fill"));
        Assert.Equal(NormalizeGeneratedIds(BuildExpectedSvg()), NormalizeGeneratedIds(actualSvg));

        var cleared = request with { LogoBackground = null, LogoPadding = null };
        Assert.Equal(HttpStatusCode.NoContent,
            (await CatalogApiTestHelpers.PutJsonAsync(host.Client, "/api/templates/105", cleared)).StatusCode);
        var clearedDetail = await CatalogApiTestHelpers.ReadAsync<TemplateResponse>(
            await host.Client.GetAsync("/api/templates/105"));
        Assert.Null(clearedDetail.LogoBackground);
        Assert.Null(clearedDetail.LogoPadding);

        var clearedRender = await host.Client.GetAsync(
            "/QrCode?templateId=105&exportType=Svg&payload=sample&level=M");
        Assert.Equal(HttpStatusCode.OK, clearedRender.StatusCode);
        var clearedSvg = await clearedRender.Content.ReadAsStringAsync();
        Assert.DoesNotContain(XElement.Parse(clearedSvg).Descendants(Svg + "rect"), rect =>
            (string?)rect.Attribute("width") == "400" && (string?)rect.Attribute("height") == "400");
        Assert.NotEqual(NormalizeGeneratedIds(actualSvg), NormalizeGeneratedIds(clearedSvg));
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task TemplateLogoOptionsAreValidated(StorageProvider provider)
    {
        await using var host = await CatalogTestHost.CreateAsync(provider);

        var invalidColor = CatalogApiTestHelpers.TemplateRequest(
            107, "Invalid Color", frame: 0, ball: 0, body: 6, logo: "facebook.svg") with
        {
            LogoBackground = "not-a-color"
        };
        var colorResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", invalidColor);
        Assert.Equal(HttpStatusCode.BadRequest, colorResponse.StatusCode);
        var colorErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(colorResponse);
        Assert.True(colorErrors.ContainsKey("logoBackground"));
        Assert.Contains("hexadecimal", colorErrors["logoBackground"][0], StringComparison.OrdinalIgnoreCase);

        var invalidPadding = CatalogApiTestHelpers.TemplateRequest(
            108, "Invalid Padding", frame: 0, ball: 0, body: 6, logo: "facebook.svg") with
        {
            LogoPadding = -1
        };
        var paddingResponse = await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", invalidPadding);
        Assert.Equal(HttpStatusCode.BadRequest, paddingResponse.StatusCode);
        var paddingErrors = await CatalogApiTestHelpers.ReadValidationErrorsAsync(paddingResponse);
        Assert.True(paddingErrors.ContainsKey("logoPadding"));
        Assert.Contains("zero or greater", paddingErrors["logoPadding"][0], StringComparison.OrdinalIgnoreCase);

        var validWithoutLogo = CatalogApiTestHelpers.TemplateRequest(
            109, "Plain", frame: 0, ball: 0, body: 0) with
        {
            LogoBackground = "FFFFFF"
        };
        Assert.Equal(HttpStatusCode.Created,
            (await CatalogApiTestHelpers.PostJsonAsync(host.Client, "/api/templates", validWithoutLogo)).StatusCode);

        var invalidPaddingOnReplace = CatalogApiTestHelpers.TemplateRequest(
            109, "Plain", frame: 0, ball: 0, body: 0) with
        {
            LogoPadding = -0.5
        };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await CatalogApiTestHelpers.PutJsonAsync(host.Client, "/api/templates/109", invalidPaddingOnReplace)).StatusCode);
    }

    private static string BuildExpectedSvg()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var logoLoader = new LogoLoader(new StaticLogoRepository());
        using var data = QRCodeGenerator.GenerateQrCode("sample", QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(new StaticResourceRepository(logoLoader));
        renderer.SetQRCodeData(data);
        var option = new QrRenderOption(2000)
        {
            Body = 6,
            QuietZone = 60,
            Logo = logoLoader.Load("facebook.svg"),
            LogoBackground = Color.White,
            LogoPadding = 1.5,
            Colors = new QrColors
            {
                Body = ColorTranslator.FromHtml("#112233"),
                Background = Color.White
            }
        };
        option.Eyes.SetFrame(0);
        option.Eyes.SetBall(0);
        option.Eyes.SetFrameColor(ColorTranslator.FromHtml("#223344"));
        option.Eyes.SetBallColor(ColorTranslator.FromHtml("#334455"));
        return renderer.GetGraphic(option).SvgContent;
    }

    private static string NormalizeGeneratedIds(string svg)
        => Regex.Replace(svg, @"([A-Za-z][A-Za-z0-9]*)-[0-9a-f]{32}", "$1-<renderId>");
}
