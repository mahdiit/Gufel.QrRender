using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Properties;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using SkiaSharp;
using Svg.Skia;
using Xunit;
using ZXing;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class ResourceIndexParityTests
{
    private const string ShortPayload = "https://github.com/mahdiit";
    private static readonly string DensePayload =
        string.Concat(Enumerable.Repeat("https://example.com/qr/", 30));
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public static TheoryData<string, byte> RenderCases => new()
    {
        { ShortPayload, 0 },
        { ShortPayload, 6 },
        { DensePayload, 0 },
        { DensePayload, 6 }
    };

    [Theory]
    [MemberData(nameof(RenderCases))]
    public void IndexedRepositoryRendersIdenticalOutputAndDecodesPayload(string payload, byte body)
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var logoLoader = new LogoLoader(new StaticLogoRepository());
        var indexed = new StaticResourceRepository(logoLoader);
        var linear = LinearResourceRepository.Create(logoLoader);
        var option = new QrRenderOption(2000) { Body = body, QuietZone = 60 };

        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var indexedRenderer = new SvgQrCode(indexed);
        indexedRenderer.SetQRCodeData(data);
        using var linearRenderer = new SvgQrCode(linear);
        linearRenderer.SetQRCodeData(data);

        var indexedSvg = indexedRenderer.GetGraphic(option).SvgContent;
        var linearSvg = linearRenderer.GetGraphic(option).SvgContent;

        Assert.Equal(NormalizeGeneratedIds(linearSvg), NormalizeGeneratedIds(indexedSvg));
        Assert.Equal(payload, DecodeSvg(indexedSvg));
    }

    [Fact]
    public void EveryEmbeddedTemplateRendersIdenticallyToLinearLookup()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var logoLoader = new LogoLoader(new StaticLogoRepository());
        var indexed = new StaticResourceRepository(logoLoader);
        var linear = LinearResourceRepository.Create(logoLoader);
        using var data = QRCodeGenerator.GenerateQrCode(ShortPayload, QRCodeGenerator.ECCLevel.M);
        using var indexedRenderer = new SvgQrCode(indexed);
        indexedRenderer.SetQRCodeData(data);
        using var linearRenderer = new SvgQrCode(linear);
        linearRenderer.SetQRCodeData(data);

        foreach (var template in indexed.Templates)
        {
            var indexedSvg = indexedRenderer.GetGraphic(template.Code).SvgContent;
            var linearSvg = linearRenderer.GetGraphic(template.Code).SvgContent;

            Assert.True(
                NormalizeGeneratedIds(linearSvg) == NormalizeGeneratedIds(indexedSvg),
                $"Template {template.Code} rendered differently from the linear lookup baseline.");
        }
    }

    private static string NormalizeGeneratedIds(string svg)
        => Regex.Replace(svg, @"([A-Za-z][A-Za-z0-9]*)-[0-9a-f]{32}", "$1-<renderId>");

    private static string? DecodeSvg(string svg)
    {
        var size = (int)Math.Ceiling((double)XElement.Parse(svg).Attribute("width")!);
        using var image = new SKSvg();
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawPicture(image.FromSvg(svg)!);

        var result = new BarcodeReaderGeneric().Decode(bitmap.Bytes, bitmap.Width, bitmap.Height,
            RGBLuminanceSource.BitmapFormat.BGRA32);
        return result?.Text;
    }

    private sealed class LinearResourceRepository : IResourceRepository
    {
        private readonly ILogoLoader _logoStorage;
        private readonly IReadOnlyList<GraphicDataItem> _graphics;
        private readonly IReadOnlyList<TemplateDataItem> _templates;

        private LinearResourceRepository(
            ILogoLoader logoStorage,
            IReadOnlyList<GraphicDataItem> graphics,
            IReadOnlyList<TemplateDataItem> templates)
        {
            _logoStorage = logoStorage;
            _graphics = graphics;
            _templates = templates;
        }

        public static LinearResourceRepository Create(ILogoLoader logoStorage)
        {
            var graphics = JsonSerializer.Deserialize<IReadOnlyList<GraphicDataItem>>(
                Resources.GraphicData, JsonOptions)!;
            var templates = JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(
                Resources.Template, JsonOptions)!;
            return new LinearResourceRepository(logoStorage, graphics, templates);
        }

        public GraphicDataItem GetGraphic(string id, QrGraphicType graphicType)
        {
            var result = _graphics.FirstOrDefault(x =>
                x.GraphicID == id && x.GraphicTypeCode == (byte)graphicType);
            return result ?? throw new KeyNotFoundException(
                $"Graphic with type '{graphicType}' and ID '{id}' was not found.");
        }

        public QrRenderOption GetTemplate(int templateId)
        {
            var template = _templates.FirstOrDefault(x => x.Code == templateId)
                ?? throw new KeyNotFoundException($"Template with ID {templateId} was not found.");
            return TemplateAsOption(template);
        }

        private QrRenderOption TemplateAsOption(TemplateDataItem template)
        {
            var result = new QrRenderOption(2000);

            if (!string.IsNullOrEmpty(template.BackgroundColor))
                result.Colors.Background = template.BackgroundColor.FromHtml();

            if (!string.IsNullOrEmpty(template.BodyColor))
                result.Colors.Body = template.BodyColor.FromHtml();

            if (!string.IsNullOrEmpty(template.BallColor))
                result.Eyes.SetBallColor(template.BallColor.FromHtml());

            if (!string.IsNullOrEmpty(template.FrameColor))
                result.Eyes.SetFrameColor(template.FrameColor.FromHtml());

            result.Eyes.SetBall(template.Ball);
            result.Body = template.Body;
            result.Eyes.SetFrame(template.Frame);

            if (!string.IsNullOrEmpty(template.BodyColorGradient))
            {
                result.Colors.BackgroundType = template.GradientType switch
                {
                    null => QrColorType.LinearGradient,
                    (byte)QrColorType.Solid => QrColorType.Solid,
                    (byte)QrColorType.LinearGradient => QrColorType.LinearGradient,
                    (byte)QrColorType.RadialGradient => QrColorType.RadialGradient,
                    _ => throw new InvalidDataException(
                        $"Template {template.Code} has unsupported GradientType {template.GradientType}.")
                };
                result.Colors.Gradient = template.BodyColorGradient.FromHtml();
                result.Eyes.HasGradient = template.GradientOnEyes.GetValueOrDefault() == 1;
            }

            if (template.QuietZonePixel is >= 0)
                result.QuietZone = template.QuietZonePixel.Value;
            else if (template.QuietZoneModules is >= 0)
                result.QuietZoneModules = template.QuietZoneModules.Value;

            if (!string.IsNullOrEmpty(template.LogoBackground))
                result.LogoBackground = template.LogoBackground.FromHtml();
            if (template.LogoPadding is { } logoPadding)
                result.LogoPadding = logoPadding;

            if (string.IsNullOrEmpty(template.Logo))
                return result;

            result.Logo = _logoStorage.Load(template.Logo);
            return result;
        }
    }
}
