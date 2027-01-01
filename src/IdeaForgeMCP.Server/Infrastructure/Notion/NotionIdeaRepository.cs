using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IdeaForgeMCP.Server.Application.Ideas;
using IdeaForgeMCP.Server.Domain.Ideas;
using Microsoft.Extensions.Options;

namespace IdeaForgeMCP.Server.Infrastructure.Notion;

public interface INotionIdeaRepository
{
    Task<NotionIdeaSearchResult> SearchAsync(
        string? titleQuery,
        int pageSize,
        string? cursor,
        CancellationToken cancellationToken);

    Task<Idea?> GetByIdAsync(string pageId, CancellationToken cancellationToken);
}

public sealed record NotionIdeaSearchResult(
    IReadOnlyList<Idea> Ideas,
    bool HasMore,
    string? NextCursor);

/// <summary>
/// Read-only repository for ideas stored in the configured Notion data source.
/// </summary>
public sealed class NotionIdeaRepository(
    HttpClient httpClient,
    IOptions<NotionOptions> options) : INotionIdeaRepository, IIdeaLookup
{
    private const int MaximumPageSize = 100;
    private readonly NotionOptions _settings = options.Value;

    public async Task<NotionIdeaSearchResult> SearchAsync(
        string? titleQuery,
        int pageSize,
        string? cursor,
        CancellationToken cancellationToken)
    {
        if (pageSize is < 1 or > MaximumPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                pageSize,
                $"Page size must be between 1 and {MaximumPageSize}.");
        }

        var schema = await GetCompatibleSchemaAsync(cancellationToken);
        var dataSourceId = await GetDataSourceIdAsync(cancellationToken);

        var requestBody = new Dictionary<string, object?>
        {
            ["page_size"] = pageSize
        };

        if (!string.IsNullOrWhiteSpace(titleQuery))
        {
            var titleMapping = schema.Mappings["Title"];
            requestBody["filter"] = new
            {
                property = titleMapping.NotionName,
                title = new { contains = titleQuery }
            };
        }

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            requestBody["start_cursor"] = cursor;
        }

        using var request = CreateRequest(
            HttpMethod.Post,
            $"data_sources/{Uri.EscapeDataString(dataSourceId)}/query",
            HttpContent(requestBody));

        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;

        if (!root.TryGetProperty("results", out var results) ||
            results.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("The Notion query response did not contain a results array.");
        }

        var ideas = results.EnumerateArray()
            .Select(page => NotionIdeaPageMapper.Map(page, schema))
            .ToArray();

        var hasMore = root.TryGetProperty("has_more", out var hasMoreElement) &&
                      hasMoreElement.ValueKind == JsonValueKind.True;
        var nextCursor = root.TryGetProperty("next_cursor", out var cursorElement) &&
                         cursorElement.ValueKind == JsonValueKind.String
            ? cursorElement.GetString()
            : null;

        if (hasMore && string.IsNullOrWhiteSpace(nextCursor))
        {
            throw new JsonException("The Notion query indicated more results but did not return a cursor.");
        }

        return new NotionIdeaSearchResult(ideas, hasMore, nextCursor);
    }

    public async Task<Idea?> GetByIdAsync(string pageId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pageId))
        {
            throw new ArgumentException("A Notion page identifier is required.", nameof(pageId));
        }

        var schema = await GetCompatibleSchemaAsync(cancellationToken);
        using var request = CreateRequest(
            HttpMethod.Get,
            $"pages/{Uri.EscapeDataString(pageId)}");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return NotionIdeaPageMapper.Map(document.RootElement, schema);
    }

    private async Task<string> GetDataSourceIdAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_settings.DataSourceId))
        {
            return _settings.DataSourceId;
        }

        if (string.IsNullOrWhiteSpace(_settings.DatabaseId))
        {
            throw new InvalidOperationException("Notion database configuration is missing.");
        }

        using var request = CreateRequest(
            HttpMethod.Get,
            $"databases/{Uri.EscapeDataString(_settings.DatabaseId)}");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!document.RootElement.TryGetProperty("data_sources", out var dataSources) ||
            dataSources.ValueKind != JsonValueKind.Array ||
            dataSources.GetArrayLength() == 0)
        {
            throw new JsonException("The configured Notion database did not return a data source.");
        }

        var first = dataSources[0];
        if (!first.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(id.GetString()))
        {
            throw new JsonException("The Notion database returned an invalid data source identifier.");
        }

        return id.GetString()!;
    }

    private async Task<NotionSchemaValidationResult> GetCompatibleSchemaAsync(
        CancellationToken cancellationToken)
    {
        var dataSourceId = await GetDataSourceIdAsync(cancellationToken);
        using var request = CreateRequest(
            HttpMethod.Get,
            $"data_sources/{Uri.EscapeDataString(dataSourceId)}");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var schema = NotionDatabaseSchema.Parse(document.RootElement);
        var validation = NotionIdeaSchemaMapper.Validate(schema);

        if (!validation.IsCompatible)
        {
            throw new InvalidOperationException(
                "The configured Notion data source schema is incompatible with the canonical idea model. " +
                string.Join(" ", validation.Errors));
        }

        return validation;
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        string relativeUri,
        HttpContent? content = null)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            throw new InvalidOperationException("Notion integration credentials are not configured.");
        }

        var request = new HttpRequestMessage(method, relativeUri)
        {
            Content = content
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        request.Headers.Add("Notion-Version", _settings.ApiVersion);
        return request;
    }

    private static StringContent HttpContent(object body) =>
        new(
            JsonSerializer.Serialize(body),
            Encoding.UTF8,
            "application/json");

    private static Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (response.IsSuccessStatusCode)
        {
            return Task.CompletedTask;
        }

        // Deliberately do not include Notion response bodies: they may contain user data.
        var statusCode = (int)response.StatusCode;
        var reason = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "The Notion integration token was rejected.",
            HttpStatusCode.Forbidden => "The Notion integration does not have permission to access this resource.",
            HttpStatusCode.NotFound => "The requested Notion resource was not found.",
            HttpStatusCode.TooManyRequests => "The Notion API rate limit was reached.",
            _ => $"The Notion API returned HTTP {statusCode}."
        };

        throw new HttpRequestException(reason, null, response.StatusCode);
    }
}
