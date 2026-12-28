namespace Gufel.QrRender.Api.Features.Templates;

public sealed record TemplateSummaryResponse(int Code, string Name);

public sealed record TemplateResponse
{
    public int Code { get; init; }

    public required string Name { get; init; }

    public string? BodyColor { get; init; }

    public string? FrameColor { get; init; }

    public string? BallColor { get; init; }

    public string? BackgroundColor { get; init; }

    public int? QuietZonePixel { get; init; }

    public int? QuietZoneModules { get; init; }

    public int Frame { get; init; }

    public int Ball { get; init; }

    public int Body { get; init; }

    public string? Logo { get; init; }

    public string? LogoBackground { get; init; }

    public double? LogoPadding { get; init; }

    public string? BodyColorGradient { get; init; }

    public int? GradientOnEyes { get; init; }

    public int? GradientType { get; init; }
}

public sealed record TemplateWriteRequest
{
    public int Code { get; init; }

    public string? Name { get; init; }

    public string? BodyColor { get; init; }

    public string? FrameColor { get; init; }

    public string? BallColor { get; init; }

    public string? BackgroundColor { get; init; }

    public int? QuietZonePixel { get; init; }

    public int? QuietZoneModules { get; init; }

    public int? Frame { get; init; }

    public int? Ball { get; init; }

    public int? Body { get; init; }

    public string? Logo { get; init; }

    public string? LogoBackground { get; init; }

    public double? LogoPadding { get; init; }

    public string? BodyColorGradient { get; init; }

    public int? GradientOnEyes { get; init; }

    public int? GradientType { get; init; }
}
