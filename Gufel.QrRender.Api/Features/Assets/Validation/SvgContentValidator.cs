using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using Gufel.QrRender.Api.Infrastructure.Storage.Entities;
using Gufel.QrRender.Providers.Storage;

namespace Gufel.QrRender.Api.Features.Assets.Validation;

public static class SvgContentValidator
{
    public const int MaxGraphicCharacters = 250_000;
    public const int MaxLogoCharacters = 1_000_000;

    private const string SvgNamespace = "http://www.w3.org/2000/svg";
    private const string DcNamespace = "http://purl.org/dc/elements/1.1/";
    private const string CcNamespace = "http://creativecommons.org/ns#";
    private const string RdfNamespace = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private static readonly Regex NumberPattern = new(
        @"^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex LengthPattern = new(
        @"^([+-]?(?:\d+(?:\.\d*)?|\.\d+))(?:px|pt|pc|mm|cm|in|%)?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex IdentifierPattern = new(
        @"^[A-Za-z_][A-Za-z0-9_.-]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly HashSet<string> AllowedElements = new(StringComparer.Ordinal)
    {
        "svg", "g", "defs", "title", "desc", "metadata", "RDF", "Work", "format", "type",
        "path", "rect", "circle", "ellipse", "polygon", "polyline", "line",
        "linearGradient", "radialGradient", "stop"
    };

    private static readonly HashSet<string> AllowedAttributes = new(StringComparer.Ordinal)
    {
        "id", "class", "version", "width", "height", "viewBox", "x", "y", "x1", "y1", "x2", "y2",
        "cx", "cy", "r", "rx", "ry", "d", "points", "fill", "fill-opacity", "fill-rule", "clip-rule",
        "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin", "stroke-miterlimit",
        "stroke-opacity", "stroke-dasharray", "opacity", "transform", "style", "offset", "stop-color",
        "stop-opacity", "gradientUnits", "gradientTransform", "preserveAspectRatio", "space",
        "about", "resource"
    };

    private static readonly HashSet<string> AllowedStyleProperties = new(StringComparer.Ordinal)
    {
        "fill", "fill-opacity", "fill-rule", "clip-rule", "stroke", "stroke-width", "stroke-linecap",
        "stroke-linejoin", "stroke-miterlimit", "stroke-opacity", "stroke-dasharray", "opacity",
        "enable-background", "stop-color", "stop-opacity"
    };

    private static readonly HashSet<string> TextAllowedElements = new(StringComparer.Ordinal)
    {
        "title", "desc", "metadata", "RDF", "Work", "format", "type"
    };

    private static readonly string[] AllowedTransformFunctions =
        ["translate", "scale", "rotate", "matrix", "skewX", "skewY"];

    public static string? ValidateOptionalTransform(string? value)
    {
        if (value?.Length > GraphicEntity.MaxTransformLength)
            return $"Transform must not exceed {GraphicEntity.MaxTransformLength} characters.";

        if (string.IsNullOrWhiteSpace(value))
            return null;

        var error = ValidateTransform(value);
        return error is null ? null : $"Transform has an unsafe value: {error}";
    }

    public static string? ValidateGraphicFragment(string? fragment)
    {
        if (string.IsNullOrWhiteSpace(fragment))
            return "Graphic SVG content is required.";

        if (fragment.Length > MaxGraphicCharacters)
            return $"Graphic SVG content must not exceed {MaxGraphicCharacters} characters.";

        var wrapped = $"<svg xmlns=\"{SvgNamespace}\">{fragment}</svg>";
        var document = LoadDocument(wrapped, out var error);
        if (document is null)
            return error;

        error = ValidateDocument(document);
        if (error is not null)
            return error;

        if (document.DocumentElement is null || !document.DocumentElement.ChildNodes
                .OfType<XmlElement>()
                .Any())
            return "Graphic SVG content must contain at least one element.";

        return null;
    }

    public static string? ValidateLogo(string? svg)
    {
        if (string.IsNullOrWhiteSpace(svg))
            return "SVG logo content is required.";

        if (svg.Length > MaxLogoCharacters)
            return $"SVG logo content must not exceed {MaxLogoCharacters} characters.";

        var document = LoadDocument(svg, out var error);
        if (document is null)
            return error;

        var root = document.DocumentElement;
        if (root is null || root.LocalName != "svg" || root.NamespaceURI is not (SvgNamespace or ""))
            return "SVG logo root element must be <svg>.";

        error = ValidateDocument(document);
        if (error is not null)
            return error;

        return ValidateLogoDimensions(root);
    }

    private static string? ValidateLogoDimensions(XmlElement root)
    {
        if (root.HasAttribute("viewBox"))
        {
            if (!LogoParser.TryParseViewBox(root.GetAttribute("viewBox"), out var minX, out var minY,
                    out var width, out var height)
                || !float.IsFinite(minX) || !float.IsFinite(minY)
                || !float.IsFinite(width) || !float.IsFinite(height)
                || width <= 0 || height <= 0)
                return "SVG logo dimensions must be finite and positive.";

            foreach (var name in new[] { "width", "height" })
            {
                if (!root.HasAttribute(name))
                    continue;

                var value = root.GetAttribute(name).Trim();
                var length = LengthPattern.Match(value);
                if (!TryParseFiniteFloat(length.Success ? length.Groups[1].Value : value, out var size) || size <= 0)
                    return "SVG logo dimensions must be finite and positive.";
            }

            return null;
        }

        if (!root.HasAttribute("width") || !root.HasAttribute("height"))
            return "SVG logo width or height is missing.";

        if (!TryParseFiniteFloat(root.GetAttribute("width"), out var attributeWidth)
            || !TryParseFiniteFloat(root.GetAttribute("height"), out var attributeHeight)
            || attributeWidth <= 0 || attributeHeight <= 0)
            return "SVG logo dimensions must be finite and positive.";

        return null;
    }

    private static bool TryParseFiniteFloat(string value, out float result)
    {
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
               && float.IsFinite(result);
    }

    private static XmlDocument? LoadDocument(string content, out string? error)
    {
        error = null;
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersFromEntities = 0,
            MaxCharactersInDocument = MaxLogoCharacters + 16
        };
        var document = new XmlDocument { XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(new StringReader(content), settings);
            document.Load(reader);
        }
        catch (XmlException ex)
        {
            error = $"SVG content is not valid XML: {ex.Message}";
            return null;
        }

        return document;
    }

