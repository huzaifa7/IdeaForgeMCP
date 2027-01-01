using System.Globalization;
using System.Text.Json;
using IdeaForgeMCP.Server.Domain.Ideas;

namespace IdeaForgeMCP.Server.Infrastructure.Notion;

/// <summary>
/// Converts a Notion page response into the provider-neutral canonical idea model.
/// Property names are taken from the validated live schema mapping, never guessed.
/// </summary>
public static class NotionIdeaPageMapper
{
    public static Idea Map(JsonElement page, NotionSchemaValidationResult schema)
    {
        ArgumentNullException.ThrowIfNull(schema);

        if (!schema.IsCompatible)
        {
            throw new InvalidOperationException(
                "The Notion database schema is incompatible; the page cannot be mapped safely.");
        }

        if (page.ValueKind != JsonValueKind.Object ||
            !page.TryGetProperty("id", out var idElement) ||
            idElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(idElement.GetString()))
        {
            throw new JsonException("The Notion page response did not contain a valid page id.");
        }

        if (!page.TryGetProperty("properties", out var properties) ||
            properties.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The Notion page response did not contain a properties object.");
        }

        var pageId = idElement.GetString()!;
        return new Idea
        {
            Title = GetText(properties, schema, "Title", "title")
                ?? throw new JsonException("The Notion page did not contain its required title."),
            IdeaId = GetUniqueId(properties, schema, "IdeaId"),
            Problem = GetText(properties, schema, "Problem", "rich_text"),
            TargetUser = GetText(properties, schema, "TargetUser", "rich_text"),
            ProposedSolution = GetText(properties, schema, "ProposedSolution", "rich_text"),
            ValueProposition = GetText(properties, schema, "ValueProposition", "rich_text"),
            MvpScope = GetText(properties, schema, "MvpScope", "rich_text"),
            Risks = GetText(properties, schema, "Risks", "rich_text"),
            Assumptions = GetText(properties, schema, "Assumptions", "rich_text"),
            OpenQuestions = GetText(properties, schema, "OpenQuestions", "rich_text"),
            EffortEstimate = GetNamedValue(properties, schema, "EffortEstimate", "select"),
            Differentiation = GetText(properties, schema, "Differentiation", "rich_text"),
            Urgency = GetNamedValue(properties, schema, "Urgency", "select"),
            ValidationStatus = GetNamedValue(properties, schema, "ValidationStatus", "status"),
            LifecycleStatus = GetNamedValue(properties, schema, "LifecycleStatus", "select"),
            Categories = GetMultiSelect(properties, schema, "Categories"),
            SourceAssistant = GetNamedValue(properties, schema, "SourceAssistant", "select"),
            SourceConversation = GetUri(properties, schema, "SourceConversation"),
            ProvenanceNotes = GetText(properties, schema, "ProvenanceNotes", "rich_text"),
            UserDecision = GetNamedValue(properties, schema, "UserDecision", "select"),
            CreatedAt = GetDateTime(properties, schema, "CreatedAt", "created_time"),
            UpdatedAt = GetDateTime(properties, schema, "UpdatedAt", "last_edited_time"),
            NotionPageId = pageId
        };
    }

