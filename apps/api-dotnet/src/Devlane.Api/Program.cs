using Devlane.Api.Auth;
using Devlane.Api.Config;
using Devlane.Api.Data;
using Devlane.Api.Services;
using Devlane.Api.Stores;
using Microsoft.AspNetCore.Authentication;

DotNetEnv.Env.TraversePath().Load(); // like godotenv
var cfg = AppConfig.Load();
DapperSetup.Configure();

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls($"http://0.0.0.0:{cfg.ServerPort}");
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
    o.SerializerOptions.Converters.Add(new Devlane.Api.Http.UtcDateTimeConverter());
});

builder.Services.AddSingleton(cfg);
builder.Services.AddSingleton<IDbConnectionFactory>(new OracleConnectionFactory(cfg.OracleConnectionString));
builder.Services.AddSingleton<UserStore>();
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddSingleton<AuthService>();
builder.Services.AddSingleton<WorkspaceStore>();
builder.Services.AddSingleton<WorkspaceService>();

builder.Services.AddAuthentication(SessionAuth.Scheme).AddScheme<AuthenticationSchemeOptions, SessionAuthHandler>(SessionAuth.Scheme, null);
builder.Services.AddAuthorization();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(cfg.CorsAllowOrigin).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// Auto-discover feature slices (Features/*): no shared registration file to edit.
var features = typeof(Program).Assembly.GetTypes()
    .Where(t => typeof(Devlane.Api.Features.IFeature).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
    .Select(t => (Devlane.Api.Features.IFeature)Activator.CreateInstance(t)!).ToList();
foreach (var f in features) f.Register(builder.Services, cfg);

var app = builder.Build();

// `dotnet run -- --routes` prints "METHOD /path" for every endpoint and exits (used to diff against the Go route table).
if (args.Contains("--routes"))
{
    var apiGroup0 = app.MapGroup("/api").RequireAuthorization();
    Devlane.Api.Endpoints.Endpoints.Map(app);
    foreach (var f in features) f.Map(apiGroup0, app);
    foreach (var e in ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>())
        foreach (var m in e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
            Console.WriteLine($"{m} {e.RoutePattern.RawText}");
    return 0;
}

try { await Migrator.RunAsync(cfg.OracleConnectionString, app.Logger); }
catch (Exception ex) { app.Logger.LogError(ex, "migrations failed"); return 1; }

app.UseExceptionHandler(a => a.Run(async c =>
{
    c.Response.StatusCode = 500;
    await c.Response.WriteAsJsonAsync(new { error = "Internal server error" });
}));
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
Devlane.Api.Endpoints.Endpoints.Map(app);
var apiGroup = app.MapGroup("/api").RequireAuthorization();
foreach (var f in features) f.Map(apiGroup, app);
await app.RunAsync();
return 0;
