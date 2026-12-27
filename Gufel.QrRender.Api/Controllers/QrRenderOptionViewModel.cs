using System.ComponentModel.DataAnnotations;
using Gufel.QrRender.Models;
using QRCoder;

namespace Gufel.QrRender.Api.Controllers
{
    public record QrRenderByOption
    {
        [Required]
        public required string Payload { get; init; }

        [Required]
        public required QrRenderOptionViewModel Option { get; init; }

        [Required]
        public UiExportType ExportType { get; init; }

        public UiServiceType? ServiceType { get; init; }

        [Required]
        public QRCodeGenerator.ECCLevel Level { get; init; }
    }

    public record QrRenderOptionViewModel
    {
        [Required]
        public byte Body { get; init; }

        [Required]
        [Range(128, 5000)]
        public int BoxSize { get; init; }

        [Range(0, int.MaxValue)]
        public int? QuietZone { get; init; }

        [Range(0, int.MaxValue)]
        public int? QuietZoneModules { get; init; }

        [Required]
        public required QrEyesViewModel Eyes { get; init; }

        [Required]
        public required QrColorsViewModel Colors { get; init; }
    }

    public record QrEyesViewModel
    {
        [Required]
        public required QrEyeViewModel UpperLeft { get; init; }

        [Required]
        public required QrEyeViewModel UpperRight { get; init; }

        [Required]
        public required QrEyeViewModel LowerLeft { get; init; }

        public bool HasGradient { get; init; }
    }

    public record QrEyeViewModel
    {
        [Required]
        [RegularExpression(@"^#?(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$")]
        public required string FrameColor { get; init; }

        [Required]
        [RegularExpression(@"^#?(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$")]
        public required string BallColor { get; init; }

        [Required]
        public byte Frame { get; init; }

        [Required]
        public byte Ball { get; init; }
    }

    public class QrColorsViewModel
    {
        [Required]
        [RegularExpression(@"^#?(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$")]
        public required string Body { get; init; }

        [Required]
        [RegularExpression(@"^#?(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$")]
        public required string Background { get; init; }

        [RegularExpression(@"^#?(?:[0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$")]
        public string? Gradient { get; init; }

        [Required]
        public required QrColorType BackgroundType { get; set; }
    }
}
