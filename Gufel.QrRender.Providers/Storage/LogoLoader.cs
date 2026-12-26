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
    private readonly ConcurrentDictionary<string, QrLogo> _embeddedLogoCache = new(StringComparer.Ordinal);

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

        using var images = new MagickImageCollection(imageData);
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
        if (doc.DocumentElement.HasAttribute("viewBox"))
        {
            var viewBoxAttr = doc.DocumentElement.Attributes["viewBox"];
            var viewBoxData = viewBoxAttr?.Value.Split(' ');
            if (viewBoxData == null || viewBoxData.Length != 4)
                throw new ArgumentException("Svg width or height is missing", svgContent);

            logoSize = new System.Drawing.SizeF(
                Convert.ToSingle(viewBoxData[2], cl),
                Convert.ToSingle(viewBoxData[3], cl));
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

        return new QrLogo()
        {
            Data = doc.DocumentElement.InnerXml,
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