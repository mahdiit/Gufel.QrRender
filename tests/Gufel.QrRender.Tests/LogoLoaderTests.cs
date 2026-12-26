using System.Text;
using Gufel.QrRender.Providers.Storage;
using ImageMagick;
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
        var loader = new LogoLoader(new RasterRepository(image.ToByteArray(format)));

        var logo = loader.Load("logo");

        Assert.NotNull(logo);
        Assert.False(logo.IsSvg);
        Assert.Equal(new System.Drawing.SizeF(24, 12), logo.LogoSize);
        var prefix = $"data:{mimeType};base64,";
        Assert.StartsWith(prefix, logo.Data);
        using var decoded = new MagickImage(Convert.FromBase64String(logo.Data[prefix.Length..]));
        Assert.Equal(format, decoded.Format);
    }

    [Fact]
    public void RejectsSvgPassedAsRaster()
    {
        var loader = new LogoLoader(new RasterRepository("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()));
        Assert.Throws<InvalidDataException>(() => loader.Load("logo"));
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
