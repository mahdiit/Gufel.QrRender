using System.Globalization;
using System.Text.Json;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;

namespace Gufel.QrRender.Providers.Storage;

public class StaticResourceRepository : IResourceRepository, IResourceCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
    };

    private static readonly DesignPack BuiltInPack = new()
    {
        Version = DesignPack.CurrentVersion,
        Graphics = JsonSerializer.Deserialize<IReadOnlyList<GraphicDataItem>>(Properties.Resources.GraphicData, Options)!,
        Templates = JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(Properties.Resources.Template, Options)!
    };

    private static readonly ResourceIndex BuiltInIndex =
        ResourceIndex.Create(BuiltInPack.Graphics, BuiltInPack.Templates);

    private readonly ILogoLoader _logoStorage;
    private readonly Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> _graphics;
    private readonly Dictionary<int, TemplateDataItem> _templateIndex;
    private readonly Dictionary<QrGraphicType, IReadOnlyList<string>> _graphicIds;
    private readonly HashSet<byte> _bodyStyles;

    public StaticResourceRepository(ILogoLoader logoStorage)
        : this(logoStorage, BuiltInIndex)
    {
    }

    public StaticResourceRepository(ILogoLoader logoStorage, DesignPack designPack)
        : this(logoStorage, MergeWithBuiltIn(designPack))
    {
    }

    internal StaticResourceRepository(
        ILogoLoader logoStorage,
        IReadOnlyList<GraphicDataItem> graphics,
        IReadOnlyList<TemplateDataItem> templates)
        : this(logoStorage, CreateResourceIndex(logoStorage, graphics, templates))
    {
    }

    private StaticResourceRepository(ILogoLoader logoStorage, ResourceIndex index)
    {
        ArgumentNullException.ThrowIfNull(logoStorage);
        ArgumentNullException.ThrowIfNull(index);

        _logoStorage = logoStorage;
        _graphics = index.Graphics;
        _templateIndex = index.Templates;
        _graphicIds = BuildGraphicIdIndex(_graphics);
        BodyStyleIds = BuildBodyStyleIds(_graphics);
        _bodyStyles = BodyStyleIds.ToHashSet();
        Templates = BuildTemplateCatalog(_templateIndex.Values);
        Graphics = BuildGraphicCatalog(_graphics);
    }

    public int DesignPackVersion => DesignPack.CurrentVersion;

    public IReadOnlyList<TemplateCatalogItem> Templates { get; }

    public IReadOnlyList<GraphicCatalogItem> Graphics { get; }

    private IReadOnlyList<byte> BodyStyleIds { get; }

    private static ResourceIndex CreateResourceIndex(
        ILogoLoader logoStorage,
        IReadOnlyList<GraphicDataItem> graphics,
        IReadOnlyList<TemplateDataItem> templates)
    {
        ArgumentNullException.ThrowIfNull(logoStorage);
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(templates);

        return ResourceIndex.Create(graphics, templates);
    }

    private static ResourceIndex MergeWithBuiltIn(DesignPack designPack)
    {
        ArgumentNullException.ThrowIfNull(designPack);
        designPack.ValidateVersion();

        var graphics = new List<GraphicDataItem>(BuiltInPack.Graphics.Count + designPack.Graphics.Count);
        graphics.AddRange(BuiltInPack.Graphics);
        graphics.AddRange(designPack.Graphics);

        var templates = new List<TemplateDataItem>(BuiltInPack.Templates.Count + designPack.Templates.Count);
        templates.AddRange(BuiltInPack.Templates);
        templates.AddRange(designPack.Templates);

        ValidateDesignPackTemplates(designPack.Templates, graphics);
        return ResourceIndex.Create(graphics, templates);
    }

    private static void ValidateDesignPackTemplates(
        IReadOnlyList<TemplateDataItem> packTemplates,
        IReadOnlyList<GraphicDataItem> combinedGraphics)
    {
        var builtInCodes = new HashSet<int>(BuiltInPack.Templates.Select(t => t.Code));
        var packCodes = new HashSet<int>();
        var graphicKeys = new HashSet<(byte GraphicTypeCode, string GraphicID)>();
        foreach (var graphic in combinedGraphics)
            graphicKeys.Add((graphic.GraphicTypeCode, graphic.GraphicID));

        foreach (var template in packTemplates)
        {
            if (template.Code <= 0)
                throw new InvalidDataException(
                    $"Design pack template Code must be greater than zero, but was {template.Code}.");

            if (builtInCodes.Contains(template.Code) || !packCodes.Add(template.Code))
                throw new InvalidDataException(
                    $"Design pack template Code {template.Code} conflicts with an existing template. " +
                    "Design pack templates must use unique codes and cannot replace built-in presets.");

            var frameId = template.Frame.ToString(CultureInfo.InvariantCulture);
            if (!graphicKeys.Contains(((byte)QrGraphicType.Frame, frameId)))
                throw new InvalidDataException(
                    $"Design pack template {template.Code} references missing frame graphic ID '{frameId}'.");

            var ballId = template.Ball.ToString(CultureInfo.InvariantCulture);
            if (!graphicKeys.Contains(((byte)QrGraphicType.Ball, ballId)))
                throw new InvalidDataException(
                    $"Design pack template {template.Code} references missing ball graphic ID '{ballId}'.");

            if (template.Body == 0)
                continue;

            for (var neighborBits = 0; neighborBits < 16; neighborBits++)
            {
                var suffix = Convert.ToString(neighborBits, 2).PadLeft(4, '0');
                var bodyId = $"{template.Body}-{suffix}";
                if (!graphicKeys.Contains(((byte)QrGraphicType.Body, bodyId)))
                    throw new InvalidDataException(
                        $"Design pack template {template.Code} references missing body graphic ID '{bodyId}'. " +
                        $"Body style {template.Body} must include all 16 neighbor combinations.");
            }
        }
    }

    private static Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> BuildGraphicIndex(
        IReadOnlyList<GraphicDataItem> graphics)
    {
        var index = new Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem>(graphics.Count);
        foreach (var graphic in graphics)
        {
            var key = (graphic.GraphicTypeCode, graphic.GraphicID);
            if (!index.TryAdd(key, graphic))
                throw new InvalidOperationException(
                    $"Duplicate graphic entry for GraphicTypeCode={key.GraphicTypeCode}, GraphicID={key.GraphicID}.");
        }

        return index;
    }

    private static Dictionary<int, TemplateDataItem> BuildTemplateIndex(IReadOnlyList<TemplateDataItem> templates)
    {
        var index = new Dictionary<int, TemplateDataItem>(templates.Count);
        foreach (var template in templates)
        {
            if (!index.TryAdd(template.Code, template))
                throw new InvalidOperationException($"Duplicate template entry for Code={template.Code}.");
        }

        return index;
    }

    private static Dictionary<QrGraphicType, IReadOnlyList<string>> BuildGraphicIdIndex(
        Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> graphics)
    {
        var index = new Dictionary<QrGraphicType, IReadOnlyList<string>>();
        foreach (var graphicType in Enum.GetValues<QrGraphicType>())
        {
            index[graphicType] = graphics.Values
                .Where(graphic => graphic.GraphicTypeCode == (byte)graphicType)
                .OrderBy(graphic => LeadingNumber(graphic.GraphicID))
                .ThenBy(graphic => graphic.GraphicID, StringComparer.Ordinal)
                .Select(graphic => graphic.GraphicID)
                .ToArray();
        }

        return index;
    }

    private static IReadOnlyList<byte> BuildBodyStyleIds(
        Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> graphics)
    {
        var styles = new SortedSet<byte> { 0 };
        foreach (var graphic in graphics.Values.Where(g => g.GraphicTypeCode == (byte)QrGraphicType.Body))
        {
            var separator = graphic.GraphicID.IndexOf('-');
            if (separator > 0
                && byte.TryParse(graphic.GraphicID.AsSpan(0, separator), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var style))
                styles.Add(style);
        }

        return styles.ToArray();
    }

    private static IReadOnlyList<TemplateCatalogItem> BuildTemplateCatalog(IEnumerable<TemplateDataItem> templates)
    {
        return templates
            .OrderBy(template => template.Code)
            .Select(template => new TemplateCatalogItem(template.Code, template.Name ?? string.Empty))
            .ToArray();
    }

    private static IReadOnlyList<GraphicCatalogItem> BuildGraphicCatalog(
        Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> graphics)
    {
        return graphics.Values
            .OrderBy(graphic => graphic.GraphicTypeCode)
            .ThenBy(graphic => LeadingNumber(graphic.GraphicID))
            .ThenBy(graphic => graphic.GraphicID, StringComparer.Ordinal)
            .Select(graphic => new GraphicCatalogItem((QrGraphicType)graphic.GraphicTypeCode, graphic.GraphicID))
            .ToArray();
    }

    private static int LeadingNumber(string graphicId)
    {
        var separator = graphicId.IndexOf('-');
        var prefix = separator < 0 ? graphicId.AsSpan() : graphicId.AsSpan(0, separator);
        return int.TryParse(prefix, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : int.MaxValue;
    }

    public GraphicDataItem GetGraphic(string id, QrGraphicType graphicType)
    {
        if (!_graphics.TryGetValue(((byte)graphicType, id), out var result))
            throw new KeyNotFoundException($"Graphic with type '{graphicType}' and ID '{id}' was not found.");

        return result;
    }

    public QrRenderOption GetTemplate(int templateId)
    {
        if (!_templateIndex.TryGetValue(templateId, out var template))
            throw new KeyNotFoundException($"Template with ID {templateId} was not found.");

        return TemplateAsOption(template);
    }

    public IReadOnlyList<string> GetGraphicIds(QrGraphicType graphicType)
    {
        if (!_graphicIds.TryGetValue(graphicType, out var ids))
            throw new ArgumentOutOfRangeException(nameof(graphicType), graphicType,
                $"Unsupported graphic type '{graphicType}'.");

        return ids;
    }

    public IReadOnlyList<byte> GetBodyStyleIds() => BodyStyleIds;

    public bool ContainsTemplate(int templateId) => _templateIndex.ContainsKey(templateId);

    public bool ContainsGraphic(string id, QrGraphicType graphicType)
    {
        return id is not null && _graphics.ContainsKey(((byte)graphicType, id));
    }

    public bool ContainsBodyStyle(byte bodyStyle) => _bodyStyles.Contains(bodyStyle);

    private QrRenderOption TemplateAsOption(TemplateDataItem template)
    {
        var result = new QrRenderOption(2000);

        if (!string.IsNullOrEmpty(template.BackgroundColor))
            result.Colors.Background = template.BackgroundColor.FromHtml();

        if (!string.IsNullOrEmpty(template.BodyColor))
            result.Colors.Body = template.BodyColor.FromHtml();

        if (!string.IsNullOrEmpty(template.BallColor))
            result.Eyes.SetBallColor(template.BallColor.FromHtml());

        if (!string.IsNullOrEmpty(template.FrameColor))
            result.Eyes.SetFrameColor(template.FrameColor.FromHtml());

        result.Eyes.SetBall(template.Ball);
        result.Body = template.Body;
        result.Eyes.SetFrame(template.Frame);

        if (!string.IsNullOrEmpty(template.BodyColorGradient))
        {
            result.Colors.BackgroundType = template.GradientType switch
            {
                null => QrColorType.LinearGradient,
                (byte)QrColorType.Solid => QrColorType.Solid,
                (byte)QrColorType.LinearGradient => QrColorType.LinearGradient,
                (byte)QrColorType.RadialGradient => QrColorType.RadialGradient,
                _ => throw new InvalidDataException(
                    $"Template {template.Code} has unsupported GradientType {template.GradientType}. Supported values are 0 (Solid), 1 (LinearGradient), and 2 (RadialGradient).")
            };

            result.Colors.Gradient = template.BodyColorGradient.FromHtml();
            result.Eyes.HasGradient = template.GradientOnEyes.GetValueOrDefault() == 1;
        }

        if (template.QuietZonePixel is >= 0)
            result.QuietZone = template.QuietZonePixel.Value;
        else if (template.QuietZoneModules is >= 0)
            result.QuietZoneModules = template.QuietZoneModules.Value;

        if (string.IsNullOrEmpty(template.Logo)) return result;

        result.Logo = _logoStorage.Load(template.Logo);

        return result;
    }

    private sealed class ResourceIndex
    {
        private ResourceIndex(
            Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> graphics,
            Dictionary<int, TemplateDataItem> templates)
        {
            Graphics = graphics;
            Templates = templates;
        }

        public Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> Graphics { get; }

        public Dictionary<int, TemplateDataItem> Templates { get; }

        public static ResourceIndex Create(
            IReadOnlyList<GraphicDataItem> graphics,
            IReadOnlyList<TemplateDataItem> templates)
        {
            return new ResourceIndex(BuildGraphicIndex(graphics), BuildTemplateIndex(templates));
        }
    }
}
