using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Providers.Storage;
using ImageMagick;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gufel.QrRender.Tests;

public class LogoLoaderTests
{
    [Theory]
    [InlineData(MagickFormat.Png, "image/png")]
    [InlineData(MagickFormat.Jpeg, "image/jpeg")]
    [InlineData(MagickFormat.Gif, "image/gif")]
    [InlineData(MagickFormat.Bmp, "image/bmp")]
    [InlineData(MagickFormat.WebP, "image/webp")]
    [InlineData(MagickFormat.Tiff, "image/tiff")]
    public void RasterLogoKeepsFormatAndDimensions(MagickFormat format, string mimeType)
    {
        using var image = new MagickImage(MagickColors.Red, 24, 12);
        var loader = new LogoLoader(new RasterRepository(image.ToByteArray(format)), new MagickRasterLogoLoader());

        var logo = loader.Load("logo");

        Assert.NotNull(logo);
        Assert.False(logo.IsSvg);
        Assert.Equal(new System.Drawing.SizeF(24, 12), logo.LogoSize);
        var prefix = $"data:{mimeType};base64,";
        Assert.StartsWith(prefix, logo.Data);
        using var decoded = new MagickImage(Convert.FromBase64String(logo.Data[prefix.Length..]));
        Assert.Equal(format, decoded.Format);
    }

    [Theory]
    [InlineData(1024, 512, 512, 256)]
    [InlineData(300, 1200, 128, 512)]
    [InlineData(2048, 2048, 512, 512)]
    [InlineData(500, 400, 500, 400)]
    [InlineData(512, 512, 512, 512)]
    public void RasterLogoIsDownscaledToMaximumDimensionPreservingAspectRatio(
        int width, int height, int expectedWidth, int expectedHeight)
    {
        using var image = new MagickImage(MagickColors.Red, (uint)width, (uint)height);
        var loader = new LogoLoader(new RasterRepository(image.ToByteArray(MagickFormat.Png)), new MagickRasterLogoLoader());

        var logo = loader.Load("logo");

        Assert.NotNull(logo);
        Assert.False(logo.IsSvg);
        Assert.Equal(new System.Drawing.SizeF(expectedWidth, expectedHeight), logo.LogoSize);
        const string prefix = "data:image/png;base64,";
        Assert.StartsWith(prefix, logo.Data);
        using var decoded = new MagickImage(Convert.FromBase64String(logo.Data[prefix.Length..]));
        Assert.Equal((uint)expectedWidth, decoded.Width);
        Assert.Equal((uint)expectedHeight, decoded.Height);
        var color = decoded.GetPixels().GetPixel(expectedWidth / 2, expectedHeight / 2).ToColor();
        Assert.NotNull(color);
        Assert.True(color.R > 200 && color.G < 50 && color.B < 50);
    }

    [Theory]
    [InlineData(8193, 16)]
    [InlineData(16, 8193)]
    public void RasterLogoExceedingInputDimensionLimitIsRejectedBeforeDecoding(int width, int height)
    {
        using var image = new MagickImage(MagickColors.Red, (uint)width, (uint)height);
        var loader = new LogoLoader(new RasterRepository(image.ToByteArray(MagickFormat.Png)), new MagickRasterLogoLoader());

        var error = Assert.Throws<InvalidDataException>(() => loader.Load("logo"));

        Assert.Contains(width.ToString(CultureInfo.InvariantCulture), error.Message);
        Assert.Contains(height.ToString(CultureInfo.InvariantCulture), error.Message);
        Assert.Contains("8192", error.Message);
    }

    [Fact]
    public void OversizedHighDetailRasterLogoKeepsEmbeddedOutputBounded()
    {
        using var image = new MagickImage(MagickColors.Gray, 1024, 1024);
        image.AddNoise(NoiseType.Random);
        var sourceBytes = image.ToByteArray(MagickFormat.Png);
        var loader = new LogoLoader(new RasterRepository(sourceBytes), new MagickRasterLogoLoader());

        var logo = loader.Load("logo");

        Assert.NotNull(logo);
        Assert.Equal(new System.Drawing.SizeF(512, 512), logo.LogoSize);
        Assert.True(logo.Data.Length < 2_000_000,
            $"Embedded oversized logo should stay bounded, but was {logo.Data.Length} characters.");
        Assert.True(logo.Data.Length < (sourceBytes.Length * 4 / 3) + 100,
            $"Downscaled logo output ({logo.Data.Length}) should be smaller than the full-resolution input ({sourceBytes.Length} bytes).");
    }

