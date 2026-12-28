using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using QRCoder;
using System.Drawing;
using System.Globalization;
using System.Text;
using Gufel.QrRender.Providers.License;

namespace Gufel.QrRender.Providers;

public sealed class SvgQrCode : AbstractQRCode, IDisposable
{
    private const string GraphicRotateColor = "<g transform=\"{0}\" style=\"fill: {1};\"{3}>{2}</g>";
    private const string LogoHolder = "<g id=\"Logo-{5}\" transform=\"translate({0},{1})\"><image xmlns:xlink=\"http://www.w3.org/1999/xlink\" preserveAspectRatio=\"xMidYMid meet\" width=\"{2}\" height=\"{3}\" xlink:href=\"{4}\" /></g>";
    private const string LinearGradientSvg = "<defs><linearGradient gradientTransform=\"rotate(90)\" id=\"grad-{2}\"><stop offset=\"5%\" stop-color=\"{0}\"{3} /><stop offset=\"95%\" stop-color=\"{1}\"{4} /></linearGradient>";
    private const string RadialGradientSvg = "<defs><radialGradient id=\"grad-{2}\"><stop offset=\"5%\" stop-color=\"{0}\"{3} /><stop offset=\"95%\" stop-color=\"{1}\"{4} /></radialGradient>";
    private const string GradientMaskPixel = "<rect x=\"0\" y=\"0\" width=\"{0}\" height=\"{1}\" fill=\"url(#grad-{2})\" mask=\"url(#gmask-{2})\" />";
    private static readonly CompositeFormat LogoHolderFormat = CompositeFormat.Parse(LogoHolder);
    private static readonly CompositeFormat GradientMaskPixelFormat = CompositeFormat.Parse(GradientMaskPixel);
    private static readonly CompositeFormat GraphicRotateColorFormat = CompositeFormat.Parse(GraphicRotateColor);

    private readonly IResourceRepository _storage;

    public SvgQrCode(IResourceRepository storage)
    {
        ArgumentNullException.ThrowIfNull(storage);
        _storage = storage;
    }

    internal bool UseReusableShapeDefinitions { get; init; } = true;

    private static string PositionGraphic(double x, double y, double scale, string graphic)
    {
        return string.Create(CultureInfo.InvariantCulture, $"""<g transform="translate({x},{y}) scale({scale}, {scale})">{graphic}</g>""");
    }

    private static string OpacityAttribute(Color color, string attributeName)
    {
        return color.A == byte.MaxValue
            ? string.Empty
            : $" {attributeName}=\"{color.ToHtmlOpacity()}\"";
    }

    private static bool IsInEyeFrame(int x, int y, int count)
    {
        var isInLeftTop = x >= 0 && x <= 6 && y >= 0 && y <= 6;
        var isInLeftBottom = x >= 0 && x <= 6 && y >= (count - 7) && y <= count;
        var isInRightTop = x >= (count - 7) && x <= count && y >= 0 && y <= 6;

        return isInLeftTop || isInLeftBottom || isInRightTop;
    }

    public (string SvgContent, int BoxSize) GetGraphic(int templateId)
    {
        var option = _storage.GetTemplate(templateId);
        return GetGraphic(option);
    }

