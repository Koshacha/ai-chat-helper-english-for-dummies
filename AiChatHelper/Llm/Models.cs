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
/// Immutable snapshot of a configured extra translation variant. Requests and the prompt builder
/// carry the snapshot captured when the request was created, so later settings edits cannot
/// change the definitions or labels of an in-flight request.
/// </summary>
public sealed record TranslationVariantSpec(string Id, string Label, string Description);

/// <summary>
/// One rendered translation variant in an <see cref="AssistantResult"/>. The natural variant is
/// always first, followed by the configured extra variants in configured order.
/// </summary>
public sealed record TranslationVariantResult(string Id, string Label, string? Text);

/// <summary>
/// A single, self-contained LLM request. Every request carries its own system prompt, context and
/// translation variant snapshot.
/// </summary>
public sealed record LlmRequest(
    AssistantMode Mode,
    string Endpoint,
    string ApiKey,
    string Model,
    float Temperature,
    string SystemPrompt,
    string UserInput,
    IReadOnlyList<TranslationVariantSpec> TranslationVariants);

/// <summary>
/// Outcome of an LLM request. Errors use <see cref="Error"/>; Translate results carry an ordered
/// list of variants; Ask results use <see cref="Text"/>.
/// </summary>
public sealed record AssistantResult
{
    public required AssistantMode Mode { get; init; }

    /// <summary>
    /// Ordered translation variants for Translate results: the natural translation first, then the
    /// configured extra variants in configured order. For a fallback result, only the natural entry
    /// is present and carries the cleaned raw model output.
    /// </summary>
    public IReadOnlyList<TranslationVariantResult> Variants { get; init; } =
        Array.Empty<TranslationVariantResult>();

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

    public static AssistantResult Translation(
        IReadOnlyList<TranslationVariantResult> variants,
        bool isFallback) =>
        new()
        {
            Mode = AssistantMode.Translate,
            Variants = variants,
            IsFallback = isFallback,
        };

    public static AssistantResult Answer(string text) =>
        new() { Mode = AssistantMode.Ask, Text = text };
}

/// <summary>
/// Result of parsing raw model content into translation variants. <see cref="ExtraVariants"/> is
/// keyed by the requested variant IDs (case-insensitively matched) and contains null for variants
/// that were missing or blank in the model output.
/// </summary>
public sealed record ParsedTranslation(
    string? Natural,
    IReadOnlyDictionary<string, string?> ExtraVariants,
    bool IsFallback);
