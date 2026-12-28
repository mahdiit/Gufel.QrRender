using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Xml;

namespace Gufel.QrRender.Providers.Storage;

/// <summary>
/// Parses SVG and raster logo payloads into renderable <see cref="QrLogo"/> values.
/// Embedded caching remains in <see cref="LogoLoader"/>; database-backed catalogs parse
/// fresh content for each request.
/// </summary>
public static class LogoParser
{
    private const int MaxSvgLogoCharacters = 1_000_000;
    private static readonly char[] SvgViewBoxSeparators = [',', ' ', '\t', '\r', '\n', '\f'];

    public static bool TryParseViewBox(string? viewBox, out float minX, out float minY, out float width, out float height)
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

    public static QrLogo ParseSvg(string svgContent)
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

        SizeF logoSize;
        var originX = 0f;
        var originY = 0f;
        if (doc.DocumentElement.HasAttribute("viewBox"))
        {
            var viewBoxAttr = doc.DocumentElement.Attributes["viewBox"];
            if (!TryParseViewBox(viewBoxAttr?.Value, out originX, out originY, out var width, out var height))
                throw new ArgumentException("Svg width or height is missing", svgContent);

            logoSize = new SizeF(width, height);
        }
        else if (doc.DocumentElement.HasAttribute("width")
                 && doc.DocumentElement.HasAttribute("height"))
        {
            var widthValue = doc.DocumentElement.Attributes["width"]?.Value;
            var heightValue = doc.DocumentElement.Attributes["height"]?.Value;

            logoSize = new SizeF(Convert.ToSingle(widthValue, cl), Convert.ToSingle(heightValue, cl));
        }
        else
            throw new ArgumentException("Svg width or height is missing", svgContent);

        var innerXml = doc.DocumentElement.InnerXml;
        if (originX != 0 || originY != 0)
        {
            innerXml = string.Create(CultureInfo.InvariantCulture,
                $"<g transform=\"translate({-originX},{-originY})\">{innerXml}</g>");
        }

        return new QrLogo
        {
            Data = innerXml,
            IsSvg = true,
            LogoSize = logoSize
        };
    }

    public static QrLogo ParseRaster(byte[] imageData, IRasterLogoLoader? rasterLogoLoader, string name)
    {
        ArgumentNullException.ThrowIfNull(imageData);
        if (rasterLogoLoader == null)
            throw new NotSupportedException(
                $"Logo '{name}' is a raster image, but no raster logo loader is configured. " +
                "Install the Gufel.QrRender.MagickNet package and pass a MagickRasterLogoLoader to LogoLoader " +
                "or register it as IRasterLogoLoader, or use an SVG logo instead.");

        return rasterLogoLoader.Load(imageData);
    }

    public static QrLogo Parse(byte[] content, bool isSvg, IRasterLogoLoader? rasterLogoLoader, string name)
    {
        ArgumentNullException.ThrowIfNull(content);
        return isSvg
            ? ParseSvg(Encoding.UTF8.GetString(content))
            : ParseRaster(content, rasterLogoLoader, name);
    }
}
