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

    private sealed class RasterRepository(byte[] content) : ILogoRepository
    {
        public (byte[] Content, bool IsSvg) Load(string name) => (content, false);
    }
}
