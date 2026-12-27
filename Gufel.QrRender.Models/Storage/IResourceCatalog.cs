using Gufel.QrRender.Models.Storage.Model;

namespace Gufel.QrRender.Models.Storage;

public interface IResourceCatalog
{
    /// <summary>
    /// Version of the design pack format understood by this catalog.
    /// </summary>
    int DesignPackVersion { get; }

    /// <summary>
    /// Templates available for rendering, ordered by template code.
    /// </summary>
    IReadOnlyList<TemplateCatalogItem> Templates { get; }

    /// <summary>
    /// Graphic entries available for rendering.
    /// </summary>
    IReadOnlyList<GraphicCatalogItem> Graphics { get; }

    /// <summary>
    /// Supported graphic IDs for a graphic category.
    /// </summary>
    IReadOnlyList<string> GetGraphicIds(QrGraphicType graphicType);

    /// <summary>
    /// Supported body style IDs. Style 0 renders plain rounded rectangles and has no graphic entries.
    /// </summary>
    IReadOnlyList<byte> GetBodyStyleIds();

    bool ContainsTemplate(int templateId);

    bool ContainsGraphic(string id, QrGraphicType graphicType);

    bool ContainsBodyStyle(byte bodyStyle);
}
