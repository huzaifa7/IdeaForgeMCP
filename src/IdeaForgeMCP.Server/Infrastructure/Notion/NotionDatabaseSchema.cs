using System.Text.Json;

namespace IdeaForgeMCP.Server.Infrastructure.Notion;

public sealed record NotionPropertyDefinition(
    string Name,
    string Type,
    IReadOnlyList<string> Options);

public sealed class NotionDatabaseSchema
{
    private NotionDatabaseSchema(IReadOnlyDictionary<string, NotionPropertyDefinition> properties)
    {
        Properties = properties;
    }

    public IReadOnlyDictionary<string, NotionPropertyDefinition> Properties { get; }

    public static NotionDatabaseSchema Parse(JsonElement root)
    {
        if (!root.TryGetProperty("properties", out var propertiesElement) ||
            propertiesElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The Notion data source response did not contain a properties object.");
        }

        var properties = new Dictionary<string, NotionPropertyDefinition>(StringComparer.Ordinal);
        foreach (var property in propertiesElement.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object ||
                !property.Value.TryGetProperty("type", out var typeElement) ||
                typeElement.ValueKind != JsonValueKind.String)
            {
                throw new JsonException($"Notion property '{property.Name}' did not contain a valid type.");
            }

            var type = typeElement.GetString()!;
            var options = ReadOptions(property.Value, type);
            properties.Add(property.Name, new NotionPropertyDefinition(property.Name, type, options));
        }

        return new NotionDatabaseSchema(properties);
    }

    private static IReadOnlyList<string> ReadOptions(JsonElement property, string type)
    {
        if (!property.TryGetProperty(type, out var configuration) ||
            configuration.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        if (configuration.TryGetProperty("options", out var optionsElement) &&
            optionsElement.ValueKind == JsonValueKind.Array)
        {
            return optionsElement.EnumerateArray()
                .Where(option => option.TryGetProperty("name", out _))
                .Select(option => option.GetProperty("name").GetString())
                .Where(name => name is not null)
                .Select(name => name!)
                .ToArray();
        }

        if (type == "status" &&
            configuration.TryGetProperty("groups", out var groups) &&
            groups.ValueKind == JsonValueKind.Object)
        {
            return groups.EnumerateObject()
                .Where(group => group.Value.ValueKind == JsonValueKind.Array)
                .SelectMany(group => group.Value.EnumerateArray())
                .Where(option => option.TryGetProperty("name", out _))
                .Select(option => option.GetProperty("name").GetString())
                .Where(name => name is not null)
                .Select(name => name!)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }

        return [];
    }
}
