using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IdeaForgeMCP.Server.Application.Changes;
using IdeaForgeMCP.Server.Application.Ideas;
using IdeaForgeMCP.Server.Domain.Ideas;
using Microsoft.Extensions.Options;

namespace IdeaForgeMCP.Server.Infrastructure.Notion;

/// <summary>
/// Performs a single Notion write for an already-confirmed preview.
/// Ambiguous transport failures are never retried automatically.
/// </summary>
public sealed class NotionIdeaChangeWriter(
    HttpClient httpClient,
    IOptions<NotionOptions> options,
    IIdeaLookup ideaLookup) : IIdeaChangeWriter
{
    private readonly NotionOptions _settings = options.Value;

    public async Task<IdeaChangeExecutionResult> ExecuteAsync(
        IdeaChangePreview preview,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preview);

        try
        {
            var schema = await GetCompatibleSchemaAsync(cancellationToken);
            var dataSourceId = await GetDataSourceIdAsync(cancellationToken);

            if (preview.Kind == IdeaChangeKind.Update)
            {
                if (string.IsNullOrWhiteSpace(preview.TargetPageId))
                {
                    return new(IdeaChangeExecutionStatus.WriteFailed, "The update preview has no target page.");
                }

                var current = await ideaLookup.GetByIdAsync(preview.TargetPageId, cancellationToken);
                if (current is null)
                {
                    return new(IdeaChangeExecutionStatus.TargetNotFound, "The target idea no longer exists.");
                }

                if (preview.Changes.Any(change =>
                    !string.Equals(ReadCanonicalValue(current, change.FieldName), change.Before, StringComparison.Ordinal)))
                {
                    return new(IdeaChangeExecutionStatus.PreviewStale,
                        "The idea has changed since this preview was created. Create a fresh preview before updating.");
                }
            }

            var unsupportedChange = preview.Changes.FirstOrDefault(change =>
                change.After is not null && !schema.Mappings.ContainsKey(change.FieldName));
            if (unsupportedChange is not null)
            {
                return new(IdeaChangeExecutionStatus.WriteFailed,
                    $"The Notion data source is missing the optional property for '{unsupportedChange.FieldName}'. No write was attempted.");
            }

            var properties = BuildProperties(preview.Changes, schema, preview.Kind == IdeaChangeKind.Create);
            var body = preview.Kind == IdeaChangeKind.Create
                ? JsonSerializer.Serialize(new
                {
                    parent = new { data_source_id = dataSourceId },
                    properties
                })
                : JsonSerializer.Serialize(new { properties });

            using var request = CreateRequest(
                preview.Kind == IdeaChangeKind.Create ? HttpMethod.Post : HttpMethod.Patch,
                preview.Kind == IdeaChangeKind.Create
                    ? "pages"
                    : $"pages/{Uri.EscapeDataString(preview.TargetPageId!)}",
                body);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                return new(IdeaChangeExecutionStatus.WriteFailed,
                    $"Notion rejected the write with HTTP {status}. The preview has been consumed; review Notion before creating a new preview.");
            }

            string? pageId = preview.TargetPageId;
            string? ideaId = null;
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                var page = document.RootElement;
                if (page.TryGetProperty("id", out var id))
                {
                    pageId = id.GetString() ?? pageId;
                }
                if (pageId is not null)
                {
                    ideaId = NotionIdeaPageMapper.Map(page, schema).IdeaId;
                }
            }
            catch (JsonException)
            {
                // A 2xx response means Notion accepted the write even if its response body is unusable.
            }

            return new(IdeaChangeExecutionStatus.Written,
                preview.Kind == IdeaChangeKind.Create
                    ? "Notion accepted the create request."
                    : "Notion accepted the update request.",
                pageId,
                ideaId);
        }
        catch (OperationCanceledException)
        {
            return new(IdeaChangeExecutionStatus.OutcomeUnknown,
                "The Notion request timed out or was interrupted. Its outcome is unknown. Check Notion manually before attempting another write.");
        }
        catch (HttpRequestException exception) when (exception.StatusCode is null)
        {
            return new(IdeaChangeExecutionStatus.OutcomeUnknown,
                "The Notion connection failed and the write outcome may be unknown. Check Notion manually before attempting another write.");
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or JsonException)
        {
            return new(IdeaChangeExecutionStatus.WriteFailed,
                "The Notion write could not be completed. Review the integration configuration and create a new preview if appropriate.");
        }
    }

    private static Dictionary<string, object?> BuildProperties(
        IReadOnlyList<IdeaFieldChange> changes,
        NotionSchemaValidationResult schema,
        bool requireTitle)
    {
        var properties = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var change in changes)
        {
            if (!schema.Mappings.TryGetValue(change.FieldName, out var mapping))
            {
                continue;
            }

            object? notionValue = mapping.ExpectedType switch
            {
                "title" => new { title = TextSegments(change.After) },
                "rich_text" => new { rich_text = TextSegments(change.After) },
                "select" => new { select = change.After is null ? null : new { name = change.After } },
                "status" => new { status = change.After is null ? null : new { name = change.After } },
                "multi_select" => new
                {
                    multi_select = change.After is null
                        ? Array.Empty<object>()
                        : JsonSerializer.Deserialize<string[]>(change.After)!.Select(name => new { name }).ToArray()
                },
                "url" => new { url = change.After },
                _ => null
            };

            if (notionValue is not null)
            {
                properties[mapping.NotionName] = notionValue;
            }
        }

        if (requireTitle && !properties.ContainsKey("Idea"))
        {
            throw new InvalidOperationException("A new idea must include its title property.");
        }
        return properties;
    }

    private static object[] TextSegments(string? value) =>
        string.IsNullOrEmpty(value) ? [] : [new { text = new { content = value } }];

    private static string? ReadCanonicalValue(Idea idea, string fieldName) => fieldName switch
    {
        "Title" => idea.Title,
        "Problem" => idea.Problem,
        "TargetUser" => idea.TargetUser,
        "ProposedSolution" => idea.ProposedSolution,
        "ValueProposition" => idea.ValueProposition,
        "MvpScope" => idea.MvpScope,
        "Risks" => idea.Risks,
        "Assumptions" => idea.Assumptions,
        "OpenQuestions" => idea.OpenQuestions,
        "EffortEstimate" => idea.EffortEstimate,
        "Differentiation" => idea.Differentiation,
        "Urgency" => idea.Urgency,
        "ValidationStatus" => idea.ValidationStatus,
        "LifecycleStatus" => idea.LifecycleStatus,
        "Categories" => idea.Categories.Count == 0 ? null : JsonSerializer.Serialize(idea.Categories),
        "SourceAssistant" => idea.SourceAssistant,
        "SourceConversation" => idea.SourceConversation?.ToString(),
        "ProvenanceNotes" => idea.ProvenanceNotes,
        "UserDecision" => idea.UserDecision,
        _ => null
    };

    private async Task<NotionSchemaValidationResult> GetCompatibleSchemaAsync(CancellationToken cancellationToken)
    {
        var id = await GetDataSourceIdAsync(cancellationToken);
        using var request = CreateRequest(HttpMethod.Get, $"data_sources/{Uri.EscapeDataString(id)}");
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var result = NotionIdeaSchemaMapper.Validate(NotionDatabaseSchema.Parse(document.RootElement));
        if (!result.IsCompatible)
        {
            throw new InvalidOperationException("The Notion data source schema is incompatible.");
        }
        return result;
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

        using var request = CreateRequest(HttpMethod.Get, $"databases/{Uri.EscapeDataString(_settings.DatabaseId)}");
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var sources = document.RootElement.GetProperty("data_sources");
        if (sources.GetArrayLength() == 0)
        {
            throw new JsonException("The Notion database has no data source.");
        }
        return sources[0].GetProperty("id").GetString()
            ?? throw new JsonException("The Notion data source identifier is missing.");
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, string? body = null)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            throw new InvalidOperationException("Notion integration credentials are not configured.");
        }
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        request.Headers.Add("Notion-Version", _settings.ApiVersion);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }
        return request;
    }
}
