using SkiaSharp;
using Svg;
using Svg.Skia;

namespace Gufel.QrRender.Providers.Export.Skia;

public static class SkiaSharpExport
{
    private static (SKPicture Picture, float Width, float Height) LoadPicture(SKSvg svg, string svgPath)
    {
        svg.Load(svgPath);
        ValidateDeclaredDimensions(svg.SourceDocument, svgPath);

        var picture = svg.Picture
            ?? throw new InvalidDataException($"SVG file '{svgPath}' does not contain a drawable picture.");
        var bounds = picture.CullRect;
        if (!float.IsFinite(bounds.Width) || !float.IsFinite(bounds.Height)
            || bounds.Width <= 0 || bounds.Height <= 0)
        {
            throw new InvalidDataException(
                $"SVG file '{svgPath}' has invalid or non-positive dimensions ({bounds.Width}x{bounds.Height}).");
        }

        return (picture, bounds.Width, bounds.Height);
    }

    private static void ValidateDeclaredDimensions(SvgDocument? document, string svgPath)
    {
        if (document is null)
            return;

        var viewBox = document.ViewBox;
        if (!IsUsableDimension(document.Width, viewBox.Width) || !IsUsableDimension(document.Height, viewBox.Height))
        {
            throw new InvalidDataException(
                $"SVG file '{svgPath}' has invalid or non-positive dimensions ({document.Width}x{document.Height}).");
        }
    }

    private static bool IsUsableDimension(SvgUnit dimension, float viewBoxSize)
    {
        if (!float.IsFinite(dimension.Value) || dimension.Value <= 0)
            return false;

        if (dimension.Type != SvgUnitType.Percentage)
            return true;

        return float.IsFinite(viewBoxSize) && viewBoxSize > 0;
    }

    private static int GetPixelSize(float value, string svgPath)
    {
        if (!float.IsFinite(value) || value <= 0 || value > int.MaxValue)
            throw new InvalidDataException($"SVG file '{svgPath}' has an unsupported dimension ({value}).");

        var pixels = Convert.ToInt32(value);
        if (pixels <= 0)
            throw new InvalidDataException($"SVG file '{svgPath}' is too small to rasterize ({value}).");

        return pixels;
    }

    public static void SvgToPng(string svgPath, string pngPath)
    {
        using var svg = new SKSvg();
        var (picture, width, height) = LoadPicture(svg, svgPath);
        var pixelWidth = GetPixelSize(width, svgPath);
        var pixelHeight = GetPixelSize(height, svgPath);

        using var bitmap = new SKBitmap(pixelWidth, pixelHeight);
        if (bitmap.Handle == IntPtr.Zero)
            throw new InvalidOperationException($"Could not create a {pixelWidth}x{pixelHeight} bitmap for SVG file '{svgPath}'.");

        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawPicture(picture);

        using var image = SKImage.FromBitmap(bitmap)
            ?? throw new InvalidOperationException($"Could not create an image for SVG file '{svgPath}'.");
        using var data = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException($"Could not encode SVG file '{svgPath}' as PNG.");

        using var stream = File.Create(pngPath);
        data.SaveTo(stream);
    }

    public static void SvgToPdf(string svgPath, string pdfPath)
    {
        using var svg = new SKSvg();
        var (picture, width, height) = LoadPicture(svg, svgPath);

        using var document = SKDocument.CreatePdf(pdfPath)
            ?? throw new InvalidOperationException($"Could not create a PDF document at '{pdfPath}'.");
        using var canvas = document.BeginPage(width, height)
            ?? throw new InvalidOperationException($"Could not begin a PDF page for SVG file '{svgPath}'.");

        canvas.DrawPicture(picture);
        document.EndPage();
        document.Close();
    }
}