    private static string? ValidateDocument(XmlDocument document)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (XmlElement element in document.GetElementsByTagName("*"))
        {
            if (element.HasAttribute("id") && !string.IsNullOrEmpty(element.GetAttribute("id")))
                ids.Add(element.GetAttribute("id"));
        }

        foreach (XmlNode node in document.ChildNodes)
        {
            if (node is XmlProcessingInstruction)
                return "SVG processing instructions are not allowed.";
        }

        if (document.DocumentElement is null)
            return "SVG document element is missing.";

        return ValidateElement(document.DocumentElement, ids, isWrapper: false);
    }

    private static string? ValidateElement(XmlElement element, HashSet<string> ids, bool isWrapper)
    {
        if (!IsAllowedNamespace(element.NamespaceURI))
            return $"SVG element namespace '{element.NamespaceURI}' is not allowed.";

        if (!isWrapper && !AllowedElements.Contains(element.LocalName))
            return $"SVG element '{element.LocalName}' is not allowed.";

        foreach (XmlAttribute attribute in element.Attributes)
        {
            var error = ValidateAttribute(element, attribute, ids);
            if (error is not null)
                return error;
        }

        foreach (XmlNode child in element.ChildNodes)
        {
            switch (child)
            {
                case XmlElement childElement:
                    var childError = ValidateElement(childElement, ids, isWrapper: false);
                    if (childError is not null)
                        return childError;
                    break;
                case XmlComment:
                    break;
                case XmlWhitespace:
                case XmlSignificantWhitespace:
                    break;
                case XmlText text:
                    if (isWrapper)
                        return "Graphic SVG content must contain only elements.";
                    if (string.IsNullOrWhiteSpace(text.Value))
                        break;
                    if (!TextAllowedElements.Contains(element.LocalName))
                        return $"Text content inside '{element.LocalName}' is not allowed.";
                    break;
                case XmlProcessingInstruction:
                    return "SVG processing instructions are not allowed.";
                case XmlCDataSection:
                    return "SVG CDATA sections are not allowed.";
                default:
                    return "SVG content contains an unsupported XML node.";
            }
        }

        return null;
    }

    private static string? ValidateAttribute(XmlElement element, XmlAttribute attribute, HashSet<string> ids)
    {
        var name = attribute.Name;
        var localName = attribute.LocalName;

        if (name == "xmlns" || name.StartsWith("xmlns:", StringComparison.Ordinal))
            return null;

        if (localName.StartsWith("on", StringComparison.OrdinalIgnoreCase))
            return $"SVG event handler attribute '{name}' is not allowed.";

        if (localName.Contains("href", StringComparison.OrdinalIgnoreCase)
            || localName is "src" or "action" or "formaction")
            return $"SVG reference attribute '{name}' is not allowed.";

        var allowedNamespace = attribute.NamespaceURI is "" or XmlNamespace or RdfNamespace;
        if (!allowedNamespace || !AllowedAttributes.Contains(localName))
            return $"SVG attribute '{name}' on '{element.LocalName}' is not allowed.";

        var value = attribute.Value;
        var dangerousToken = FindDangerousToken(value);
        if (dangerousToken is not null)
            return $"SVG attribute '{name}' contains disallowed content '{dangerousToken}'.";

        switch (localName)
        {
            case "transform":
            case "gradientTransform":
                var transformError = ValidateTransform(value);
                if (transformError is not null)
                    return $"SVG attribute '{name}' has an unsafe transform: {transformError}";
                break;
            case "style":
                var styleError = ValidateStyle(value, ids);
                if (styleError is not null)
                    return $"SVG style attribute is invalid: {styleError}";
                break;
            case "fill":
            case "stroke":
            case "stop-color":
                var paintError = ValidatePaint(value, ids);
                if (paintError is not null)
                    return $"SVG attribute '{name}' has invalid paint: {paintError}";
                break;
            case "fill-rule":
            case "clip-rule":
                if (value is not ("nonzero" or "evenodd"))
                    return $"SVG attribute '{name}' has an invalid value.";
                break;
            case "viewBox":
                if (!TryParseNumberList(value, out var viewBoxValues) || viewBoxValues.Length != 4)
                    return "SVG viewBox must contain four finite numbers.";
                break;
            case "width":
            case "height":
            case "x":
            case "y":
            case "x1":
            case "y1":
            case "x2":
            case "y2":
            case "cx":
            case "cy":
            case "r":
            case "rx":
            case "ry":
            case "offset":
            case "stroke-width":
            case "stroke-miterlimit":
            case "fill-opacity":
            case "stroke-opacity":
            case "opacity":
            case "stop-opacity":
                if (!LengthPattern.IsMatch(value.Trim()) && !NumberPattern.IsMatch(value.Trim()))
                    return $"SVG attribute '{name}' has an invalid numeric value.";
                break;
            case "stroke-linecap":
                if (value is not ("butt" or "round" or "square"))
                    return "SVG attribute 'stroke-linecap' has an invalid value.";
                break;
            case "stroke-linejoin":
                if (value is not ("miter" or "round" or "bevel"))
                    return "SVG attribute 'stroke-linejoin' has an invalid value.";
                break;
            case "stroke-dasharray":
                if (!IsValidDashArray(value))
                    return "SVG attribute 'stroke-dasharray' has an invalid value.";
                break;
            case "points":
                if (!TryParseNumberList(value, out _))
                    return "SVG attribute 'points' has an invalid numeric list.";
                break;
        }

        return null;
    }

    private static bool IsAllowedNamespace(string? namespaceUri)
        => namespaceUri is null or "" or SvgNamespace or DcNamespace or CcNamespace or RdfNamespace;

    private static string? FindDangerousToken(string value)
    {
        string[] tokens =
        [
            "javascript:", "vbscript:", "data:", "expression(", "@import", "behavior:",
            "-moz-binding", "<", ">"
        ];
        foreach (var token in tokens)
        {
            if (value.Contains(token, StringComparison.OrdinalIgnoreCase))
                return token;
        }

        return null;
    }

    private static string? ValidateStyle(string style, HashSet<string> ids)
    {
        foreach (var declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = declaration.Trim();
            if (trimmed.Length == 0)
                continue;

            var separator = trimmed.IndexOf(':', StringComparison.Ordinal);
            if (separator <= 0)
                return $"Malformed declaration '{trimmed}'.";

            var property = trimmed[..separator].Trim().ToLowerInvariant();
            var value = trimmed[(separator + 1)..].Trim();
            if (!AllowedStyleProperties.Contains(property))
                return $"Style property '{property}' is not allowed.";

            if (value.Length == 0)
                return $"Style property '{property}' has an empty value.";

            var dangerous = FindDangerousToken(value);
            if (dangerous is not null)
                return $"Style property '{property}' contains disallowed content '{dangerous}'.";

            var valueError = ValidateStyleValue(property, value, ids);
            if (valueError is not null)
                return valueError;
        }

        return null;
    }

    private static string? ValidateStyleValue(string property, string value, HashSet<string> ids)
    {
        switch (property)
        {
            case "fill":
            case "stroke":
            case "stop-color":
                return ValidatePaint(value, ids);
            case "fill-rule":
            case "clip-rule":
                return value is "nonzero" or "evenodd" ? null : $"Invalid '{property}' value.";
            case "stroke-linecap":
                return value is "butt" or "round" or "square" ? null : "Invalid stroke-linecap value.";
            case "stroke-linejoin":
                return value is "miter" or "round" or "bevel" ? null : "Invalid stroke-linejoin value.";
            case "stroke-dasharray":
                return IsValidDashArray(value) ? null : "Invalid stroke-dasharray value.";
            case "enable-background":
                return ValidateEnableBackground(value);
            case "opacity":
            case "fill-opacity":
            case "stroke-opacity":
            case "stop-opacity":
                return TryParseFiniteNumber(value, out var opacity) && opacity is >= 0 and <= 1
                    ? null
                    : $"Style property '{property}' must be between 0 and 1.";
            case "stroke-width":
            case "stroke-miterlimit":
                return TryParseFiniteNumber(value, out var width) && width >= 0
                    ? null
                    : $"Style property '{property}' must be zero or greater.";
            default:
                return $"Style property '{property}' is not allowed.";
        }
    }

    private static string? ValidateEnableBackground(string value)
    {
        if (!value.StartsWith("new ", StringComparison.Ordinal))
            return "Only 'new <numbers>' enable-background values are allowed.";

        return TryParseNumberList(value[4..], out _) ? null : "Invalid enable-background value.";
    }

    private static bool IsValidDashArray(string value)
    {
        if (value == "none")
            return true;

        return TryParseNumberList(value, out var numbers) && numbers.Length > 0 && numbers.All(n => n >= 0);
    }

    private static string? ValidatePaint(string value, HashSet<string> ids)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
            return "Paint value is empty.";

        if (trimmed is "none" or "currentColor" or "transparent")
            return null;

        if (trimmed.StartsWith("url(", StringComparison.Ordinal))
        {
            if (!trimmed.EndsWith(')'))
                return "Malformed local reference.";

            var target = trimmed[4..^1].Trim();
            if (target.StartsWith('#'))
            {
                var id = target[1..];
                if (id.Length == 0 || !IdentifierPattern.IsMatch(id) || !ids.Contains(id))
                    return "Local reference target was not found.";
                return null;
            }

            return "External or unsupported paint references are not allowed.";
        }

        if (trimmed.StartsWith('#'))
            return IsValidHexColor(trimmed) ? null : "Invalid hex color.";

        if (trimmed.StartsWith("rgb(", StringComparison.Ordinal))
            return IsValidRgbColor(trimmed, alphaAllowed: false) ? null : "Invalid rgb color.";

        if (trimmed.StartsWith("rgba(", StringComparison.Ordinal))
            return IsValidRgbColor(trimmed, alphaAllowed: true) ? null : "Invalid rgba color.";

        if (trimmed.All(char.IsLetter))
            return null;

        return "Paint value is not allowed.";
    }

    private static bool IsValidHexColor(string value)
    {
        if (value.Length is not (4 or 5 or 7 or 9))
            return false;

        for (var i = 1; i < value.Length; i++)
        {
            if (!Uri.IsHexDigit(value[i]))
                return false;
        }

        return true;
    }

    private static bool IsValidRgbColor(string value, bool alphaAllowed)
    {
        var prefixLength = alphaAllowed ? 5 : 4;
        if (!value.EndsWith(')'))
            return false;

        var inner = value[prefixLength..^1];
        var parts = inner.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != (alphaAllowed ? 4 : 3))
            return false;

        for (var i = 0; i < 3; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var channel)
                || !double.IsFinite(channel) || channel < 0 || channel > 255)
                return false;
        }

        if (parts.Length == 4)
        {
            if (!double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var alpha)
                || !double.IsFinite(alpha) || alpha < 0 || alpha > 1)
                return false;
        }

        return true;
    }

    private static string? ValidateTransform(string value)
    {
        var index = 0;
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
            return "Transform is empty.";

        var sawFunction = false;
        while (index < trimmed.Length)
        {
            while (index < trimmed.Length && (char.IsWhiteSpace(trimmed[index]) || trimmed[index] == ','))
                index++;

            if (index >= trimmed.Length)
                break;

            var nameStart = index;
            while (index < trimmed.Length && char.IsLetter(trimmed[index]))
                index++;

            var name = trimmed[nameStart..index];
            if (name.Length == 0 || !AllowedTransformFunctions.Contains(name, StringComparer.Ordinal))
                return $"Transform function '{name}' is not allowed.";

            while (index < trimmed.Length && char.IsWhiteSpace(trimmed[index]))
                index++;

            if (index >= trimmed.Length || trimmed[index] != '(')
                return $"Transform function '{name}' is missing arguments.";

            index++;
            var argsStart = index;
            while (index < trimmed.Length && trimmed[index] != ')')
            {
                if (trimmed[index] == '(')
                    return "Nested transform arguments are not allowed.";
                index++;
            }

            if (index >= trimmed.Length)
                return "Transform function is missing a closing parenthesis.";

            var argsText = trimmed[argsStart..index];
            index++;
            if (!TryParseNumberList(argsText, out var args) || args.Length == 0)
                return $"Transform function '{name}' has invalid arguments.";

            var expected = name switch
            {
                "translate" => args.Length is 1 or 2,
                "scale" => args.Length is 1 or 2,
                "rotate" => args.Length is 1 or 3,
                "matrix" => args.Length == 6,
                "skewX" or "skewY" => args.Length == 1,
                _ => false
            };
            if (!expected)
                return $"Transform function '{name}' has an invalid argument count.";

            sawFunction = true;
        }

        return sawFunction ? null : "Transform is empty.";
    }

    private static bool TryParseNumberList(string value, out double[] numbers)
    {
        var parts = value.Split([',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            numbers = [];
            return false;
        }

        numbers = new double[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!TryParseFiniteNumber(parts[i], out numbers[i]))
                return false;
        }

        return true;
    }

    private static bool TryParseFiniteNumber(string value, out double number)
    {
        if (!NumberPattern.IsMatch(value)
            || !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
        {
            number = 0;
            return false;
        }

        return double.IsFinite(number);
    }
}
