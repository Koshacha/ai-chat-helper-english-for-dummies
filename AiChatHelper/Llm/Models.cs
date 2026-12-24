using System.Text.Json.Serialization;

namespace AiChatHelper.Llm;

/// <summary>
/// Which kind of assistant task a request or result belongs to.
/// </summary>
public enum AssistantMode
{
    Translate,
    Ask,
}

/// <summary>
/// A single, self-contained LLM request. Every request carries its own system prompt and context.
/// </summary>
public sealed record LlmRequest(
    AssistantMode Mode,
    string Endpoint,
    string ApiKey,
    string Model,
    float Temperature,
    string SystemPrompt,
    string UserInput);

/// <summary>
/// Outcome of an LLM request. Errors use <see cref="Error"/>; Translate results use
/// <see cref="Natural"/>/<see cref="Short"/>; Ask results use <see cref="Text"/>.
/// </summary>
public sealed record AssistantResult
{
    public required AssistantMode Mode { get; init; }

    /// <summary>Main translation variant (Translate success or fallback).</summary>
    public string? Natural { get; init; }

    /// <summary>Short translation variant (Translate success only).</summary>
    public string? Short { get; init; }

    /// <summary>Answer text (Ask success only).</summary>
    public string? Text { get; init; }

    /// <summary>English error message, or null on success.</summary>
    public string? Error { get; init; }

    /// <summary>True when a Translate result fell back to unparsed raw model output.</summary>
    public bool IsFallback { get; init; }

    [JsonIgnore]
    public bool IsError => !string.IsNullOrEmpty(Error);

    public static AssistantResult Failure(AssistantMode mode, string error) =>
        new() { Mode = mode, Error = error };

    public static AssistantResult Translation(string? natural, string? @short, bool isFallback) =>
        new()
        {
            Mode = AssistantMode.Translate,
            Natural = natural,
            Short = @short,
            IsFallback = isFallback,
        };

    public static AssistantResult Answer(string text) =>
        new() { Mode = AssistantMode.Ask, Text = text };
}

/// <summary>
/// Result of parsing raw model content into translation variants.
/// </summary>
public sealed record ParsedTranslation(string? Natural, string? Short, bool IsFallback);
