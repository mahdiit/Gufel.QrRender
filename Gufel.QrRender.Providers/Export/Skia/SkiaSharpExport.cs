using SkiaSharp;
using Svg;
using Svg.Skia;

namespace Gufel.QrRender.Providers.Export.Skia;

public static class SkiaSharpExport
{
    private const string DefaultStreamSource = "SVG stream";

    private static (SKPicture Picture, float Width, float Height) LoadPicture(SKSvg svg, string svgPath)
    {
        var sourceName = $"SVG file '{svgPath}'";
        svg.Load(svgPath);
        ValidateDeclaredDimensions(svg.SourceDocument, sourceName);

        var picture = svg.Picture
            ?? throw new InvalidDataException($"{sourceName} does not contain a drawable picture.");
        var (width, height) = ValidatePictureBounds(picture, sourceName);
        return (picture, width, height);
    }

    private static (SKPicture Picture, float Width, float Height) LoadPicture(SKSvg svg, Stream svgStream, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(svgStream);
        svg.Load(svgStream);
        ValidateDeclaredDimensions(svg.SourceDocument, sourceName);

        var picture = svg.Picture
            ?? throw new InvalidDataException($"{sourceName} does not contain a drawable picture.");
        var (width, height) = ValidatePictureBounds(picture, sourceName);
        return (picture, width, height);
    }

    private static (float Width, float Height) ValidatePictureBounds(SKPicture picture, string sourceName)
    {
        var bounds = picture.CullRect;
        if (!float.IsFinite(bounds.Width) || !float.IsFinite(bounds.Height)
            || bounds.Width <= 0 || bounds.Height <= 0)
        {
            throw new InvalidDataException(
                $"{sourceName} has invalid or non-positive dimensions ({bounds.Width}x{bounds.Height}).");
        }

        return (bounds.Width, bounds.Height);
    }

    private static void ValidateDeclaredDimensions(SvgDocument? document, string sourceName)
    {
        if (document is null)
            return;

        var viewBox = document.ViewBox;
        if (!IsUsableDimension(document.Width, viewBox.Width) || !IsUsableDimension(document.Height, viewBox.Height))
        {
            throw new InvalidDataException(
                $"{sourceName} has invalid or non-positive dimensions ({document.Width}x{document.Height}).");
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

    private static int GetPixelSize(float value, string sourceName)
    {
        if (!float.IsFinite(value) || value <= 0 || value > int.MaxValue)
            throw new InvalidDataException($"{sourceName} has an unsupported dimension ({value}).");

        var pixels = Convert.ToInt32(value);
        if (pixels <= 0)
            throw new InvalidDataException($"{sourceName} is too small to rasterize ({value}).");

        return pixels;
    }

    private static void WritePng(SKPicture picture, float width, float height, Stream pngStream, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(pngStream);
        var pixelWidth = GetPixelSize(width, sourceName);
        var pixelHeight = GetPixelSize(height, sourceName);

        using var bitmap = new SKBitmap(pixelWidth, pixelHeight);
        if (bitmap.Handle == IntPtr.Zero)
            throw new InvalidOperationException($"Could not create a {pixelWidth}x{pixelHeight} bitmap for {sourceName}.");

        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawPicture(picture);

        using var image = SKImage.FromBitmap(bitmap)
            ?? throw new InvalidOperationException($"Could not create an image for {sourceName}.");
        using var data = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException($"Could not encode {sourceName} as PNG.");

        data.SaveTo(pngStream);
    }

    private static void WritePdf(SKPicture picture, float width, float height, Stream pdfStream, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(pdfStream);
        using var document = SKDocument.CreatePdf(pdfStream)
            ?? throw new InvalidOperationException($"Could not create a PDF document for {sourceName}.");
        using var canvas = document.BeginPage(width, height)
            ?? throw new InvalidOperationException($"Could not begin a PDF page for {sourceName}.");

        canvas.DrawPicture(picture);
        document.EndPage();
        document.Close();
    }

    public static void SvgToPng(string svgPath, string pngPath)
    {
        using var svg = new SKSvg();
        var (picture, width, height) = LoadPicture(svg, svgPath);
        using var stream = File.Create(pngPath);
        WritePng(picture, width, height, stream, $"SVG file '{svgPath}'");
    }

    public static void SvgToPng(Stream svgStream, Stream pngStream, string? sourceName = null)
    {
        var name = string.IsNullOrWhiteSpace(sourceName) ? DefaultStreamSource : sourceName;
        using var svg = new SKSvg();
        var (picture, width, height) = LoadPicture(svg, svgStream, name);
        WritePng(picture, width, height, pngStream, name);
    }

    public static void SvgToPdf(string svgPath, string pdfPath)
    {
        using var svg = new SKSvg();
        var (picture, width, height) = LoadPicture(svg, svgPath);
        using var stream = File.Create(pdfPath);
        WritePdf(picture, width, height, stream, $"SVG file '{svgPath}'");
    }

    public static void SvgToPdf(Stream svgStream, Stream pdfStream, string? sourceName = null)
    {
        var name = string.IsNullOrWhiteSpace(sourceName) ? DefaultStreamSource : sourceName;
        using var svg = new SKSvg();
        var (picture, width, height) = LoadPicture(svg, svgStream, name);
        WritePdf(picture, width, height, pdfStream, name);
    }
}
