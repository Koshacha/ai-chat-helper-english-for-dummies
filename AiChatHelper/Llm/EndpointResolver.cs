using AiChatHelper.Localization;

namespace AiChatHelper.Llm;

/// <summary>
/// Reason an endpoint could not be resolved. Localization catalogs turn it into UI text.
/// </summary>
public enum EndpointResolutionError
{
    None,
    Empty,
    Invalid,
}

/// <summary>
/// Validates and normalizes user-entered API endpoints into absolute, OpenAI-compatible
/// <c>/chat/completions</c> URIs.
/// </summary>
public static class EndpointResolver
{
    private const string ChatCompletionsPath = "/chat/completions";

    /// <summary>
    /// Tries to resolve <paramref name="endpoint"/> into an absolute http(s) URI that ends with
    /// <c>/chat/completions</c>, returning the default English error text when it fails.
    /// </summary>
    /// <param name="endpoint">The raw endpoint configured by the user.</param>
    /// <param name="uri">The resolved chat completions URI on success; otherwise null.</param>
    /// <param name="error">An English error message on failure; otherwise an empty string.</param>
    /// <returns>True when the endpoint was resolved; otherwise false.</returns>
    public static bool TryResolve(string? endpoint, out Uri? uri, out string error)
    {
        var ok = TryResolveStatus(endpoint, out uri, out var status);
        error = ok
            ? string.Empty
            : GetErrorMessage(status, LocalizationCatalog.For(UiLanguage.English));
        return ok;
    }

    /// <summary>
    /// Tries to resolve <paramref name="endpoint"/> into an absolute http(s) URI that ends with
    /// <c>/chat/completions</c>. Error codes are fixed values and never echo the input.
    /// </summary>
    /// <param name="endpoint">The raw endpoint configured by the user.</param>
    /// <param name="uri">The resolved chat completions URI on success; otherwise null.</param>
    /// <param name="error">The failure reason on failure; otherwise <see cref="EndpointResolutionError.None"/>.</param>
    /// <returns>True when the endpoint was resolved; otherwise false.</returns>
    public static bool TryResolveStatus(string? endpoint, out Uri? uri, out EndpointResolutionError error)
    {
        uri = null;

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            error = EndpointResolutionError.Empty;
            return false;
        }

        var trimmed = endpoint.Trim();
        var candidate = trimmed.Contains("://", StringComparison.Ordinal) ? trimmed : "https://" + trimmed;

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(parsed.Host))
        {
            error = EndpointResolutionError.Invalid;
            return false;
        }

        // The OpenAI preset is stored as https://openai.com for display; requests must go to the API host.
        var isOpenAiHost = string.Equals(parsed.Host, "openai.com", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(parsed.Host, "www.openai.com", StringComparison.OrdinalIgnoreCase);

        var path = parsed.AbsolutePath.TrimEnd('/');
        var isFullEndpoint = path.EndsWith(ChatCompletionsPath, StringComparison.OrdinalIgnoreCase);

        string finalPath;
        if (isFullEndpoint)
        {
            finalPath = path;
        }
        else if (path.Length == 0)
        {
            finalPath = "/v1" + ChatCompletionsPath;
        }
        else
        {
            // Covers both ".../v1" (becomes ".../v1/chat/completions") and any other base path.
            finalPath = path + ChatCompletionsPath;
        }

        var scheme = isOpenAiHost ? Uri.UriSchemeHttps : parsed.Scheme;
        var authority = isOpenAiHost ? "api.openai.com" : parsed.Authority;

        // Query and fragment are only meaningful when the URL already points at /chat/completions;
        // otherwise they are dropped while completing the path.
        var query = isFullEndpoint ? parsed.Query : string.Empty;
        var fragment = isFullEndpoint ? parsed.Fragment : string.Empty;

        var resolvedText = $"{scheme}://{authority}{finalPath}{query}{fragment}";
        if (!Uri.TryCreate(resolvedText, UriKind.Absolute, out var resolved))
        {
            error = EndpointResolutionError.Invalid;
            return false;
        }

        uri = resolved;
        error = EndpointResolutionError.None;
        return true;
    }

    /// <summary>
    /// Maps an endpoint error code to the localized message from <paramref name="texts"/>.
    /// </summary>
    public static string GetErrorMessage(EndpointResolutionError error, ILocalization texts) => error switch
    {
        EndpointResolutionError.Empty => texts.EndpointEmptyError,
        EndpointResolutionError.Invalid => texts.EndpointInvalidError,
        _ => string.Empty,
    };

    /// <summary>
    /// Resolves <paramref name="endpoint"/> or throws <see cref="ArgumentException"/> with a
    /// localized error message when it cannot be resolved.
    /// </summary>
    public static Uri Resolve(string? endpoint, ILocalization? texts = null)
    {
        if (!TryResolveStatus(endpoint, out var uri, out var error) || uri is null)
        {
            texts ??= LocalizationCatalog.For(UiLanguage.English);
            throw new ArgumentException(GetErrorMessage(error, texts));
        }

        return uri;
    }
}
