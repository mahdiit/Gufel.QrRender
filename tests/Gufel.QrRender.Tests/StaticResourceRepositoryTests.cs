using System.Collections;
using System.Drawing;
using System.Globalization;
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
    public void RepeatedTemplateLookupsDoNotEnumerateTemplatesList()
    {
        var entries = JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(
            Resources.Template, JsonOptions)!;
        var templates = new CountingReadOnlyList<TemplateDataItem>(entries);
        var repository = new StaticResourceRepository(
            new LogoLoader(new StaticLogoRepository()), [], templates);
        var enumerationsAfterConstruction = templates.EnumerationCount;

        foreach (var entry in entries)
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var option = repository.GetTemplate(entry.Code);
                Assert.Equal(entry.Body, option.Body);
            }
        }

        Assert.Equal(enumerationsAfterConstruction, templates.EnumerationCount);
    }

    [Fact]
    public void DuplicateTemplateKeysAreRejected()
    {
        var templates = new[]
        {
            new TemplateDataItem { Code = 42, Name = "First" },
            new TemplateDataItem { Code = 42, Name = "Second" }
        };

        var error = Assert.Throws<InvalidOperationException>(() =>
            new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()), [], templates));

        Assert.Contains("42", error.Message);
        Assert.Contains("template", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EveryEmbeddedTemplateResolvesToExpectedOption()
    {
        var entries = JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(
            Resources.Template, JsonOptions)!;
        Assert.Equal(
            entries.Count,
            entries.Select(e => e.Code).Distinct().Count());

        var repository = new StaticResourceRepository(new LogoLoader(new StaticLogoRepository()));
        var defaultQuietZone = new QrRenderOption(2000).QuietZone;
        foreach (var entry in entries)
        {
            var option = repository.GetTemplate(entry.Code);

            Assert.Equal(2000, option.BoxSize);
            Assert.Equal(entry.Body, option.Body);
            Assert.Equal(entry.Frame, option.Eyes.UpperLeft.Frame);
            Assert.Equal(entry.Frame, option.Eyes.UpperRight.Frame);
            Assert.Equal(entry.Frame, option.Eyes.LowerLeft.Frame);
            Assert.Equal(entry.Ball, option.Eyes.UpperLeft.Ball);
            Assert.Equal(entry.Ball, option.Eyes.UpperRight.Ball);
            Assert.Equal(entry.Ball, option.Eyes.LowerLeft.Ball);

            Assert.Equal(
                string.IsNullOrEmpty(entry.BackgroundColor) ? Color.White : entry.BackgroundColor.FromHtml(),
                option.Colors.Background);
            Assert.Equal(
                string.IsNullOrEmpty(entry.BodyColor) ? Color.Black : entry.BodyColor.FromHtml(),
                option.Colors.Body);
            var expectedBallColor = string.IsNullOrEmpty(entry.BallColor) ? Color.Black : entry.BallColor.FromHtml();
            Assert.Equal(expectedBallColor, option.Eyes.UpperLeft.BallColor);
            Assert.Equal(expectedBallColor, option.Eyes.UpperRight.BallColor);
            Assert.Equal(expectedBallColor, option.Eyes.LowerLeft.BallColor);
            var expectedFrameColor = string.IsNullOrEmpty(entry.FrameColor) ? Color.Black : entry.FrameColor.FromHtml();
            Assert.Equal(expectedFrameColor, option.Eyes.UpperLeft.FrameColor);
            Assert.Equal(expectedFrameColor, option.Eyes.UpperRight.FrameColor);
            Assert.Equal(expectedFrameColor, option.Eyes.LowerLeft.FrameColor);

            if (string.IsNullOrEmpty(entry.BodyColorGradient))
            {
                Assert.Equal(QrColorType.Solid, option.Colors.BackgroundType);
                Assert.Null(option.Colors.Gradient);
                Assert.False(option.Eyes.HasGradient);
            }
            else
            {
                var expectedType = entry.GradientType switch
                {
                    null => QrColorType.LinearGradient,
                    (byte)QrColorType.Solid => QrColorType.Solid,
                    (byte)QrColorType.LinearGradient => QrColorType.LinearGradient,
                    (byte)QrColorType.RadialGradient => QrColorType.RadialGradient,
                    _ => throw new InvalidOperationException($"Unexpected gradient type {entry.GradientType}.")
                };
                Assert.Equal(expectedType, option.Colors.BackgroundType);
                Assert.Equal(entry.BodyColorGradient.FromHtml(), option.Colors.Gradient);
                Assert.Equal(entry.GradientOnEyes.GetValueOrDefault() == 1, option.Eyes.HasGradient);
            }

            var expectedQuietZone = entry.QuietZonePixel is >= 0 ? entry.QuietZonePixel.Value : defaultQuietZone;
            Assert.Equal(expectedQuietZone, option.QuietZone);

            if (string.IsNullOrEmpty(entry.Logo))
            {
                Assert.Null(option.Logo);
            }
            else
            {
                Assert.Equal(new LogoLoader(new StaticLogoRepository()).Load(entry.Logo), option.Logo);
            }
        }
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
        Assert.Contains(((byte)QrGraphicType.Body).ToString(CultureInfo.InvariantCulture), error.Message);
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

        Assert.Contains(templateId.ToString(CultureInfo.InvariantCulture), error.Message);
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
    public void OmittedQuietZonePixelUsesModuleBasedDefault()
    {
        var repository = CreateTemplateRepository("""{ "Code": 1 }""");

        var option = repository.GetTemplate(1);

        Assert.False(option.HasExplicitQuietZone);
        Assert.Equal(4, option.QuietZoneModules);
        Assert.Equal(new QrRenderOption(2000).ResolveQuietZone(25), option.ResolveQuietZone(25), 10);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("6", 6)]
    public void TemplateQuietZoneModulesMapsToOptionModules(string rawValue, int expected)
    {
        var repository = CreateTemplateRepository(
            $$"""{ "Code": 1, "QuietZoneModules": {{rawValue}} }""");

        var option = repository.GetTemplate(1);

        Assert.False(option.HasExplicitQuietZone);
        Assert.Equal(expected, option.QuietZoneModules);
    }

    [Fact]
    public void TemplateQuietZonePixelTakesPrecedenceOverQuietZoneModules()
    {
        var repository = CreateTemplateRepository(
            """{ "Code": 1, "QuietZonePixel": 60, "QuietZoneModules": 9 }""");

        var option = repository.GetTemplate(1);

        Assert.True(option.HasExplicitQuietZone);
        Assert.Equal(60, option.QuietZone);
        Assert.Equal(60, option.ResolveQuietZone(25), 10);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("\"-2\"")]
    public void NegativeQuietZoneModulesFallsBackToDefaultModuleMargin(string rawValue)
    {
        var repository = CreateTemplateRepository(
            $$"""{ "Code": 1, "QuietZoneModules": {{rawValue}} }""");

        var option = repository.GetTemplate(1);

        Assert.False(option.HasExplicitQuietZone);
        Assert.Equal(4, option.QuietZoneModules);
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