    [Fact]
    public void RejectsSvgPassedAsRaster()
    {
        var loader = new LogoLoader(new RasterRepository("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()), new MagickRasterLogoLoader());
        Assert.Throws<InvalidDataException>(() => loader.Load("logo"));
    }

    [Fact]
    public void RasterLogoWithoutRasterLoaderFailsWithMigrationGuidance()
    {
        var loader = new LogoLoader(new RasterRepository([1, 2, 3]));

        var error = Assert.Throws<NotSupportedException>(() => loader.Load("logo.png"));

        Assert.Contains("logo.png", error.Message);
        Assert.Contains("Gufel.QrRender.MagickNet", error.Message);
        Assert.Contains("MagickRasterLogoLoader", error.Message);
        Assert.Contains("IRasterLogoLoader", error.Message);
    }

    [Fact]
    public void UnsupportedRasterLogoBytesAreRejected()
    {
        var loader = new MagickRasterLogoLoader();

        var error = Assert.Throws<InvalidDataException>(() => loader.Load([1, 2, 3]));

        Assert.Contains("Unsupported raster logo format", error.Message);
    }

    [Fact]
    public void ServiceProviderInjectsOptionalRasterLogoLoader()
    {
        using var image = new MagickImage(MagickColors.Red, 8, 8);
        var services = new ServiceCollection();
        services.AddSingleton<ILogoRepository>(new RasterRepository(image.ToByteArray(MagickFormat.Png)));
        services.AddSingleton<IRasterLogoLoader, MagickRasterLogoLoader>();
        services.AddSingleton<ILogoLoader, LogoLoader>();
        using var provider = services.BuildServiceProvider();

        var logo = provider.GetRequiredService<ILogoLoader>().Load("logo.png");

        Assert.NotNull(logo);
        Assert.False(logo.IsSvg);
        Assert.Equal(new System.Drawing.SizeF(8, 8), logo.LogoSize);
    }

    [Fact]
    public void RepeatedLoadsOfEmbeddedLogoUseSingleRepositoryLoad()
    {
        var repository = new CountingRepository(new StaticLogoRepository());
        var loader = new LogoLoader(repository);

        var first = loader.Load("youtube.svg");
        var second = loader.Load("youtube.svg");

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Equal(1, repository.LoadCount);
    }

    [Fact]
    public void FailedEmbeddedLoadIsNotCached()
    {
        var repository = new FlakyRepository(new StaticLogoRepository());
        var loader = new LogoLoader(repository);

        Assert.Throws<InvalidDataException>(() => loader.Load("youtube.svg"));
        var first = loader.Load("youtube.svg");
        var second = loader.Load("youtube.svg");

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Equal(2, repository.LoadCount);
    }

    [Fact]
    public void CustomRepositoryContentChangesAreRespected()
    {
        var repository = new MutableRepository(Svg(10));
        var loader = new LogoLoader(repository);

        var first = loader.Load("custom.svg");
        repository.Content = Svg(20);
        var second = loader.Load("custom.svg");

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        Assert.Equal(new System.Drawing.SizeF(10, 10), first.LogoSize);
        Assert.Equal(new System.Drawing.SizeF(20, 20), second.LogoSize);
        Assert.Equal(2, repository.LoadCount);
    }

    [Fact]
    public void SvgLogoWithDtdEntityIsRejected()
    {
        const string svg = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE svg [<!ENTITY x "boom">]>
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><title>&x;</title></svg>
            """;
        var loader = new LogoLoader(new MutableRepository(svg));

        var error = Assert.Throws<InvalidDataException>(() => loader.Load("custom.svg"));

        Assert.Contains("SVG logo", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DTD", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OversizedSvgLogoIsRejected()
    {
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'><title>{new string('a', 1_000_000)}</title></svg>";
        var loader = new LogoLoader(new MutableRepository(svg));

        var error = Assert.Throws<InvalidDataException>(() => loader.Load("custom.svg"));

        Assert.Contains("SVG logo", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("0,0,24,24")]
    [InlineData("0 0 24 24")]
    [InlineData("0  0   24  24")]
    [InlineData("0,\t0,\n24, 24")]
    [InlineData(" 0, 0 24 ,24 ")]
    public void SvgLogoViewBoxAcceptsCommaAndWhitespaceSeparators(string viewBox)
    {
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='{viewBox}'><rect width='24' height='24' /></svg>";
        var loader = new LogoLoader(new MutableRepository(svg));

        var logo = loader.Load("custom.svg");

        Assert.NotNull(logo);
        Assert.True(logo.IsSvg);
        Assert.Equal(new System.Drawing.SizeF(24, 24), logo.LogoSize);
    }

    [Theory]
    [InlineData("10 20 24 24", "-10,-20")]
    [InlineData("10,20,24,24", "-10,-20")]
    [InlineData("-5 -7 24 24", "5,7")]
    public void SvgLogoNonZeroViewBoxOriginIsPreserved(string viewBox, string expectedTranslate)
    {
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='{viewBox}'><rect x='10' y='20' width='4' height='4' /></svg>";
        var loader = new LogoLoader(new MutableRepository(svg));

        var logo = loader.Load("custom.svg");

        Assert.NotNull(logo);
        Assert.Equal(new System.Drawing.SizeF(24, 24), logo.LogoSize);
        var root = XElement.Parse(logo.Data);
        Assert.Equal("g", root.Name.LocalName);
        Assert.Equal($"translate({expectedTranslate})", (string?)root.Attribute("transform"));
        Assert.Equal("rect", Assert.Single(root.Elements()).Name.LocalName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0 0 24")]
    [InlineData("x 0 24 24")]
    [InlineData("0 x 24 24")]
    [InlineData("0 0 x 24")]
    [InlineData("0 0 24 x")]
    public void SvgLogoWithInvalidViewBoxIsRejected(string viewBox)
    {
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='{viewBox}'><rect width='24' height='24' /></svg>";
        var loader = new LogoLoader(new MutableRepository(svg));

        var error = Assert.Throws<ArgumentException>(() => loader.Load("custom.svg"));

        Assert.Contains("Svg width or height is missing", error.Message);
    }

    [Fact]
    public void SvgLogoWithoutViewBoxUsesWidthAndHeightAttributes()
    {
        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='30' height='12'><rect width='30' height='12' /></svg>";
        var loader = new LogoLoader(new MutableRepository(svg));

        var logo = loader.Load("custom.svg");

        Assert.NotNull(logo);
        Assert.True(logo.IsSvg);
        Assert.Equal(new System.Drawing.SizeF(30, 12), logo.LogoSize);
        Assert.Contains("<rect", logo.Data);
        Assert.DoesNotContain("<svg", logo.Data);
    }

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><rect width='30' height='12' /></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' width='30'><rect width='30' height='12' /></svg>")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg' height='12'><rect width='30' height='12' /></svg>")]
    public void SvgLogoWithoutCompleteDimensionsIsRejected(string svg)
    {
        var loader = new LogoLoader(new MutableRepository(svg));

        var error = Assert.Throws<ArgumentException>(() => loader.Load("custom.svg"));

        Assert.Contains("Svg width or height is missing", error.Message);
    }

    private static string Svg(int size) =>
        $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {size} {size}'><rect width='{size}' height='{size}' /></svg>";

    private sealed class RasterRepository(byte[] content) : ILogoRepository
    {
        public (byte[] Content, bool IsSvg) Load(string name) => (content, false);
    }

    private sealed class CountingRepository(ILogoRepository inner) : ILogoRepository
    {
        public int LoadCount { get; private set; }

        public (byte[] Content, bool IsSvg) Load(string name)
        {
            LoadCount++;
            return inner.Load(name);
        }
    }

    private sealed class FlakyRepository(ILogoRepository inner) : ILogoRepository
    {
        public int LoadCount { get; private set; }

        public (byte[] Content, bool IsSvg) Load(string name)
        {
            LoadCount++;
            if (LoadCount == 1)
                throw new InvalidDataException("Transient failure.");

            return inner.Load(name);
        }
    }

    private sealed class MutableRepository(string content) : ILogoRepository
    {
        public string Content { get; set; } = content;

        public int LoadCount { get; private set; }

        public (byte[] Content, bool IsSvg) Load(string name)
        {
            LoadCount++;
            return (Encoding.UTF8.GetBytes(Content), true);
        }
    }
}
