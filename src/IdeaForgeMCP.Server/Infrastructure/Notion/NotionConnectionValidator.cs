using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace IdeaForgeMCP.Server.Infrastructure.Notion;

public sealed class NotionConnectionValidator(
    HttpClient httpClient,
    IOptions<NotionOptions> options,
    ILogger<NotionConnectionValidator> logger) : INotionConnectionValidator
{
    public async Task<NotionConnectionResult> ValidateAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(settings.ApiKey) ||
            string.IsNullOrWhiteSpace(settings.DatabaseId))
        {
            return new NotionConnectionResult(
                false,
                "Notion is not configured. Set Notion__ApiKey and Notion__DatabaseId.");
        }

        using var request = CreateRequest(
            HttpMethod.Get,
            $"databases/{Uri.EscapeDataString(settings.DatabaseId)}",
            settings);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return new NotionConnectionResult(
                    false,
                    "Notion rejected the integration token. Check the configured credential.");
            }

            if (response.StatusCode == HttpStatusCode.Forbidden ||
                response.StatusCode == HttpStatusCode.NotFound)
            {
                return new NotionConnectionResult(
                    false,
                    "The integration cannot access this database. Check the database ID and share the database with the integration.");
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Notion database validation returned HTTP {StatusCode}.",
                    (int)response.StatusCode);

                return new NotionConnectionResult(
                    false,
                    $"Notion database validation failed with HTTP {(int)response.StatusCode}.");
            }

            await using var databaseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var database = await JsonDocument.ParseAsync(
                databaseStream,
                cancellationToken: cancellationToken);

            if (!database.RootElement.TryGetProperty("data_sources", out var dataSources) ||
                dataSources.ValueKind != JsonValueKind.Array ||
                dataSources.GetArrayLength() == 0)
            {
                return new NotionConnectionResult(
                    false,
                    "The accessible database did not return a data source. Check the Notion API version and database configuration.");
            }

            var configuredDataSourceId = settings.DataSourceId;
            var dataSource = dataSources.EnumerateArray()
                .FirstOrDefault(source =>
                    source.TryGetProperty("id", out var id) &&
                    (string.IsNullOrWhiteSpace(configuredDataSourceId) ||
                     string.Equals(id.GetString(), configuredDataSourceId, StringComparison.OrdinalIgnoreCase)));

            if (dataSource.ValueKind == JsonValueKind.Undefined ||
                !dataSource.TryGetProperty("id", out var dataSourceIdElement))
            {
                return new NotionConnectionResult(
                    false,
                    "The configured data source was not found in the database. Check Notion__DataSourceId.");
            }

            var dataSourceId = dataSourceIdElement.GetString();
            if (string.IsNullOrWhiteSpace(dataSourceId))
            {
                return new NotionConnectionResult(false, "Notion returned an invalid data source identifier.");
            }

            using var schemaRequest = CreateRequest(
                HttpMethod.Get,
                $"data_sources/{Uri.EscapeDataString(dataSourceId)}",
                settings);

            using var schemaResponse = await httpClient.SendAsync(schemaRequest, cancellationToken);

            if (!schemaResponse.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Notion data source schema validation returned HTTP {StatusCode}.",
                    (int)schemaResponse.StatusCode);

                return new NotionConnectionResult(
                    false,
                    $"The database is accessible, but its data source schema could not be read (HTTP {(int)schemaResponse.StatusCode}).");
            }

            await using var schemaStream = await schemaResponse.Content.ReadAsStreamAsync(cancellationToken);
            using var schemaDocument = await JsonDocument.ParseAsync(
                schemaStream,
                cancellationToken: cancellationToken);

            var schema = NotionDatabaseSchema.Parse(schemaDocument.RootElement);
            var validation = NotionIdeaSchemaMapper.Validate(schema);
            var message = validation.IsCompatible
                ? "Connected to the configured Notion database. The live schema is compatible with the IdeaForge canonical model."
                : "Connected to the configured Notion database, but its schema is incompatible. Write operations are disabled until the reported mismatches are resolved.";

            return new NotionConnectionResult(
                true,
                message,
                dataSourceId,
                schema.Properties.Count,
                validation.IsCompatible,
                validation.Errors,
                validation.MissingOptionalProperties);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Notion connection validation timed out.");
            return new NotionConnectionResult(false, "The Notion connection timed out. Try again.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(
                "Notion connection validation failed due to an HTTP transport error: {Message}",
                exception.Message);

            return new NotionConnectionResult(
                false,
                "Could not reach the Notion API. Check network connectivity and try again.");
        }
        catch (JsonException)
        {
            logger.LogWarning("Notion returned an invalid schema response during connection validation.");
            return new NotionConnectionResult(
                false,
                "Notion returned an unexpected response. Check the configured API version and database schema.");
        }
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string relativeUri,
        NotionOptions settings)
    {
        var request = new HttpRequestMessage(method, relativeUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        request.Headers.Add("Notion-Version", settings.ApiVersion);
        return request;
    }
}
