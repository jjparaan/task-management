namespace TaskManagement.Application.Abstractions;

/// <summary>The signed-in caller, as read from the access token's claims (any of them may be missing).</summary>
public sealed record CurrentUser(string? Id, string? Username, string? Name, IReadOnlyList<string> Roles);
