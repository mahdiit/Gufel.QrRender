using System.Collections;
using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;
using Gufel.QrRender.Providers.Properties;
using Gufel.QrRender.Providers.Storage;
using Xunit;

namespace Gufel.QrRender.Tests;

public class StaticResourceRepositoryTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    [Fact]
    public void RepeatedGraphicLookupsDoNotEnumerateGraphicsList()
    {
        var entries = Enumerable.Range(0, 16)
            .Select(i => new GraphicDataItem
            {
                Code = i,
                GraphicID = Convert.ToString(i, 2).PadLeft(4, '0'),
                GraphicTypeCode = (byte)QrGraphicType.Body,
                GraphicData = $"<rect id=\"{i}\" />",
                GraphicSize = 100
            })
            .ToArray();
        var graphics = new CountingReadOnlyList<GraphicDataItem>(entries);
        var repository = new StaticResourceRepository(
            new LogoLoader(new StaticLogoRepository()), graphics, []);
        var enumerationsAfterConstruction = graphics.EnumerationCount;

        for (var i = 0; i < entries.Length * 10; i++)
        {
            var expected = entries[i % entries.Length];
            var actual = repository.GetGraphic(expected.GraphicID, QrGraphicType.Body);
            Assert.Same(expected, actual);
        }

        Assert.Equal(enumerationsAfterConstruction, graphics.EnumerationCount);
    }

    [Fact]
    public void DuplicateGraphicKeysAreRejected()
    {
        var entries = new[]
        {
            new GraphicDataItem
            {
                GraphicID = "dup",
                GraphicTypeCode = (byte)QrGraphicType.Body,
                GraphicData = "<rect />",
                GraphicSize = 100
            },
            new GraphicDataItem
            {
                GraphicID = "dup",
                GraphicTypeCode = (byte)QrGraphicType.Body,
                GraphicData = "<circle />",
                GraphicSize = 100
            }
        };

        var error = Assert.Throws<InvalidOperationException>(() =>
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), entries, []));

        Assert.Contains("dup", error.Message);
        Assert.Contains(((byte)QrGraphicType.Body).ToString(), error.Message);
    }

    [Fact]
    public void SameGraphicIdAcrossDifferentTypesIsAllowed()
    {
        var entries = new[]
        {
            new GraphicDataItem
            {
                GraphicID = "1",
                GraphicTypeCode = (byte)QrGraphicType.Frame,
                GraphicData = "<rect id=\"frame\" />",
                GraphicSize = 100
            },
            new GraphicDataItem
            {
                GraphicID = "1",
                GraphicTypeCode = (byte)QrGraphicType.Body,
                GraphicData = "<rect id=\"body\" />",
                GraphicSize = 100
            }
        };
        var repository = new StaticResourceRepository(
            new LogoLoader(new StaticLogoRepository()), entries, []);

        Assert.Equal("<rect id=\"frame\" />", repository.GetGraphic("1", QrGraphicType.Frame).GraphicData);
        Assert.Equal("<rect id=\"body\" />", repository.GetGraphic("1", QrGraphicType.Body).GraphicData);
    }

    [Fact]
    public void EveryEmbeddedGraphicResolvesToItsEntry()
    {
        var entries = JsonSerializer.Deserialize<IReadOnlyList<GraphicDataItem>>(
            Resources.GraphicData, JsonOptions)!;
        Assert.Equal(
            entries.Count,
            entries.Select(e => (e.GraphicTypeCode, e.GraphicID)).Distinct().Count());

        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        foreach (var entry in entries)
        {
            var actual = repository.GetGraphic(entry.GraphicID, (QrGraphicType)entry.GraphicTypeCode);
            Assert.Equal(entry, actual);
        }
    }

    [Fact]
    public void MissingGraphicThrowsKeyNotFoundWithCategoryAndId()
    {
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));

        var error = Assert.Throws<KeyNotFoundException>(
            () => repository.GetGraphic("missing", QrGraphicType.Body));

        Assert.Contains("missing", error.Message);
        Assert.Contains(nameof(QrGraphicType.Body), error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void MissingTemplateThrowsKeyNotFoundWithId(int templateId)
    {
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));

        var error = Assert.Throws<KeyNotFoundException>(() => repository.GetTemplate(templateId));

        Assert.Contains(templateId.ToString(), error.Message);
        Assert.Contains("Template", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(29)]
    public void ValidBoundaryTemplateIdsResolve(int templateId)
    {
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));

        var option = repository.GetTemplate(templateId);

        Assert.Equal(2000, option.BoxSize);
    }

    [Theory]
    [InlineData("0", QrGraphicType.Frame)]
    [InlineData("24", QrGraphicType.Frame)]
    [InlineData("0", QrGraphicType.Ball)]
    [InlineData("27", QrGraphicType.Ball)]
    [InlineData("1-0000", QrGraphicType.Body)]
    [InlineData("21-1111", QrGraphicType.Body)]
    public void ValidBoundaryGraphicKeysResolve(string id, QrGraphicType type)
    {
        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));

        var graphic = repository.GetGraphic(id, type);

        Assert.Equal((byte)type, graphic.GraphicTypeCode);
        Assert.Equal(id, graphic.GraphicID);
    }

    [Fact]
    public void RepeatedTemplateLookupsLoadEmbeddedLogoOnceAndKeepOptionsIndependent()
    {
        var logos = new CountingLogoRepository(new StaticLogoRepository());
        var repository = new StaticResourceRepository(new LogoLoader(logos));

        var first = repository.GetTemplate(6);
        var originalLogo = first.Logo;
        Assert.NotNull(originalLogo);

        first.Colors.Background = Color.Red;
        first.Colors.Body = Color.Blue;
        first.QuietZone = 999;
        first.Eyes.SetFrame(99);
        first.Logo = null;

        var second = repository.GetTemplate(6);

        Assert.Equal(1, logos.LoadCount);
        Assert.Same(originalLogo, second.Logo);
        Assert.NotEqual(Color.Red, second.Colors.Background);
        Assert.NotEqual(Color.Blue, second.Colors.Body);
        Assert.NotEqual(999, second.QuietZone);
        Assert.NotEqual((byte)99, second.Eyes.UpperLeft.Frame);
    }

    [Fact]
    public void TemplateDeserializationDistinguishesOmittedQuietZoneFromZero()
    {
        var omitted = JsonSerializer.Deserialize<TemplateDataItem>("{}", JsonOptions)!;
        var zero = JsonSerializer.Deserialize<TemplateDataItem>("""{ "QuietZonePixel": 0 }""", JsonOptions)!;

        Assert.Null((object?)omitted.QuietZonePixel);
        Assert.Equal(0, (int?)zero.QuietZonePixel);
    }

    [Fact]
    public void OmittedQuietZonePixelUsesDefaultMargin()
    {
        var repository = CreateTemplateRepository("""{ "Code": 1 }""");

        var option = repository.GetTemplate(1);

        var expected = new QrRenderOption(2000).QuietZone;
        Assert.Equal(140, expected);
        Assert.Equal(expected, option.QuietZone);
    }

    [Fact]
    public void ExplicitZeroQuietZonePixelIsPreserved()
    {
        var repository = CreateTemplateRepository("""{ "Code": 1, "QuietZonePixel": 0 }""");

        Assert.Equal(0, repository.GetTemplate(1).QuietZone);
    }

    [Theory]
    [InlineData("60", 60)]
    [InlineData("400", 400)]
    public void PositiveQuietZonePixelOverridesDefaultMargin(string rawValue, int expected)
    {
        var repository = CreateTemplateRepository(
            $$"""{ "Code": 1, "QuietZonePixel": {{rawValue}} }""");

        Assert.Equal(expected, repository.GetTemplate(1).QuietZone);
    }

    [Theory]
    [InlineData("-1", -1)]
    [InlineData("\"-60\"", -60)]
    public void NegativeQuietZonePixelFallsBackToDefaultMargin(string rawValue, int _)
    {
        var repository = CreateTemplateRepository(
            $$"""{ "Code": 1, "QuietZonePixel": {{rawValue}} }""");

        Assert.Equal(new QrRenderOption(2000).QuietZone, repository.GetTemplate(1).QuietZone);
    }

    [Theory]
    [InlineData("\"0\"", QrColorType.Solid)]
    [InlineData("\"1\"", QrColorType.LinearGradient)]
    [InlineData("\"2\"", QrColorType.RadialGradient)]
    [InlineData("0", QrColorType.Solid)]
    [InlineData("1", QrColorType.LinearGradient)]
    [InlineData("2", QrColorType.RadialGradient)]
    [InlineData("null", QrColorType.LinearGradient)]
    public void TemplateGradientTypeMapsToSupportedBackgroundType(string rawGradientType, QrColorType expected)
    {
        var repository = CreateTemplateRepository(
            $$"""{ "Code": 1, "BodyColorGradient": "#123456", "GradientType": {{rawGradientType}} }""");

        var option = repository.GetTemplate(1);

        Assert.Equal(expected, option.Colors.BackgroundType);
        Assert.Equal(Color.FromArgb(255, 0x12, 0x34, 0x56), option.Colors.Gradient);
    }

    [Fact]
    public void OmittedTemplateGradientTypeFallsBackToLinearGradient()
    {
        var repository = CreateTemplateRepository(
            """{ "Code": 1, "BodyColorGradient": "#123456" }""");

        var option = repository.GetTemplate(1);

        Assert.Equal(QrColorType.LinearGradient, option.Colors.BackgroundType);
        Assert.Equal(Color.FromArgb(255, 0x12, 0x34, 0x56), option.Colors.Gradient);
    }

    [Theory]
    [InlineData("\"3\"", "3")]
    [InlineData("3", "3")]
    [InlineData("\"255\"", "255")]
    [InlineData("255", "255")]
    public void UnknownTemplateGradientTypeIsRejected(string rawGradientType, string expectedValue)
    {
        var repository = CreateTemplateRepository(
            $$"""{ "Code": 1, "BodyColorGradient": "#123456", "GradientType": {{rawGradientType}} }""");

        var error = Assert.Throws<InvalidDataException>(() => repository.GetTemplate(1));

        Assert.Contains("GradientType", error.Message);
        Assert.Contains(expectedValue, error.Message);
    }

    private static StaticResourceRepository CreateTemplateRepository(params string[] templatesJson)
    {
        var templates = JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(
            "[" + string.Join(",", templatesJson) + "]", JsonOptions)!;
        return new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), [], templates);
    }

    private sealed class CountingLogoRepository(ILogoRepository inner) : ILogoRepository
    {
        public int LoadCount { get; private set; }

        public (byte[] Content, bool IsSvg) Load(string name)
        {
            LoadCount++;
            return inner.Load(name);
        }
    }

    private sealed class CountingReadOnlyList<T>(IReadOnlyList<T> inner) : IReadOnlyList<T>
    {
        public int EnumerationCount { get; private set; }

        public T this[int index] => inner[index];

        public int Count => inner.Count;

        public IEnumerator<T> GetEnumerator()
        {
            EnumerationCount++;
            return inner.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
