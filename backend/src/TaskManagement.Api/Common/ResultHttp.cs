using TaskManagement.Application.Common;

namespace TaskManagement.Api.Common;

/// <summary>The one place a use-case outcome becomes an HTTP response.</summary>
public static class ResultHttp
{
    /// <summary>An RFC 7807 validation problem (HTTP 400) with the errors keyed by field.</summary>
    public static IResult ToProblem(this ValidationErrors errors) => Results.ValidationProblem(errors.ToDictionary());

    /// <summary>Maps a failure to its status code and problem body; a success goes through <paramref name="onSuccess"/>.</summary>
    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult> onSuccess) => result.Kind switch
    {
        ResultKind.Success => onSuccess(result.Value),
        ResultKind.Invalid => result.Errors.ToProblem(),
        ResultKind.NotFound => Results.NotFound(),
        ResultKind.Conflict => Results.Problem(title: result.Message, statusCode: StatusCodes.Status409Conflict),
        ResultKind.NeedsConfirmation => Results.Problem(
            title: result.Message, statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["needsConfirmation"] = true, ["dates"] = result.Dates }),
        ResultKind.Unauthorized => Results.Problem(title: result.Message, statusCode: StatusCodes.Status401Unauthorized),
        ResultKind.Forbidden => Results.Problem(title: result.Message, statusCode: StatusCodes.Status403Forbidden),
        _ => throw new InvalidOperationException($"Unhandled result kind {result.Kind}."),
    };

    /// <summary>200 with the value as JSON.</summary>
    public static IResult ToOk<T>(this Result<T> result) => result.ToHttp(value => Results.Ok(value));

    /// <summary>201 with a Location header built from the value.</summary>
    public static IResult ToCreated<T>(this Result<T> result, Func<T, string> location) =>
        result.ToHttp(value => Results.Created(location(value), value));
}
