using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using ImageMagick;

namespace Gufel.QrRender.Providers.Storage;

/// <summary>
/// Loads and normalizes raster logos with Magick.NET. Register or pass this type as
/// <see cref="IRasterLogoLoader"/> when rendering templates or options with raster logos.
/// </summary>
public sealed class MagickRasterLogoLoader : IRasterLogoLoader
{
    private const int MaxRasterLogoDimension = 512;
    private const int MaxRasterInputDimension = 8192;

    public QrLogo Load(byte[] imageData)
    {
        ArgumentNullException.ThrowIfNull(imageData);

        var format = MagickFormatInfo.Create(imageData)?.Format;
        var mimeType = format switch
        {
            MagickFormat.Jpeg => "image/jpeg",
            MagickFormat.Png => "image/png",
            MagickFormat.Gif => "image/gif",
            MagickFormat.Bmp or MagickFormat.Bmp2 or MagickFormat.Bmp3 => "image/bmp",
            MagickFormat.WebP => "image/webp",
            MagickFormat.Tiff => "image/tiff",
            _ => throw new InvalidDataException("Unsupported raster logo format.")
        };

        var info = new MagickImageInfo(imageData);
        if (info.Width == 0 || info.Height == 0)
            throw new InvalidDataException("Raster logo dimensions must be positive.");

        if (info.Width > MaxRasterInputDimension || info.Height > MaxRasterInputDimension)
            throw new InvalidDataException(
                $"Raster logo dimensions {info.Width}x{info.Height} exceed the supported maximum of " +
                $"{MaxRasterInputDimension}x{MaxRasterInputDimension} pixels.");

        using var images = new MagickImageCollection(imageData);
        if (Math.Max(info.Width, info.Height) > MaxRasterLogoDimension)
        {
            foreach (var frame in images)
                frame.Resize(MaxRasterLogoDimension, MaxRasterLogoDimension);
        }

        return new QrLogo
        {
            Data = $"data:{mimeType};base64,{Convert.ToBase64String(images.ToByteArray(format.Value))}",
            IsSvg = false,
            LogoSize = new System.Drawing.SizeF(images[0].Width, images[0].Height)
        };
    }
}
