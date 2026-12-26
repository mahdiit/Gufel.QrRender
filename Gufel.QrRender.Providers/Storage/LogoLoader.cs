using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using ImageMagick;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Xml;

namespace Gufel.QrRender.Providers.Storage;

public sealed class LogoLoader(ILogoRepository logoRepository) : ILogoLoader
{
    private const int MaxSvgLogoCharacters = 1_000_000;
    private const int MaxRasterLogoDimension = 512;
    private const int MaxRasterInputDimension = 8192;
    private static readonly char[] SvgViewBoxSeparators = [',', ' ', '\t', '\r', '\n', '\f'];
    private readonly ConcurrentDictionary<string, QrLogo> _embeddedLogoCache = new(StringComparer.Ordinal);

    private static bool TryParseViewBox(string? viewBox, out float minX, out float minY, out float width, out float height)
    {
        minX = minY = width = height = 0;
        if (string.IsNullOrWhiteSpace(viewBox))
            return false;

        var values = viewBox.Split(SvgViewBoxSeparators, StringSplitOptions.RemoveEmptyEntries);
        if (values.Length != 4)
            return false;

        return float.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out minX)
            && float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out minY)
            && float.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture, out width)
            && float.TryParse(values[3], NumberStyles.Float, CultureInfo.InvariantCulture, out height);
    }

    private static QrLogo ImageLoad(byte[] imageData)
    {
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

    private static QrLogo SvgLoad(string svgContent)
    {
        var cl = new CultureInfo("en-US");
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersFromEntities = 0,
            MaxCharactersInDocument = MaxSvgLogoCharacters
        };
        var doc = new XmlDocument { XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(new StringReader(svgContent), settings);
            doc.Load(reader);
        }
        catch (XmlException ex)
        {
            throw new InvalidDataException("SVG logo XML is invalid: " + ex.Message, ex);
        }

        if (doc.DocumentElement == null)
            throw new ArgumentException("Svg document element is missing", svgContent);

        System.Drawing.SizeF logoSize;
        var originX = 0f;
        var originY = 0f;
        if (doc.DocumentElement.HasAttribute("viewBox"))
        {
            var viewBoxAttr = doc.DocumentElement.Attributes["viewBox"];
            if (!TryParseViewBox(viewBoxAttr?.Value, out originX, out originY, out var width, out var height))
                throw new ArgumentException("Svg width or height is missing", svgContent);

            logoSize = new System.Drawing.SizeF(width, height);
        }
        else if (doc.DocumentElement.HasAttribute("width")
                 && doc.DocumentElement.HasAttribute("height"))
        {
            var widthValue = doc.DocumentElement.Attributes["width"]?.Value;
            var heightValue = doc.DocumentElement.Attributes["height"]?.Value;

            logoSize = new System.Drawing.SizeF(Convert.ToSingle(widthValue, cl), Convert.ToSingle(heightValue, cl));
        }
        else
            throw new ArgumentException("Svg width or height is missing", svgContent);

        var innerXml = doc.DocumentElement.InnerXml;
        if (originX != 0 || originY != 0)
        {
            innerXml = string.Create(CultureInfo.InvariantCulture,
                $"<g transform=\"translate({-originX},{-originY})\">{innerXml}</g>");
        }

        return new QrLogo()
        {
            Data = innerXml,
            IsSvg = true,
            LogoSize = logoSize
        };
    }

    public QrLogo? Load(string name)
    {
        if (_embeddedLogoCache.TryGetValue(name, out var cached))
            return cached;

        var data = logoRepository.Load(name);
        var logo = data.IsSvg
             ? SvgLoad(Encoding.UTF8.GetString(data.Content))
             : ImageLoad(data.Content);

        if (StaticLogoRepository.TryGetEmbeddedContent(name, out var embedded)
            && embedded.AsSpan().SequenceEqual(data.Content))
            return _embeddedLogoCache.GetOrAdd(name, logo);

        return logo;
    }
}