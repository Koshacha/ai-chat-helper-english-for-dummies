namespace AiChatHelper.Llm;

/// <summary>
/// A selectable API endpoint preset with a friendly label and a suggested default model.
/// </summary>
public sealed record ApiEndpointPreset(string Id, string Label, string Endpoint, string DefaultModel);

/// <summary>
/// Built-in endpoint presets shown in the settings UI, in display order.
/// </summary>
/// <remarks>
/// The OpenAI preset stores <c>https://openai.com</c> as its endpoint; <see cref="EndpointResolver"/>
/// maps that host to <c>https://api.openai.com/v1/chat/completions</c> when a request is sent.
/// </remarks>
public static class ApiEndpointPresets
{
    /// <summary>Identifier of the free-form custom endpoint preset.</summary>
    public const string CustomId = "custom";

    private static readonly ApiEndpointPreset[] OrderedPresets =
    [
        new("openai", "OpenAI", "https://openai.com", "gpt-4o-mini"),
        new("deepseek", "DeepSeek", "https://api.deepseek.com", "deepseek-chat"),
        new("gemini", "Google Gemini", "https://generativelanguage.googleapis.com/v1beta/openai", "gemini-2.5-flash"),
        new("openrouter", "OpenRouter", "https://openrouter.ai/api/v1", "openai/gpt-4o-mini"),
        new(CustomId, "Custom", string.Empty, string.Empty),
    ];

    /// <summary>
    /// All presets in display order, ending with the custom preset.
    /// </summary>
    public static IReadOnlyList<ApiEndpointPreset> All { get; } = Array.AsReadOnly(OrderedPresets);

    /// <summary>
    /// Returns the preset with the given identifier (case-insensitive, surrounding whitespace
    /// ignored), or the custom preset when the identifier is blank or unknown.
    /// </summary>
    public static ApiEndpointPreset FindById(string? id)
    {
        var trimmed = id?.Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            foreach (var preset in OrderedPresets)
            {
                if (string.Equals(preset.Id, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return preset;
                }
            }
        }

        return OrderedPresets[^1];
    }

    /// <summary>
    /// Returns the first non-custom preset whose endpoint matches the given endpoint, ignoring
    /// case, surrounding whitespace and trailing slashes; returns null when nothing matches.
    /// </summary>
    public static ApiEndpointPreset? FindByEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return null;
        }

        var normalized = NormalizeEndpoint(endpoint);
        foreach (var preset in OrderedPresets)
        {
            if (preset.Id == CustomId)
            {
                continue;
            }

            if (string.Equals(NormalizeEndpoint(preset.Endpoint), normalized, StringComparison.OrdinalIgnoreCase))
            {
                return preset;
            }
        }

        return null;
    }

    private static string NormalizeEndpoint(string endpoint) => endpoint.Trim().TrimEnd('/');
}
