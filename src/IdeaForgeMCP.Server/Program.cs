using IdeaForgeMCP.Server.Application.Changes;
using IdeaForgeMCP.Server.Application.Ideas;
using IdeaForgeMCP.Server.Infrastructure.Notion;
using IdeaForgeMCP.Server.Infrastructure.Persistence;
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

app.MapHealthChecks("/health");
app.MapMcp("/mcp");

app.Run();

public partial class Program { }