    private static JsonElement? GetValue(
        JsonElement properties,
        NotionSchemaValidationResult schema,
        string canonicalName,
        string expectedType)
    {
        if (!schema.Mappings.TryGetValue(canonicalName, out var mapping))
        {
            return null;
        }

        if (!string.Equals(mapping.ExpectedType, expectedType, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The schema mapping for '{canonicalName}' is not of the expected type '{expectedType}'.");
        }

        if (!properties.TryGetProperty(mapping.NotionName, out var property))
        {
            return null;
        }

        if (property.ValueKind != JsonValueKind.Object ||
            !property.TryGetProperty(expectedType, out var value))
        {
            throw new JsonException(
                $"The Notion page property '{mapping.NotionName}' did not contain a '{expectedType}' value.");
        }

        return value;
    }

    private static string? GetText(
        JsonElement properties,
        NotionSchemaValidationResult schema,
        string canonicalName,
        string expectedType)
    {
        var value = GetValue(properties, schema, canonicalName, expectedType);
        if (value is null || value.Value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var segments = value.Value.EnumerateArray()
            .Select(segment =>
            {
                if (segment.ValueKind != JsonValueKind.Object)
                {
                    throw new JsonException("A Notion text segment was not an object.");
                }

                if (segment.TryGetProperty("plain_text", out var plainText) &&
                    plainText.ValueKind == JsonValueKind.String)
                {
                    return plainText.GetString();
                }

                if (segment.TryGetProperty("text", out var text) &&
                    text.ValueKind == JsonValueKind.Object &&
                    text.TryGetProperty("content", out var content) &&
                    content.ValueKind == JsonValueKind.String)
                {
                    return content.GetString();
                }

                throw new JsonException("A Notion text segment did not contain readable text.");
            });

        var result = string.Concat(segments);
        return string.IsNullOrEmpty(result) ? null : result;
    }

    private static string? GetNamedValue(
        JsonElement properties,
        NotionSchemaValidationResult schema,
        string canonicalName,
        string expectedType)
    {
        var value = GetValue(properties, schema, canonicalName, expectedType);
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.Value.ValueKind != JsonValueKind.Object ||
            !value.Value.TryGetProperty("name", out var name) ||
            name.ValueKind != JsonValueKind.String)
        {
            throw new JsonException($"The Notion '{expectedType}' value for '{canonicalName}' was invalid.");
        }

        return name.GetString();
    }

    private static IReadOnlyList<string> GetMultiSelect(
        JsonElement properties,
        NotionSchemaValidationResult schema,
        string canonicalName)
    {
        var value = GetValue(properties, schema, canonicalName, "multi_select");
        if (value is null || value.Value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.Value.EnumerateArray()
            .Select(option =>
            {
                if (!option.TryGetProperty("name", out var name) ||
                    name.ValueKind != JsonValueKind.String)
                {
                    throw new JsonException($"A Notion multi-select option for '{canonicalName}' was invalid.");
                }

                return name.GetString()!;
            })
            .ToArray();
    }

    private static Uri? GetUri(
        JsonElement properties,
        NotionSchemaValidationResult schema,
        string canonicalName)
    {
        var value = GetValue(properties, schema, canonicalName, "url");
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.Value.ValueKind != JsonValueKind.String)
        {
            throw new JsonException($"The Notion URL value for '{canonicalName}' was invalid.");
        }

        var raw = value.Value.GetString();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri))
        {
            throw new JsonException($"The Notion URL value for '{canonicalName}' was not an absolute URL.");
        }

        return uri;
    }

    private static string? GetUniqueId(
        JsonElement properties,
        NotionSchemaValidationResult schema,
        string canonicalName)
    {
        var value = GetValue(properties, schema, canonicalName, "unique_id");
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.Value.ValueKind != JsonValueKind.Object ||
            !value.Value.TryGetProperty("number", out var number) ||
            !number.TryGetInt32(out var numericId))
        {
            throw new JsonException($"The Notion unique id value for '{canonicalName}' was invalid.");
        }

        var prefix = value.Value.TryGetProperty("prefix", out var prefixElement) &&
                     prefixElement.ValueKind == JsonValueKind.String
            ? prefixElement.GetString()
            : null;

        return string.IsNullOrWhiteSpace(prefix)
            ? numericId.ToString(CultureInfo.InvariantCulture)
            : $"{prefix}-{numericId.ToString(CultureInfo.InvariantCulture)}";
    }

    private static DateTimeOffset? GetDateTime(
        JsonElement properties,
        NotionSchemaValidationResult schema,
        string canonicalName,
        string expectedType)
    {
        var value = GetValue(properties, schema, canonicalName, expectedType);
        if (value is null || value.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.Value.ValueKind != JsonValueKind.String ||
            !DateTimeOffset.TryParse(
                value.Value.GetString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var timestamp))
        {
            throw new JsonException($"The Notion timestamp value for '{canonicalName}' was invalid.");
        }

        return timestamp;
    }
}
