namespace Gufel.QrRender.Models.Storage;

/// <summary>
/// Loads raster logo data (PNG, JPEG, GIF, BMP, WebP, or TIFF) into an embeddable QR logo.
/// Raster decoding is kept out of the core package; install an optional raster logo loader
/// package such as <c>Gufel.QrRender.MagickNet</c> to enable it.
/// </summary>
public interface IRasterLogoLoader
{
    QrLogo Load(byte[] imageData);
}
