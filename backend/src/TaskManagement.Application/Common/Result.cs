namespace TaskManagement.Application.Common;

public enum ResultKind
{
    /// <summary>The use case did its job; <see cref="Result{T}.Value"/> holds the outcome.</summary>
    Success,

    /// <summary>The input broke a rule; <see cref="Result{T}.Errors"/> says which fields (HTTP 400).</summary>
    Invalid,

    /// <summary>The addressed resource does not exist (HTTP 404).</summary>
    NotFound,

    /// <summary>Another write won a race; <see cref="Result{T}.Message"/> tells the caller what to do (HTTP 409).</summary>
    Conflict,

    /// <summary>The change would remove assignments; the caller must repeat it with <c>confirm</c> (HTTP 409, <c>needsConfirmation</c>).</summary>
    NeedsConfirmation,

    /// <summary>The caller could not be authenticated; <see cref="Result{T}.Message"/> says why (HTTP 401).</summary>
    Unauthorized,

    /// <summary>The caller is signed in but may not do this; <see cref="Result{T}.Message"/> says why (HTTP 403).</summary>
    Forbidden,
}

/// <summary>
/// The outcome of a use case. Use cases never know about HTTP: the API maps each kind to a status code and body in one place.
/// A <typeparamref name="T"/> value converts to a success and a <see cref="ValidationErrors"/> to an invalid result, so a use
/// case can simply <c>return dto;</c> or <c>return errors.Add(...);</c>.
/// </summary>
public sealed class Result<T>
{
    private readonly T? _value;
    private readonly ValidationErrors? _errors;

    internal Result(ResultKind kind, T? value, ValidationErrors? errors, string? message)
    {
        Kind = kind;
        _value = value;
        _errors = errors;
        Message = message;
    }

    public ResultKind Kind { get; }

    public bool IsSuccess => Kind == ResultKind.Success;

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"A {Kind} result has no value.");

    public ValidationErrors Errors => _errors ?? throw new InvalidOperationException($"A {Kind} result has no validation errors.");

    /// <summary>The human-readable reason for a <see cref="ResultKind.Conflict"/>, <see cref="ResultKind.Unauthorized"/> or <see cref="ResultKind.Forbidden"/> result.</summary>
    public string? Message { get; }

    /// <summary>The dates a <see cref="ResultKind.NeedsConfirmation"/> result is about.</summary>
    public IReadOnlyList<DateOnly> Dates { get; internal init; } = [];

    public static Result<T> Success(T value) => new(ResultKind.Success, value, null, null);

    public static Result<T> Invalid(ValidationErrors errors) => new(ResultKind.Invalid, default, errors, null);

    public static Result<T> NotFound() => new(ResultKind.NotFound, default, null, null);

    public static Result<T> Conflict(string message) => new(ResultKind.Conflict, default, null, message);

    public static Result<T> NeedsConfirmation(string message, IReadOnlyList<DateOnly> dates) =>
        new(ResultKind.NeedsConfirmation, default, null, message) { Dates = dates };

    public static Result<T> Unauthorized(string message) => new(ResultKind.Unauthorized, default, null, message);

    public static Result<T> Forbidden(string message) => new(ResultKind.Forbidden, default, null, message);

    /// <summary>The same failure for a use case that returns something else. Not for a success, which has a value of its own.</summary>
    public Result<TOther> As<TOther>() => IsSuccess
        ? throw new InvalidOperationException("A success cannot be passed on as another type.")
        : new Result<TOther>(Kind, default, _errors, Message) { Dates = Dates };

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(ValidationErrors errors) => Invalid(errors);
}
