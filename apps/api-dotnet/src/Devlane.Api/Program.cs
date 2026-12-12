using Devlane.Api.Auth;
using Devlane.Api.Common;
using Devlane.Application;
using Devlane.Application.Common;
using Devlane.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.ModelBinding;

DotNetEnv.Env.TraversePath().Load(); // like godotenv
var cfg = AppConfig.Load();

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls($"http://0.0.0.0:{cfg.ServerPort}");
// Actions return IResult, which serialises with the HTTP JSON options; [FromBody] binding uses the MVC ones.
static void ConfigureJson(System.Text.Json.JsonSerializerOptions json)
{
    json.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
    json.Converters.Add(new UtcDateTimeConverter());
}

builder.Services.ConfigureHttpJsonOptions(o => ConfigureJson(o.SerializerOptions));
builder.Services
    .AddControllers(o =>
    {
        // Actions read form and raw bodies themselves (uploads, GitHub webhook signature), so MVC must not consume them first.
        o.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
        o.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
        o.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
        o.Filters.Add<Devlane.Api.Binding.RouteGuidFilter>();
    })
    .AddJsonOptions(o => ConfigureJson(o.JsonSerializerOptions))
    .ConfigureApiBehaviorOptions(o =>
    {
        // Keep the {"error": "..."} contract: actions validate their own input, and no ProblemDetails bodies are added.
        o.SuppressModelStateInvalidFilter = true;
        o.SuppressMapClientErrors = true;
    });

builder.Services.AddSingleton(cfg);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(cfg);

builder.Services.AddAuthentication(SessionAuth.Scheme).AddScheme<AuthenticationSchemeOptions, SessionAuthHandler>(SessionAuth.Scheme, null);
builder.Services.AddAuthorization();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(cfg.CorsAllowOrigin).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();

// `dotnet run -- --routes` prints "METHOD /path" for every endpoint and exits.
if (args.Contains("--routes"))
{
    app.MapControllers();
    foreach (var e in ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>())
    {
        foreach (var m in e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
        {
            Console.WriteLine($"{m} {e.RoutePattern.RawText}");
        }
    }
    return 0;
}

try
{
    await Devlane.Infrastructure.DependencyInjection.MigrateDatabaseAsync(cfg, app.Logger);
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "migrations failed");
    return 1;
}

app.UseExceptionHandler(a => a.Run(async c =>
{
    c.Response.StatusCode = 500;
    await c.Response.WriteAsJsonAsync(new { error = "Internal server error" });
}));
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
await app.RunAsync();
return 0;
