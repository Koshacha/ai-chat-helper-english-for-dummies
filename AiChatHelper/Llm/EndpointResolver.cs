namespace AiChatHelper.Llm;

/// <summary>
/// Validates and normalizes user-entered API endpoints into absolute, OpenAI-compatible
/// <c>/chat/completions</c> URIs.
/// </summary>
public static class EndpointResolver
{
    private const string EmptyEndpointError = "API endpoint URL is empty.";
    private const string InvalidEndpointError = "API endpoint URL is not a valid http(s) URL.";
    private const string ChatCompletionsPath = "/chat/completions";

    /// <summary>
    /// Tries to resolve <paramref name="endpoint"/> into an absolute http(s) URI that ends with
    /// <c>/chat/completions</c>. Error messages are fixed English strings and never echo the input.
    /// </summary>
    /// <param name="endpoint">The raw endpoint configured by the user.</param>
    /// <param name="uri">The resolved chat completions URI on success; otherwise null.</param>
    /// <param name="error">An English error message on failure; otherwise an empty string.</param>
    /// <returns>True when the endpoint was resolved; otherwise false.</returns>
    public static bool TryResolve(string? endpoint, out Uri? uri, out string error)
    {
        uri = null;

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            error = EmptyEndpointError;
            return false;
        }

        var trimmed = endpoint.Trim();
        var candidate = trimmed.Contains("://", StringComparison.Ordinal) ? trimmed : "https://" + trimmed;

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(parsed.Host))
        {
            error = InvalidEndpointError;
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
            error = InvalidEndpointError;
            return false;
        }

        uri = resolved;
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// Resolves <paramref name="endpoint"/> or throws <see cref="ArgumentException"/> with the
    /// resolver's English error message when it cannot be resolved.
    /// </summary>
    public static Uri Resolve(string? endpoint)
    {
        if (!TryResolve(endpoint, out var uri, out var error) || uri is null)
        {
            throw new ArgumentException(error);
        }

        return uri;
    }
}
