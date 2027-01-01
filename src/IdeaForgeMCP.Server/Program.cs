using System.Security.Claims;
using System.Threading.RateLimiting;
using IdeaForgeMCP.Server.Application.Changes;
using IdeaForgeMCP.Server.Application.Ideas;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using IdeaForgeMCP.Server.Infrastructure.Persistence;
using IdeaForgeMCP.Server.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.AspNetCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<NotionOptions>(
    builder.Configuration.GetSection(NotionOptions.SectionName));

builder.Services.AddHttpClient<NotionConnectionValidator>(
    client => client.BaseAddress = new Uri("https://api.notion.com/v1/"));
builder.Services.AddTransient<INotionConnectionValidator>(
    serviceProvider => serviceProvider.GetRequiredService<NotionConnectionValidator>());

builder.Services.AddHttpClient<NotionIdeaRepository>(
    client => client.BaseAddress = new Uri("https://api.notion.com/v1/"));
builder.Services.AddTransient<INotionIdeaRepository>(
    serviceProvider => serviceProvider.GetRequiredService<NotionIdeaRepository>());
builder.Services.AddTransient<IIdeaLookup>(
    serviceProvider => serviceProvider.GetRequiredService<NotionIdeaRepository>());

builder.Services.AddHttpClient<NotionIdeaChangeWriter>(
    client => client.BaseAddress = new Uri("https://api.notion.com/v1/"));
builder.Services.AddTransient<IIdeaChangeWriter>(
    serviceProvider => serviceProvider.GetRequiredService<NotionIdeaChangeWriter>());

builder.Services.AddScoped<IdeaChangePreviewWorkflow>();

builder.Services.AddSingleton<IValidateOptions<McpSecurityOptions>, McpSecurityOptionsValidator>();
builder.Services.AddOptions<McpSecurityOptions>()
    .Bind(builder.Configuration.GetSection(McpSecurityOptions.SectionName))
    .ValidateOnStart();

builder.Services
    .AddAuthentication(McpApiKeyAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, McpApiKeyAuthenticationHandler>(
        McpApiKeyAuthenticationHandler.SchemeName,
        _ => { });
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("mcp", context =>
    {
        var security = context.RequestServices
            .GetRequiredService<IOptions<McpSecurityOptions>>()
            .Value;
        var clientId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            clientId,
            _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = security.RateLimitPermitLimit,
                QueueLimit = 0,
                Window = TimeSpan.FromSeconds(security.RateLimitWindowSeconds)
            });
    });
});

var previewStoreConnectionString = builder.Configuration.GetConnectionString("IdeaForge");
if (!string.IsNullOrWhiteSpace(previewStoreConnectionString))
{
    builder.Services.AddSingleton(NpgsqlDataSource.Create(previewStoreConnectionString));
    builder.Services.AddSingleton<PostgresIdeaChangePreviewStore>();
    builder.Services.AddSingleton<IIdeaChangePreviewStore>(
        serviceProvider => serviceProvider.GetRequiredService<PostgresIdeaChangePreviewStore>());
    builder.Services.AddHostedService<PostgresIdeaChangePreviewStore>(
        serviceProvider => serviceProvider.GetRequiredService<PostgresIdeaChangePreviewStore>());
}

builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapMcp("/mcp")
    .RequireAuthorization()
    .RequireRateLimiting("mcp");

app.Run();

public partial class Program { }
