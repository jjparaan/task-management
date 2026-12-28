using System.Text.Json.Serialization;
using TaskManagement.Api.Common;
using TaskManagement.Api.Composition;
using TaskManagement.Api.Endpoints;
using TaskManagement.Application;
using TaskManagement.Application.Abstractions;
using TaskManagement.Infrastructure;
using TaskManagement.Infrastructure.Seeding;
using Microsoft.AspNetCore.HttpOverrides;

// Composition root: the only place the Api project touches Infrastructure (see docs/architecture/backend.md).
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActor, HttpCurrentActor>();
builder.Services.AddJwtAuthentication();
builder.Services.AddPermissionPolicies();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Problem-details bodies for 4xx/5xx, and a handler that maps binding failures to field-keyed validation errors.
// ThrowOnBadRequest is switched on in every environment so those failures reach the handler (it defaults to Development only).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);

// Only applied when ForwardedHeaders:Enabled is true (see below). The proxy lists are cleared because the reverse proxy
// is not necessarily on loopback; only enable this when the API is reachable exclusively through that proxy.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.Services.AddApiRateLimiting();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync(app.Configuration);

// Opt-in: trust X-Forwarded-For/-Proto from the reverse proxy so rate limiting sees real client IPs.
// Must run before the rate limiter.
if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
    app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapAuth();
app.MapCalendar();
app.MapMyCalendar();
app.MapNotifications();
app.MapTeams();
app.MapHolidays();
app.MapUsers();
app.MapRoles();
app.MapSystemSettings();
app.MapAudit();

app.Run();

public partial class Program;
