using Microsoft.AspNetCore.Mvc;

namespace Gufel.QrRender.Api.Infrastructure;

public static class ApiResults
{
    public static BadRequestObjectResult Validation(Dictionary<string, string[]> errors)
    {
        return new BadRequestObjectResult(new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest
        });
    }

    public static ConflictObjectResult Conflict(string detail)
    {
        return new ConflictObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Catalog conflict",
            Detail = detail
        });
    }

    public static NotFoundObjectResult NotFound(string detail)
    {
        return new NotFoundObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Not found",
            Detail = detail
        });
    }
}
