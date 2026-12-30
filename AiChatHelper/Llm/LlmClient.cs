using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AiChatHelper.Localization;

namespace AiChatHelper.Llm;

/// <summary>
/// Minimal stateless OpenAI-compatible chat completions client: every call is a separate HTTP
/// POST with no streaming, no conversation history and no response-format constraints.
/// </summary>
public sealed class LlmClient : IDisposable
{
    private const int MaxErrorDetailLength = 300;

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
    /// Sends a single chat completions request using the default English error catalog.
    /// </summary>
    public Task<AssistantResult> SendAsync(LlmRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(request, LocalizationCatalog.For(UiLanguage.English), cancellationToken);

    /// <summary>
    /// Sends a single chat completions request and maps the outcome to an <see cref="AssistantResult"/>.
    /// Validation and network failures are returned as error results using <paramref name="texts"/>;
    /// caller cancellation is rethrown.
    /// </summary>
    public async Task<AssistantResult> SendAsync(
        LlmRequest request,
        ILocalization texts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(texts);

        var mode = request.Mode;

        var apiKey = request.ApiKey?.Trim() ?? string.Empty;
        if (apiKey.Length == 0)
        {
            return AssistantResult.Failure(mode, texts.ApiKeyNotConfigured);
        }

        var model = request.Model?.Trim() ?? string.Empty;
        if (model.Length == 0)
        {
            return AssistantResult.Failure(mode, texts.ModelNameNotConfigured);
        }

        var userInput = request.UserInput?.Trim() ?? string.Empty;
        if (userInput.Length == 0)
        {
            return AssistantResult.Failure(mode, texts.EnterMessageFirst);
        }

        if (!EndpointResolver.TryResolveStatus(request.Endpoint, out var endpointUri, out var endpointError) || endpointUri is null)
        {
            return AssistantResult.Failure(mode, EndpointResolver.GetErrorMessage(endpointError, texts));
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
                return AssistantResult.Failure(mode, BuildHttpError((int)response.StatusCode, responseBody, apiKey, texts));
            }

            using var document = JsonDocument.Parse(responseBody);
            var content = ExtractContent(document.RootElement);
            if (string.IsNullOrWhiteSpace(content))
            {
                return AssistantResult.Failure(mode, texts.EmptyModelResponse);
            }

            if (mode == AssistantMode.Ask)
            {
                return AssistantResult.Answer(content.Trim());
            }

            var variantSpecs = request.TranslationVariants ?? Array.Empty<TranslationVariantSpec>();
            var extraIds = variantSpecs
                .Where(variant => !string.IsNullOrWhiteSpace(variant.Id))
                .Select(variant => variant.Id)
                .ToList();

            var parsed = ResponseParser.ParseTranslation(content, extraIds);
            if (parsed.IsFallback && parsed.Natural is null)
            {
                return AssistantResult.Failure(mode, texts.EmptyModelResponse);
            }

            var variants = new List<TranslationVariantResult>
            {
                new(Configuration.NaturalVariantId, texts.NaturalLabel, parsed.Natural),
            };

            if (!parsed.IsFallback)
            {
                foreach (var spec in variantSpecs)
                {
                    string? text = null;
                    if (!string.IsNullOrWhiteSpace(spec.Id))
                    {
                        parsed.ExtraVariants.TryGetValue(spec.Id, out text);
                    }

                    variants.Add(new TranslationVariantResult(
                        spec.Id,
                        spec.Label ?? string.Empty,
                        text));
                }
            }

            return AssistantResult.Translation(variants, parsed.IsFallback);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return AssistantResult.Failure(mode, texts.RequestTimedOut);
        }
        catch (HttpRequestException ex)
        {
            return AssistantResult.Failure(mode, texts.NetworkError(RedactSecret(ex.Message, apiKey, texts)));
        }
        catch (JsonException)
        {
            return AssistantResult.Failure(mode, texts.InvalidJsonResponse);
        }
        catch (Exception ex)
        {
            return AssistantResult.Failure(mode, texts.RequestFailed(RedactSecret(ex.Message, apiKey, texts)));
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
    /// Builds a localized HTTP failure message from a non-2xx body, preferring JSON
    /// <c>error.message</c>, then <c>message</c>, then <c>detail</c>, then raw text. The API detail
    /// itself is kept verbatim.
    /// </summary>
    private static string BuildHttpError(int statusCode, string responseBody, string apiKey, ILocalization texts)
    {
        var detail = ExtractErrorDetail(responseBody);
        detail = RedactSecret(detail, apiKey, texts);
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

        return texts.ApiRequestFailed(statusCode, detail);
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

    private static string RedactSecret(string? value, string secret, ILocalization texts)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return secret.Length > 0
            ? value.Replace(secret, texts.RedactedMarker, StringComparison.Ordinal)
            : value;
    }
}
