using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AiChatHelper.Llm;

/// <summary>
/// Minimal stateless OpenAI-compatible chat completions client: every call is a separate HTTP
/// POST with no streaming, no conversation history and no response-format constraints.
/// </summary>
public sealed class LlmClient : IDisposable
{
    private const int MaxErrorDetailLength = 300;
    private const string RedactedMarker = "[redacted]";

    private static readonly Regex WhitespaceRun = new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly HttpClient httpClient;
    private readonly bool ownsHttpClient;
    private bool disposed;

    /// <summary>
    /// Creates a new client. When <paramref name="httpClient"/> is null the client creates (and
    /// owns) its own <see cref="HttpClient"/> with a 60 second timeout; when an instance is
    /// injected, the caller keeps ownership and <see cref="Dispose"/> leaves it untouched.
    /// </summary>
    public LlmClient(HttpClient? httpClient = null)
    {
        if (httpClient is null)
        {
            this.httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            ownsHttpClient = true;
        }
        else
        {
            this.httpClient = httpClient;
            ownsHttpClient = false;
        }
    }

    /// <summary>
    /// Sends a single chat completions request and maps the outcome to an <see cref="AssistantResult"/>.
    /// Validation and network failures are returned as error results; caller cancellation is rethrown.
    /// </summary>
    public async Task<AssistantResult> SendAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var mode = request.Mode;

        var apiKey = request.ApiKey?.Trim() ?? string.Empty;
        if (apiKey.Length == 0)
        {
            return AssistantResult.Failure(mode, "API key is not configured. Open Settings and enter one.");
        }

        var model = request.Model?.Trim() ?? string.Empty;
        if (model.Length == 0)
        {
            return AssistantResult.Failure(mode, "Model name is not configured. Open Settings and enter one.");
        }

        var userInput = request.UserInput?.Trim() ?? string.Empty;
        if (userInput.Length == 0)
        {
            return AssistantResult.Failure(mode, "Enter a message first.");
        }

        if (!EndpointResolver.TryResolve(request.Endpoint, out var endpointUri, out var endpointError) || endpointUri is null)
        {
            return AssistantResult.Failure(mode, endpointError);
        }

        var systemPrompt = request.SystemPrompt ?? string.Empty;

        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                model,
                temperature = request.Temperature,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userInput },
                },
            });

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpointUri);
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            httpRequest.Headers.UserAgent.Add(new ProductInfoHeaderValue("AiChatHelper", "0.1.0"));
            httpRequest.Content = new StringContent(payload, Encoding.UTF8);
            httpRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using var response = await httpClient
                .SendAsync(httpRequest, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);
            var responseBody = await response.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return AssistantResult.Failure(mode, BuildHttpError((int)response.StatusCode, responseBody, apiKey));
            }

            using var document = JsonDocument.Parse(responseBody);
            var content = ExtractContent(document.RootElement);
            if (string.IsNullOrWhiteSpace(content))
            {
                return AssistantResult.Failure(mode, "The model returned an empty response.");
            }

            if (mode == AssistantMode.Ask)
            {
                return AssistantResult.Answer(content.Trim());
            }

            var parsed = ResponseParser.ParseTranslation(content);
            if (parsed.IsFallback && parsed.Natural is null)
            {
                return AssistantResult.Failure(mode, "The model returned an empty response.");
            }

            return AssistantResult.Translation(parsed.Natural, parsed.Short, parsed.IsFallback);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return AssistantResult.Failure(mode, "The request timed out. Check your connection and try again.");
        }
        catch (HttpRequestException ex)
        {
            return AssistantResult.Failure(mode, $"Network error: {RedactSecret(ex.Message, apiKey)}");
        }
        catch (JsonException)
        {
            return AssistantResult.Failure(mode, "The API returned an invalid JSON response.");
        }
        catch (Exception ex)
        {
            return AssistantResult.Failure(mode, $"Request failed: {RedactSecret(ex.Message, apiKey)}");
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (ownsHttpClient)
        {
            httpClient.Dispose();
        }
    }

    /// <summary>
    /// Reads <c>choices[0].message.content</c>. Content may be a plain string or an array of
    /// content parts; arrays contribute string items and object <c>.text</c> string values.
    /// </summary>
    private static string? ExtractContent(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("choices", out var choices) ||
            choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0)
        {
            return null;
        }

        var firstChoice = choices[0];
        if (firstChoice.ValueKind != JsonValueKind.Object ||
            !firstChoice.TryGetProperty("message", out var message) ||
            message.ValueKind != JsonValueKind.Object ||
            !message.TryGetProperty("content", out var content))
        {
            return null;
        }

        switch (content.ValueKind)
        {
            case JsonValueKind.String:
                return content.GetString();

            case JsonValueKind.Array:
                var builder = new StringBuilder();
                foreach (var part in content.EnumerateArray())
                {
                    if (part.ValueKind == JsonValueKind.String)
                    {
                        builder.Append(part.GetString());
                    }
                    else if (part.ValueKind == JsonValueKind.Object &&
                             part.TryGetProperty("text", out var text) &&
                             text.ValueKind == JsonValueKind.String)
                    {
                        builder.Append(text.GetString());
                    }
                }

                return builder.ToString();

            default:
                return null;
        }
    }

    /// <summary>
    /// Builds <c>API request failed (&lt;status&gt;): &lt;detail&gt;</c> from a non-2xx body,
    /// preferring JSON <c>error.message</c>, then <c>message</c>, then <c>detail</c>, then raw text.
    /// </summary>
    private static string BuildHttpError(int statusCode, string responseBody, string apiKey)
    {
        var detail = ExtractErrorDetail(responseBody);
        detail = RedactSecret(detail, apiKey);
        detail = WhitespaceRun.Replace(detail, " ").Trim();

        if (detail.Length > MaxErrorDetailLength)
        {
            var cut = MaxErrorDetailLength - 3;
            if (cut > 0 && char.IsHighSurrogate(detail[cut - 1]))
            {
                cut--;
            }

            detail = detail[..cut] + "...";
        }

        return detail.Length == 0
            ? $"API request failed (HTTP {statusCode})."
            : $"API request failed ({statusCode}): {detail}";
    }

    private static string ExtractErrorDetail(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("error", out var error) &&
                    error.ValueKind == JsonValueKind.Object &&
                    TryGetNonBlankString(error, "message", out var errorMessage))
                {
                    return errorMessage;
                }

                if (TryGetNonBlankString(root, "message", out var message))
                {
                    return message;
                }

                if (TryGetNonBlankString(root, "detail", out var detail))
                {
                    return detail;
                }
            }
        }
        catch (JsonException)
        {
            // Not JSON; fall back to the raw body below.
        }

        return body;
    }

    private static bool TryGetNonBlankString(JsonElement parent, string propertyName, out string value)
    {
        if (parent.TryGetProperty(propertyName, out var element) &&
            element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (!string.IsNullOrWhiteSpace(text))
            {
                value = text;
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    private static string RedactSecret(string? value, string secret)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return secret.Length > 0
            ? value.Replace(secret, RedactedMarker, StringComparison.Ordinal)
            : value;
    }
}
