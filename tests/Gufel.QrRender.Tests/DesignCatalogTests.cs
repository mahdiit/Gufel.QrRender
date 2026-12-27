using System.Globalization;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers;
using Gufel.QrRender.Providers.License;
using Gufel.QrRender.Providers.Storage;
using QRCoder;
using Xunit;

namespace Gufel.QrRender.Tests;

[Collection("QrRender")]
public class DesignCatalogTests
{
    [Fact]
    public void BuiltInCatalogListsAllTemplatesAndGraphics()
    {
        var repository = CreateBuiltInRepository();

        Assert.Equal(DesignPack.CurrentVersion, repository.DesignPackVersion);
        Assert.Equal(29, repository.Templates.Count);
        Assert.Equal(Enumerable.Range(1, 29), repository.Templates.Select(template => template.Code));
        Assert.All(repository.Templates, template => Assert.False(string.IsNullOrWhiteSpace(template.Name)));
        Assert.Equal(new TemplateCatalogItem(1, "Classic"), repository.Templates[0]);
        Assert.Contains(repository.Templates, template => template.Code == 6 && template.Name == "Youtube");
        Assert.Equal(new TemplateCatalogItem(29, "Ember"), repository.Templates[^1]);

        Assert.Equal(Enumerable.Range(0, 25).Select(i => i.ToString(CultureInfo.InvariantCulture)), repository.GetGraphicIds(QrGraphicType.Frame));
        Assert.Equal(Enumerable.Range(0, 28).Select(i => i.ToString(CultureInfo.InvariantCulture)), repository.GetGraphicIds(QrGraphicType.Ball));
        Assert.Equal(336, repository.GetGraphicIds(QrGraphicType.Body).Count);
        Assert.Equal(389, repository.Graphics.Count);
        Assert.Contains(repository.Graphics,
            graphic => graphic.GraphicType == QrGraphicType.Frame && graphic.GraphicId == "24");
        Assert.Contains(repository.Graphics,
            graphic => graphic.GraphicType == QrGraphicType.Ball && graphic.GraphicId == "27");
        Assert.Contains(repository.Graphics,
            graphic => graphic.GraphicType == QrGraphicType.Body && graphic.GraphicId == "21-1111");
        Assert.Equal(Enumerable.Range(0, 22).Select(i => (byte)i), repository.GetBodyStyleIds());

        Assert.True(repository.ContainsTemplate(1));
        Assert.True(repository.ContainsTemplate(29));
        Assert.False(repository.ContainsTemplate(30));
        Assert.True(repository.ContainsGraphic("24", QrGraphicType.Frame));
        Assert.False(repository.ContainsGraphic("25", QrGraphicType.Frame));
        Assert.True(repository.ContainsGraphic("27", QrGraphicType.Ball));
        Assert.False(repository.ContainsGraphic("28", QrGraphicType.Ball));
        Assert.True(repository.ContainsGraphic("1-0000", QrGraphicType.Body));
        Assert.False(repository.ContainsGraphic("22-0000", QrGraphicType.Body));
        Assert.True(repository.ContainsBodyStyle(0));
        Assert.True(repository.ContainsBodyStyle(21));
        Assert.False(repository.ContainsBodyStyle(22));
    }

    [Fact]
    public void DesignPackWithNonconsecutiveIdsAddsTemplatesAndGraphics()
    {
        LicenseManager.SetLicense(LicenseType.OpenSource);
        var pack = DesignPack.FromJson(
            """
            {
              "Version": "1",
              "Templates": [
                {
                  "Code": "41",
                  "Name": "Pack Frame",
                  "Body": "6",
                  "Frame": "40",
                  "Ball": "13",
                  "BodyColor": "#112233",
                  "BackgroundColor": "#FFFFFF"
                },
                { "Code": 105, "Name": "Pack Classic", "Body": 0, "Frame": 0, "Ball": 0 }
              ],
              "Graphics": [
                {
                  "GraphicID": "40",
                  "GraphicTypeCode": 1,
                  "GraphicData": "<rect x=\"15\" y=\"15\" width=\"70\" height=\"70\" style=\"fill:none;\" />",
                  "TopLeft": "",
                  "TopRight": "",
                  "BottomLeft": "",
                  "GraphicSize": 100
                }
              ]
            }
            """);
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack);

