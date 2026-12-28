using System.Drawing;
using System.Globalization;

namespace Gufel.QrRender.Models;

public static class ColorExtenstion
{
    public static Color FromHtml(this string hexFormat)
    {
        if (hexFormat is { Length: 3 or 6 } && hexFormat.All(Uri.IsHexDigit))
            hexFormat = "#" + hexFormat;

        return ColorTranslator.FromHtml(hexFormat);
    }

    public static string ToHtmlRgb(this Color color)
    {
        return $"rgb({color.R}, {color.G}, {color.B})";
    }

    public static string ToHtmlOpacity(this Color color)
    {
        return (color.A / 255d).ToString(CultureInfo.InvariantCulture);
    }
}
