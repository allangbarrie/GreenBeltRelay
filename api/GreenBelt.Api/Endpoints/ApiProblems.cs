using Microsoft.AspNetCore.Http.HttpResults;

namespace GreenBelt.Api.Endpoints;

/// <summary>
/// Every error the API returns uses the same RFC 9457 "problem details" JSON shape,
/// so the React app needs only one way of reading and showing errors.
/// </summary>
public static class ApiProblems
{
    /// <summary>409: the request is valid but clashes with existing data (duplicate name, bib already issued...).</summary>
    public static ProblemHttpResult Conflict(string detail) =>
        TypedResults.Problem(title: "Conflict", detail: detail, statusCode: StatusCodes.Status409Conflict);

    /// <summary>
    /// 400 for a single field, in the same shape (and with the same PascalCase field names) as the
    /// errors produced automatically from the [Required]/[Range] attributes on the request DTOs.
    /// </summary>
    public static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