        Assert.Equal(31, repository.Templates.Count);
        Assert.Equal(Enumerable.Range(1, 29).Append(41).Append(105),
            repository.Templates.Select(template => template.Code));
        Assert.Contains(repository.Templates, template => template.Code == 41 && template.Name == "Pack Frame");
        Assert.Equal(390, repository.Graphics.Count);
        Assert.True(repository.ContainsTemplate(41));
        Assert.True(repository.ContainsTemplate(105));
        Assert.False(repository.ContainsTemplate(42));
        Assert.Throws<KeyNotFoundException>(() => repository.GetTemplate(42));
        Assert.True(repository.ContainsGraphic("40", QrGraphicType.Frame));
        Assert.False(repository.ContainsGraphic("41", QrGraphicType.Frame));
        Assert.Equal("40", repository.GetGraphicIds(QrGraphicType.Frame)[^1]);
        Assert.Equal("Classic", repository.Templates[0].Name);

        using var qrCodeData = QRCodeGenerator.GenerateQrCode("https://example.com", QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(repository);
        renderer.SetQRCodeData(qrCodeData);

        var (svg, boxSize) = renderer.GetGraphic(41);

        Assert.Equal(2000, boxSize);
        Assert.Contains("<svg", svg);
        Assert.Contains("fill:none", svg);
    }

    [Theory]
    [InlineData(99, 0, 0, "frame graphic ID '99'")]
    [InlineData(0, 99, 0, "ball graphic ID '99'")]
    [InlineData(0, 0, 22, "body graphic ID '22-0000'")]
    public void DesignPackTemplateWithMissingGraphicIdIsRejected(byte frame, byte ball, byte body,
        string expectedMessage)
    {
        var pack = new DesignPack
        {
            Version = DesignPack.CurrentVersion,
            Templates =
            [
                new TemplateDataItem
                {
                    Code = 41,
                    Name = "Invalid Pack Preset",
                    Frame = frame,
                    Ball = ball,
                    Body = body
                }
            ]
        };

        var error = Assert.Throws<InvalidDataException>(() =>
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack));

