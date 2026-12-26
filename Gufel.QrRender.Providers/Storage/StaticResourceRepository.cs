using System.Text.Json;
using Gufel.QrRender.Models;
using Gufel.QrRender.Models.Storage;
using Gufel.QrRender.Models.Storage.Model;

namespace Gufel.QrRender.Providers.Storage;

public class StaticResourceRepository : IResourceRepository
{
    private static readonly JsonSerializerOptions Options = new()
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
    };

    private readonly ILogoLoader _logoStorage;
    private readonly Dictionary<(byte GraphicTypeCode, string GraphicID), GraphicDataItem> _graphics;
    private readonly IReadOnlyList<TemplateDataItem> _templates;

    public StaticResourceRepository(ILogoLoader logoStorage)
        : this(logoStorage,
            JsonSerializer.Deserialize<IReadOnlyList<GraphicDataItem>>(Properties.Resources.GraphicData, Options)!,
            JsonSerializer.Deserialize<IReadOnlyList<TemplateDataItem>>(Properties.Resources.Template, Options)!)
    {
    }

    internal StaticResourceRepository(
        ILogoLoader logoStorage,
        IReadOnlyList<GraphicDataItem> graphics,
        IReadOnlyList<TemplateDataItem> templates)
    {
        _logoStorage = logoStorage;
        _graphics = BuildGraphicIndex(graphics);
        _templates = templates;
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

    public GraphicDataItem GetGraphic(string id, QrGraphicType graphicType)
    {
        if (!_graphics.TryGetValue(((byte)graphicType, id), out var result))
            throw new KeyNotFoundException($"Graphic with type '{graphicType}' and ID '{id}' was not found.");

        return result;
    }

    public QrRenderOption GetTemplate(int templateId)
    {
        var template = _templates?.FirstOrDefault(x => x.Code == templateId);
        if (template == null)
            throw new KeyNotFoundException($"Template with ID {templateId} was not found.");

        return TemplateAsOption(template);
    }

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

        if (string.IsNullOrEmpty(template.Logo)) return result;

        result.Logo = _logoStorage.Load(template.Logo);

        return result;
    }
}