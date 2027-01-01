using IdeaForgeMCP.Server.Infrastructure.Notion;
using ModelContextProtocol.AspNetCore;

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
