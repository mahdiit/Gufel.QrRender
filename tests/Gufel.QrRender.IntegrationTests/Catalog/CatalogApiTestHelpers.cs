using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gufel.QrRender.Api.Features.Assets;
using Gufel.QrRender.Api.Features.Rendering;
using Gufel.QrRender.Api.Features.Templates;
using Gufel.QrRender.Models;
using ImageMagick;

namespace Gufel.QrRender.IntegrationTests.Catalog;

public static class CatalogApiTestHelpers
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static StringContent JsonContent(object value)
        => new(JsonSerializer.Serialize(value, JsonOptions), Encoding.UTF8, "application/json");

    public static Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string url, object value)
        => client.PostAsync(url, JsonContent(value));

    public static Task<HttpResponseMessage> PutJsonAsync(HttpClient client, string url, object value)
        => client.PutAsync(url, JsonContent(value));

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(json, JsonOptions)!;
    }

    public static async Task<Dictionary<string, string[]>> ReadValidationErrorsAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        if (document.RootElement.TryGetProperty("errors", out var errorsElement)
            && errorsElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in errorsElement.EnumerateObject())
            {
                errors[property.Name] = property.Value.EnumerateArray()
                    .Select(item => item.GetString() ?? string.Empty)
                    .ToArray();
            }
        }

        return errors;
    }

    public static GraphicWriteRequest Graphic(
        string graphicId,
        string graphicData = "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />",
        int code = 1,
        int graphicSize = 100,
        string? topLeft = null,
        string? topRight = null,
        string? bottomLeft = null)
    {
        return new GraphicWriteRequest
        {
            GraphicId = graphicId,
            Code = code,
            GraphicData = graphicData,
            GraphicSize = graphicSize,
            TopLeft = topLeft,
            TopRight = topRight,
            BottomLeft = bottomLeft
        };
    }

    public static AssetWriteRequest FrameRequest(
        string id,
        string? graphicId = null,
        int graphicSize = 100,
        string? topLeft = null,
        string graphicData = "<rect x=\"10\" y=\"10\" width=\"80\" height=\"80\" />")
    {
        var key = id[(id.IndexOf('-', StringComparison.Ordinal) + 1)..];
        return new AssetWriteRequest
        {
            Id = id,
            Graphics =
            [
                Graphic(graphicId ?? key, graphicData, graphicSize: graphicSize, topLeft: topLeft)
            ]
        };
    }

    public static AssetWriteRequest BallRequest(string id, string? graphicId = null)
    {
        return FrameRequest(id, graphicId);
    }

    public static AssetWriteRequest BodyRequest(
        string id,
        int style,
        Action<List<GraphicWriteRequest>>? mutate = null)
    {
        var graphics = Enumerable.Range(0, 16)
            .Select(index =>
            {
                var suffix = Convert.ToString(index, 2).PadLeft(4, '0');
                return Graphic($"{style}-{suffix}", code: index + 1);
            })
            .ToList();
        mutate?.Invoke(graphics);
        return new AssetWriteRequest { Id = id, Graphics = graphics };
    }

    public static AssetWriteRequest LogoRequest(
        string id,
        string fileName,
        string mediaType,
        byte[] content)
    {
        return new AssetWriteRequest
        {
            Id = id,
            Logo = new LogoWriteRequest
            {
                FileName = fileName,
                MediaType = mediaType,
                ContentBase64 = Convert.ToBase64String(content)
            }
        };
    }

    public static byte[] SvgLogoBytes(string svg) => Encoding.UTF8.GetBytes(svg);

    public static string SimpleSvgLogo(string color = "#ff0000")
        => $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><rect width=\"24\" height=\"24\" fill=\"{color}\" /></svg>";

    public static byte[] RasterBytes(MagickFormat format, uint width = 16, uint height = 16)
    {
        using var image = new MagickImage(MagickColors.Red, width, height);
        return image.ToByteArray(format);
    }

    public static TemplateWriteRequest TemplateRequest(
        int code,
        string name = "Custom Template",
        int frame = 0,
        int ball = 0,
        int body = 0,
        string? logo = null)
    {
        return new TemplateWriteRequest
        {
            Code = code,
            Name = name,
            BodyColor = "#000000",
            FrameColor = "#000000",
            BallColor = "#000000",
            BackgroundColor = "#FFFFFF",
            QuietZonePixel = 60,
            Frame = frame,
            Ball = ball,
            Body = body,
            Logo = logo
        };
    }

    public static QrRenderByOption RenderOptionRequest(
        byte body = 0,
        byte frame = 0,
        byte ball = 0,
        int? quietZone = null,
        int? quietZoneModules = null,
        UiExportType exportType = UiExportType.Svg,
        UiServiceType? serviceType = null,
        QrColorType backgroundType = QrColorType.Solid,
        string? gradient = null,
        string payload = "sample",
        bool hasGradient = false,
        int boxSize = 512)
    {
        QrEyeViewModel Eye(byte eyeFrame, byte eyeBall) => new()
        {
            Frame = eyeFrame,
            Ball = eyeBall,
            FrameColor = "#000000",
            BallColor = "#000000"
        };

        return new QrRenderByOption
        {
            Payload = payload,
            ExportType = exportType,
            ServiceType = serviceType,
            Level = QRCoder.QRCodeGenerator.ECCLevel.M,
            Option = new QrRenderOptionViewModel
            {
                Body = body,
                BoxSize = boxSize,
                QuietZone = quietZone,
                QuietZoneModules = quietZoneModules,
                Eyes = new QrEyesViewModel
                {
                    UpperLeft = Eye(frame, ball),
                    UpperRight = Eye(frame, ball),
                    LowerLeft = Eye(frame, ball),
                    HasGradient = hasGradient
                },
                Colors = new QrColorsViewModel
                {
                    Body = "#000000",
                    Background = "#FFFFFF",
                    BackgroundType = backgroundType,
                    Gradient = gradient
                }
            }
        };
    }
}
