using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TaskManagement.Api.Tests;

/// <summary>Reads a 409: a plain refusal, or a question that names the dates it is about.</summary>
internal static class ConfirmationResponse
{
    public static async Task<(string Title, bool NeedsConfirmation, string[] Dates)> ReadConflictAsync(this HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var asks = body.TryGetProperty("needsConfirmation", out var flag) && flag.GetBoolean();
        return (body.GetProperty("title").GetString()!, asks,
            asks ? body.GetProperty("dates").EnumerateArray().Select(d => d.GetString()!).ToArray() : []);
    }
}
