using System.Text.Json;
using TaskManagement.Application.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace TaskManagement.Api.Common;

/// <summary>
/// Turns framework request-binding failures (malformed JSON, a value of the wrong type such as <c>"categoryId": ""</c>,
/// an unparsable query value) into the same field-keyed validation problem the endpoints return, instead of a bare 400.
/// </summary>
public sealed class BadRequestExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException bad) return false;

        var (field, message) = bad.InnerException is JsonException json
            ? (FieldFromPath(json.Path), "The value is not valid.")
            : ("request", "The request is not valid.");

        var errors = new ValidationErrors().Add(field, message);
        await errors.ToProblem().ExecuteAsync(httpContext);
        return true;
    }

    /// <summary>"$.teamId" -> "teamId"; "$.items[0].userId" -> "items"; anything else -> "request".</summary>
    internal static string FieldFromPath(string? path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("$.", StringComparison.Ordinal)) return "request";
        var name = path[2..].Split('.', '[')[0];
        return name.Length == 0 ? "request" : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