        Assert.Contains("41", error.Message);
        Assert.Contains(expectedMessage, error.Message);
    }

    [Fact]
    public void DesignPackCannotReplaceBuiltInTemplateCode()
    {
        var pack = new DesignPack
        {
            Version = DesignPack.CurrentVersion,
            Templates = [new TemplateDataItem { Code = 1, Name = "Replacement" }]
        };

        var error = Assert.Throws<InvalidDataException>(() =>
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack));

        Assert.Contains("Code 1", error.Message);
        Assert.Contains("conflicts", error.Message);
    }

    [Fact]
    public void DesignPackWithDuplicateTemplateCodesIsRejected()
    {
        var pack = new DesignPack
        {
            Version = DesignPack.CurrentVersion,
            Templates =
            [
                new TemplateDataItem { Code = 41, Name = "First" },
                new TemplateDataItem { Code = 41, Name = "Second" }
            ]
        };

        var error = Assert.Throws<InvalidDataException>(() =>
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack));

        Assert.Contains("Code 41", error.Message);
    }

    [Fact]
    public void UnsupportedDesignPackVersionIsActionableAndBuiltInCatalogRemainsUsable()
    {
        var jsonError = Assert.Throws<NotSupportedException>(() =>
            DesignPack.FromJson("""{ "Version": 99 }"""));
        Assert.Contains("99", jsonError.Message);
        Assert.Contains(DesignPack.CurrentVersion.ToString(CultureInfo.InvariantCulture), jsonError.Message);
        Assert.Contains("not supported", jsonError.Message, StringComparison.OrdinalIgnoreCase);

        var unsupportedPack = new DesignPack
        {
            Version = 99,
            Templates = [new TemplateDataItem { Code = 41, Name = "Unsupported Pack Preset" }]
        };
        var repositoryError = Assert.Throws<NotSupportedException>(() =>
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), unsupportedPack));
        Assert.Contains("99", repositoryError.Message);
        Assert.Contains(DesignPack.CurrentVersion.ToString(CultureInfo.InvariantCulture), repositoryError.Message);
        Assert.Contains("not supported", repositoryError.Message, StringComparison.OrdinalIgnoreCase);

        LicenseManager.SetLicense(LicenseType.OpenSource);
        var builtIn = CreateBuiltInRepository();
        Assert.Equal(29, builtIn.Templates.Count);
        Assert.Equal(DesignPack.CurrentVersion, builtIn.DesignPackVersion);
        Assert.True(builtIn.ContainsTemplate(1));
        Assert.False(builtIn.ContainsTemplate(41));

        using var qrCodeData = QRCodeGenerator.GenerateQrCode("https://example.com", QRCodeGenerator.ECCLevel.M);
        using var renderer = new SvgQrCode(builtIn);
        renderer.SetQRCodeData(qrCodeData);
        Assert.Contains("<svg", renderer.GetGraphic(1).SvgContent);
    }

    [Fact]
    public void DesignPackInvalidJsonThrowsInvalidDataException()
    {
        var error = Assert.Throws<InvalidDataException>(() => DesignPack.FromJson("{ not json"));

        Assert.Contains("Design pack JSON", error.Message);
    }

    [Fact]
    public void DesignPackWithEmptyOrNullJsonIsRejected()
    {
        var emptyError = Assert.Throws<ArgumentException>(() => DesignPack.FromJson("  "));
        Assert.Contains("must not be empty", emptyError.Message);

        var nullError = Assert.Throws<InvalidDataException>(() => DesignPack.FromJson("null"));
        Assert.Contains("design pack object", nullError.Message);
    }

    [Fact]
    public void DesignPackNullCollectionsAreTreatedAsEmpty()
    {
        var pack = new DesignPack
        {
            Templates = null!,
            Graphics = null!
        };

        Assert.Empty(pack.Templates);
        Assert.Empty(pack.Graphics);
    }

    [Fact]
    public void DesignPackWithNonPositiveTemplateCodeIsRejected()
    {
        var pack = new DesignPack
        {
            Version = DesignPack.CurrentVersion,
            Templates = [new TemplateDataItem { Code = 0, Name = "Zero" }]
        };

        var error = Assert.Throws<InvalidDataException>(() =>
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack));

        Assert.Contains("greater than zero", error.Message);
        Assert.Contains("0", error.Message);
    }

    [Fact]
    public void DesignPackWithNonNumericGraphicIdIsSortedAfterNumericIds()
    {
        var pack = new DesignPack
        {
            Version = DesignPack.CurrentVersion,
            Graphics =
            [
                new GraphicDataItem
                {
                    GraphicID = "custom",
                    GraphicTypeCode = (byte)QrGraphicType.Frame,
                    GraphicData = "<rect x=\"15\" y=\"15\" width=\"70\" height=\"70\" />",
                    GraphicSize = 100
                }
            ]
        };
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), pack);

        var frameIds = repository.GetGraphicIds(QrGraphicType.Frame);

        Assert.Equal("custom", frameIds[^1]);
        Assert.True(repository.ContainsGraphic("custom", QrGraphicType.Frame));
    }

    [Fact]
    public void UnsupportedGraphicTypeIsRejectedByCatalog()
    {
        var repository = CreateBuiltInRepository();

        var error = Assert.Throws<ArgumentOutOfRangeException>(
            () => repository.GetGraphicIds((QrGraphicType)99));

        Assert.Contains("99", error.Message);
    }

    [Fact]
    public void NullGraphicIdIsNotContainedInCatalog()
    {
        var repository = CreateBuiltInRepository();

        Assert.False(repository.ContainsGraphic(null!, QrGraphicType.Frame));
    }

    private static StaticResourceRepository CreateBuiltInRepository()
    {
        return new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
    }
}