    public (string SvgContent, int BoxSize) GetGraphic(QrRenderOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        option.Validate();
        ArgumentNullException.ThrowIfNull(QrCodeData);

        LicenseManager.Validate();

        var renderId = Guid.NewGuid().ToString("N");
        var gradientFormat = option.Colors.BackgroundType switch
        {
            QrColorType.Solid => null,
            QrColorType.LinearGradient => LinearGradientSvg,
            QrColorType.RadialGradient => RadialGradientSvg,
            _ => throw new ArgumentOutOfRangeException(nameof(option), option.Colors.BackgroundType,
                $"Unsupported BackgroundType '{option.Colors.BackgroundType}'. Supported values are Solid, LinearGradient, and RadialGradient.")
        };
        string? gradientMask = null;
        if (gradientFormat != null)
        {
            var color = option.Colors.Gradient
                ?? throw new ArgumentException("Colors.Gradient is required for linear and radial gradients.", nameof(option));
            gradientMask = string.Format(CultureInfo.InvariantCulture, gradientFormat,
                option.Colors.Body.ToHtmlRgb(), color.ToHtmlRgb(), renderId,
                OpacityAttribute(option.Colors.Body, "stop-opacity"),
                OpacityAttribute(color, "stop-opacity"))
                + Environment.NewLine + $"<mask id=\"gmask-{renderId}\">";
        }

        var boxCount = QrCodeData.ModuleMatrix.Count - 8;
        var boxSize = option.BoxSize;
        var pixelsPerModule = boxSize / (double)boxCount;
        var quietZone = option.ResolveQuietZone(boxCount);
        var viewWidth = boxSize + quietZone * 2;

        // Plain square modules are already compact inline; <defs>/<use> adds reference overhead
        // there and slows SkiaSharp rasterization. Reuse definitions for styled body shapes only.
        var useReusableShapes = UseReusableShapeDefinitions && option.Body != 0;
        string? reusableDefinitions = null;
        string? reusablePixelLayer = null;
        if (useReusableShapes)
            reusablePixelLayer = CreateReusablePixel(option, boxCount, pixelsPerModule, renderId, out reusableDefinitions);

        var svgSizeAttributes = string.Create(CultureInfo.InvariantCulture, $"width=\"{viewWidth}\" height=\"{viewWidth}\"");
        var xlinkNamespace = useReusableShapes ? " xmlns:xlink=\"http://www.w3.org/1999/xlink\"" : string.Empty;
        var svgFile = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"""<svg version="1.1" baseProfile="full" role="img" {svgSizeAttributes} viewBox="0 0 {viewWidth} {viewWidth}" xmlns="http://www.w3.org/2000/svg"{xlinkNamespace}>"""));
        svgFile.AppendLine("<title>QR code</title>");

        svgFile.AppendLine(string.Create(CultureInfo.InvariantCulture, $"""<rect x="0" y="0" {svgSizeAttributes} fill="{option.Colors.Background.ToHtmlRgb()}"{OpacityAttribute(option.Colors.Background, "fill-opacity")} />"""));
        if (!string.IsNullOrEmpty(reusableDefinitions))
        {
            svgFile.AppendLine("<defs>");
            svgFile.Append(reusableDefinitions);
            svgFile.AppendLine("</defs>");
        }
        svgFile.AppendLine(string.Create(CultureInfo.InvariantCulture, $"<g transform=\"translate({quietZone},{quietZone})\" id=\"MainGraphicLayer-{renderId}\">"));

        if (gradientMask != null && option.Eyes.HasGradient)
            svgFile.AppendLine(gradientMask);

        CreateEyeFrame(option, svgFile, pixelsPerModule, boxSize, renderId);

        CreateEyeBall(option, svgFile, pixelsPerModule, boxCount, renderId);

        if (gradientMask != null && !option.Eyes.HasGradient)
            svgFile.AppendLine(gradientMask);

        if (useReusableShapes)
            svgFile.Append(reusablePixelLayer);
        else
            CreatePixel(option, svgFile, boxCount, pixelsPerModule, renderId);

        if (gradientMask != null)
        {
            svgFile.AppendLine("</mask></defs>");
            svgFile.AppendLine(string.Format(CultureInfo.InvariantCulture, GradientMaskPixelFormat, boxSize, boxSize, renderId));
        }

        CreateLogo(option, svgFile, renderId, pixelsPerModule);

        svgFile.AppendLine("</g></svg>");

        return (svgFile.ToString(), boxSize);
    }

    private static void CreateLogo(
        QrRenderOption option,
        StringBuilder svgFile,
        string renderId,
        double pixelsPerModule)
    {
        if (option.Logo == null) return;

        var logo = option.Logo;
        var logoBoxSize = option.BoxSize * option.LogoBoxRatio;
        var padding = option.LogoPadding * pixelsPerModule;
        var logoContentSize = logoBoxSize - padding * 2;
        if (logoContentSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(option), option.LogoPadding,
                string.Create(CultureInfo.InvariantCulture,
                    $"LogoPadding {option.LogoPadding} modules leaves no room for the logo inside the {option.LogoBoxRatio} logo box."));

        if (option.LogoBackground is { } plateColor)
        {
            var platePosition = (option.BoxSize - logoBoxSize) / 2;
            svgFile.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"<rect x=\"{platePosition}\" y=\"{platePosition}\" width=\"{logoBoxSize}\" height=\"{logoBoxSize}\" fill=\"{plateColor.ToHtmlRgb()}\"{OpacityAttribute(plateColor, "fill-opacity")} />"));
        }

        if (logo.IsSvg)
        {
            var logoSize = logo.LogoSize;
            if (!float.IsFinite(logoSize.Width) || !float.IsFinite(logoSize.Height)
                || logoSize.Width <= 0 || logoSize.Height <= 0)
                throw new ArgumentException(
                    string.Create(CultureInfo.InvariantCulture,
                        $"Logo dimensions must be finite and positive, but were {logoSize.Width} x {logoSize.Height}."),
                    nameof(option));

            var pos = (option.BoxSize - logoContentSize) / 2;
            var scaleSize = logoContentSize / logoSize.Width;
            svgFile.AppendLine(PositionGraphic(pos, pos, scaleSize, logo.Data));
            return;
        }

        var sourceWidth = logo.LogoSize.Width;
        var sourceHeight = logo.LogoSize.Height;
        var hasValidSize = sourceWidth > 0 && sourceHeight > 0;
        var scale = hasValidSize ? logoContentSize / Math.Max(sourceWidth, sourceHeight) : 1;
        var logoWidth = hasValidSize ? sourceWidth * scale : logoContentSize;
        var logoHeight = hasValidSize ? sourceHeight * scale : logoContentSize;
        var x = (option.BoxSize - logoWidth) / 2;
        var y = (option.BoxSize - logoHeight) / 2;

        svgFile.AppendLine(string.Format(CultureInfo.InvariantCulture, LogoHolderFormat, x, y, logoWidth, logoHeight, logo.Data, renderId));
    }

    private string CreateReusablePixel(
        QrRenderOption option,
        int boxCount,
        double pixelsPerModule,
        string renderId,
        out string definitions)
    {
        var pixelColor = (option.Colors.BackgroundType == QrColorType.Solid) ? option.Colors.Body : Color.White;
        var defs = new StringBuilder();
        var layer = new StringBuilder();
        layer.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"<g id=\"PixelLayer-{renderId}\" shape-rendering=\"crispEdges\" fill=\"{pixelColor.ToHtmlRgb()}\"{OpacityAttribute(pixelColor, "fill-opacity")}>"));

        var shapes = new Dictionary<string, (string DefId, double ScaleSize)>(StringComparer.Ordinal);
        for (var yi = 4; yi < QrCodeData.ModuleMatrix.Count - 4; yi++)
        {
            for (var xi = 4; xi < QrCodeData.ModuleMatrix[yi].Count - 4; xi++)
            {
                if (IsInEyeFrame(xi - 4, yi - 4, boxCount) || !QrCodeData.ModuleMatrix[yi][xi]) continue;

                var x = (xi - 4) * pixelsPerModule;
                var y = (yi - 4) * pixelsPerModule;
                var graphicId = string.Format(CultureInfo.InvariantCulture, "{0}{1}{2}{3}",
                    QrCodeData.ModuleMatrix[yi - 1][xi] ? 1 : 0,
                    QrCodeData.ModuleMatrix[yi][xi - 1] ? 1 : 0,
                    QrCodeData.ModuleMatrix[yi + 1][xi] ? 1 : 0,
                    QrCodeData.ModuleMatrix[yi][xi + 1] ? 1 : 0);

                if (!shapes.TryGetValue(graphicId, out var shape))
                {
                    var graphicItem = _storage.GetGraphic(option.Body + "-" + graphicId, QrGraphicType.Body);
                    var defId = string.Create(CultureInfo.InvariantCulture, $"qrbody-{renderId}-{option.Body}-{graphicId}");
                    var transformAttribute = string.IsNullOrEmpty(graphicItem.TopLeft)
                        ? string.Empty
                        : string.Create(CultureInfo.InvariantCulture, $" transform=\"{graphicItem.TopLeft}\"");
                    defs.AppendLine(string.Create(CultureInfo.InvariantCulture,
                        $"<g id=\"{defId}\"{transformAttribute}>{graphicItem.GraphicData}</g>"));
                    shape = (defId, pixelsPerModule / graphicItem.GraphicSize);
                    shapes.Add(graphicId, shape);
                }

                layer.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"<use xlink:href=\"#{shape.DefId}\" transform=\"translate({x},{y}) scale({shape.ScaleSize}, {shape.ScaleSize})\" />"));
            }
        }

        layer.AppendLine("</g>");
        definitions = defs.ToString();
        return layer.ToString();
    }

    private void CreatePixel(QrRenderOption option, StringBuilder svgFile, int boxCount, double pixelsPerModule, string renderId)
    {
        var pixelColor = (option.Colors.BackgroundType == QrColorType.Solid) ? option.Colors.Body : Color.White;
        svgFile.AppendLine(CultureInfo.InvariantCulture, $"<g id=\"PixelLayer-{renderId}\" shape-rendering=\"crispEdges\">");

        for (var yi = 4; yi < QrCodeData.ModuleMatrix.Count - 4; yi++)
        {
            for (var xi = 4; xi < QrCodeData.ModuleMatrix[yi].Count - 4; xi++)
            {
                if (IsInEyeFrame(xi - 4, yi - 4, boxCount) || !QrCodeData.ModuleMatrix[yi][xi]) continue;

                var x = (xi - 4) * pixelsPerModule;
                var y = (yi - 4) * pixelsPerModule;

                if (option.Body == 0)
                    svgFile.AppendLine(CultureInfo.InvariantCulture, $"""<rect x="{x}" y="{y}" width="{pixelsPerModule}" height="{pixelsPerModule}" fill="{pixelColor.ToHtmlRgb()}"{OpacityAttribute(pixelColor, "fill-opacity")} />""");
                else
                {
                    var graphicId = string.Format(CultureInfo.InvariantCulture, "{0}{1}{2}{3}",
                        QrCodeData.ModuleMatrix[yi - 1][xi] ? 1 : 0,
                        QrCodeData.ModuleMatrix[yi][xi - 1] ? 1 : 0,
                        QrCodeData.ModuleMatrix[yi + 1][xi] ? 1 : 0,
                        QrCodeData.ModuleMatrix[yi][xi + 1] ? 1 : 0);

                    var graphicItem = _storage.GetGraphic(option.Body + "-" + graphicId, QrGraphicType.Body);
                    var scaleSize = pixelsPerModule / graphicItem.GraphicSize;

                    var pixel = string.Format(CultureInfo.InvariantCulture, GraphicRotateColorFormat, "", pixelColor.ToHtmlRgb(), graphicItem.GraphicData, OpacityAttribute(pixelColor, "fill-opacity"));
                    svgFile.AppendLine(PositionGraphic(x, y, scaleSize, pixel));
                }
            }
        }

        svgFile.AppendLine("</g>");
    }

    private void CreateEyeFrame(QrRenderOption option, StringBuilder svgFile, double pixelsPerModule, int boxSize, string renderId)
    {
        svgFile.AppendLine(CultureInfo.InvariantCulture, $"<g id=\"EyeFrames-{renderId}\">");
        var eyeFrameSize = 7 * pixelsPerModule;

        var graphicItem = _storage.GetGraphic(option.Eyes.UpperLeft.Frame.ToString(CultureInfo.InvariantCulture), QrGraphicType.Frame);

        var eyeFrameColor = option.Colors.BackgroundType != QrColorType.Solid && option.Eyes.HasGradient ? Color.White : option.Eyes.UpperLeft.FrameColor;
        var frame = string.Format(CultureInfo.InvariantCulture, GraphicRotateColorFormat, graphicItem.TopLeft, eyeFrameColor.ToHtmlRgb(), graphicItem.GraphicData, OpacityAttribute(eyeFrameColor, "fill-opacity"));
        svgFile.AppendLine(PositionGraphic(0, 0, eyeFrameSize / graphicItem.GraphicSize, frame));

        //top right
        graphicItem = _storage.GetGraphic(option.Eyes.UpperRight.Frame.ToString(CultureInfo.InvariantCulture), QrGraphicType.Frame);
        eyeFrameColor = option.Colors.BackgroundType != QrColorType.Solid && option.Eyes.HasGradient ? Color.White : option.Eyes.UpperRight.FrameColor;
        frame = string.Format(CultureInfo.InvariantCulture, GraphicRotateColorFormat, graphicItem.TopRight, eyeFrameColor.ToHtmlRgb(), graphicItem.GraphicData, OpacityAttribute(eyeFrameColor, "fill-opacity"));
        svgFile.AppendLine(PositionGraphic(boxSize - eyeFrameSize, 0, eyeFrameSize / graphicItem.GraphicSize, frame));

        //bottom left
        graphicItem = _storage.GetGraphic(option.Eyes.LowerLeft.Frame.ToString(CultureInfo.InvariantCulture), QrGraphicType.Frame);
        eyeFrameColor = option.Colors.BackgroundType != QrColorType.Solid && option.Eyes.HasGradient ? Color.White : option.Eyes.LowerLeft.FrameColor;
        frame = string.Format(CultureInfo.InvariantCulture, GraphicRotateColorFormat, graphicItem.BottomLeft, eyeFrameColor.ToHtmlRgb(), graphicItem.GraphicData, OpacityAttribute(eyeFrameColor, "fill-opacity"));
        svgFile.AppendLine(PositionGraphic(0, boxSize - eyeFrameSize, eyeFrameSize / graphicItem.GraphicSize, frame));

        svgFile.AppendLine("</g>");
    }

    private void CreateEyeBall(QrRenderOption option, StringBuilder svgFile, double pixelsPerModule, int boxCount, string renderId)
    {
        svgFile.AppendLine(CultureInfo.InvariantCulture, $"<g id=\"EyeBall-{renderId}\">");
        var ballSize = 3 * pixelsPerModule;
        var near = 2 * pixelsPerModule;
        var far = (boxCount - 5) * pixelsPerModule;

        var graphicItem = _storage.GetGraphic(option.Eyes.UpperLeft.Ball.ToString(CultureInfo.InvariantCulture), QrGraphicType.Ball);

        var eyeFrameColor = option.Colors.BackgroundType != QrColorType.Solid && option.Eyes.HasGradient ? Color.White : option.Eyes.UpperLeft.BallColor;
        var frame = string.Format(CultureInfo.InvariantCulture, GraphicRotateColorFormat, graphicItem.TopLeft, eyeFrameColor.ToHtmlRgb(), graphicItem.GraphicData, OpacityAttribute(eyeFrameColor, "fill-opacity"));
        svgFile.AppendLine(PositionGraphic(near, near, ballSize / graphicItem.GraphicSize, frame));

        graphicItem = _storage.GetGraphic(option.Eyes.UpperRight.Ball.ToString(CultureInfo.InvariantCulture), QrGraphicType.Ball);
        eyeFrameColor = option.Colors.BackgroundType != QrColorType.Solid && option.Eyes.HasGradient ? Color.White : option.Eyes.UpperRight.BallColor;
        frame = string.Format(CultureInfo.InvariantCulture, GraphicRotateColorFormat, graphicItem.TopRight, eyeFrameColor.ToHtmlRgb(), graphicItem.GraphicData, OpacityAttribute(eyeFrameColor, "fill-opacity"));
        svgFile.AppendLine(PositionGraphic(far, near, ballSize / graphicItem.GraphicSize, frame));

        graphicItem = _storage.GetGraphic(option.Eyes.LowerLeft.Ball.ToString(CultureInfo.InvariantCulture), QrGraphicType.Ball);
        eyeFrameColor = option.Colors.BackgroundType != QrColorType.Solid && option.Eyes.HasGradient ? Color.White : option.Eyes.LowerLeft.BallColor;
        frame = string.Format(CultureInfo.InvariantCulture, GraphicRotateColorFormat, graphicItem.BottomLeft, eyeFrameColor.ToHtmlRgb(), graphicItem.GraphicData, OpacityAttribute(eyeFrameColor, "fill-opacity"));
        svgFile.AppendLine(PositionGraphic(near, far, ballSize / graphicItem.GraphicSize, frame));

        svgFile.AppendLine("</g>");
    }
}
