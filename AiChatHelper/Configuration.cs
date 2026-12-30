using AiChatHelper.Chat;
using AiChatHelper.Llm;
using AiChatHelper.Localization;
using Dalamud.Configuration;
using Dalamud.Game.Text;

namespace AiChatHelper;

/// <summary>
/// A user-configurable extra translation variant. <see cref="Id"/> is an internal stable JSON key
/// that is generated automatically and never edited by the user; <see cref="Label"/> is the
/// user-visible name and <see cref="Description"/> describes the desired translation type.
/// </summary>
public sealed class TranslationVariant
{
    public string Id { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;
}

public sealed class Configuration : IPluginConfiguration
{
    public const int CurrentVersion = 2;

    public const string DefaultEndpointPreset = "openai";
    public const string DefaultApiEndpoint = "https://openai.com";
    public const string DefaultModelName = "gpt-4o-mini";
    public const float DefaultTemperature = 0.4f;
    public const float MinTemperature = 0f;
    public const float MaxTemperature = 2f;

    public const float DefaultMiniBarFocusedOpacity = 1f;
    public const float DefaultMiniBarUnfocusedOpacity = 1f;
    public const float MinMiniBarOpacity = 0f;
    public const float MaxMiniBarOpacity = 1f;

    /// <summary>Maximum number of extra translation variants (in addition to Natural).</summary>
    public const int MaxExtraVariants = 8;

    /// <summary>Reserved JSON field name for the required main translation.</summary>
    public const string NaturalVariantId = "natural";

    public const string DefaultShortVariantId = "short";
    public const string DefaultShortLabel = "Short";

    public int Version { get; set; } = CurrentVersion;

    /// <summary>Interface language. Defaults to English for existing configurations.</summary>
    public UiLanguage Language { get; set; } = UiLanguage.English;

    /// <summary>
    /// Identifier of the selected endpoint preset. The UI module owns the preset list;
    /// this class only guarantees that the value is never null or blank at runtime.
    /// </summary>
    public string EndpointPreset { get; set; } = DefaultEndpointPreset;

    public string ApiEndpoint { get; set; } = DefaultApiEndpoint;

    public string ApiKey { get; set; } = string.Empty;

    public string ModelName { get; set; } = DefaultModelName;

    public float Temperature { get; set; } = DefaultTemperature;

    public string CharacterFacts { get; set; } = string.Empty;

    public string TranslateSystemPrompt { get; set; } = DefaultPrompts.TranslateSystem;

    public string AskSystemPrompt { get; set; } = DefaultPrompts.AskSystem;

    /// <summary>
    /// Extra translation variants in display/request order. Natural is always included implicitly
    /// and is not stored here. A missing property in an older config keeps the initializer default
    /// ("Short"); an explicit empty list is a deliberate Natural-only choice and stays empty.
    /// </summary>
    public List<TranslationVariant> TranslationVariants { get; set; } = CreateDefaultTranslationVariants();

    public HashSet<XivChatType> EnabledChatTypes { get; set; } = new(ChatChannels.DefaultEnabled);

    /// <summary>Whether the compact quick-translate mini bar is visible on screen.</summary>
    public bool ShowMiniBar { get; set; }

    /// <summary>Collapses the mini bar to just its expand/collapse arrow button.</summary>
    public bool MiniBarCollapsed { get; set; }

    /// <summary>
    /// Automatically collapses the mini bar to its arrow button after a cutscene has been active for
    /// two seconds, and restores it when the cutscene ends. Defaults to off for existing configs.
    /// </summary>
    public bool AutoCollapseMiniBarInCutscene { get; set; }

    /// <summary>Mini bar background opacity (0..1) while the bar is focused.</summary>
    public float MiniBarFocusedOpacity { get; set; } = DefaultMiniBarFocusedOpacity;

    /// <summary>Mini bar background opacity (0..1) while the bar is unfocused.</summary>
    public float MiniBarUnfocusedOpacity { get; set; } = DefaultMiniBarUnfocusedOpacity;

    /// <summary>Prevents the mini bar from being dragged when enabled.</summary>
    public bool LockMiniBarPosition { get; set; }

    /// <summary>Collapses the mini bar result one second after a variant is copied.</summary>
    public bool AutoHideResultAfterCopy { get; set; }

    /// <summary>
    /// Clamps a mini bar opacity to <see cref="MinMiniBarOpacity"/>..<see cref="MaxMiniBarOpacity"/>
    /// and falls back for NaN.
    /// </summary>
    public static float NormalizeMiniBarOpacity(float value, float fallback) =>
        float.IsNaN(value) ? fallback : Math.Clamp(value, MinMiniBarOpacity, MaxMiniBarOpacity);

    public static List<TranslationVariant> CreateDefaultTranslationVariants() =>
        new()
        {
            new TranslationVariant
            {
                Id = DefaultShortVariantId,
                Label = DefaultShortLabel,
                Description = DefaultPrompts.DefaultShortDescription,
            },
        };

    /// <summary>
    /// Returns the effective extra variants that should be sent in prompts and rendered in
    /// results: entries with a non-blank description, in configured order, capped at
    /// <see cref="MaxExtraVariants"/>. Blank-description entries stay editable in settings but are
    /// omitted from requests.
    /// </summary>
    public IReadOnlyList<TranslationVariantSpec> GetEffectiveTranslationVariants()
    {
        var result = new List<TranslationVariantSpec>();
        if (TranslationVariants is null)
        {
            return result;
        }

        foreach (var variant in TranslationVariants)
        {
            if (result.Count >= MaxExtraVariants)
            {
                break;
            }

            if (variant is null || string.IsNullOrWhiteSpace(variant.Description))
            {
                continue;
            }

            var id = variant.Id?.Trim() ?? string.Empty;
            if (id.Length == 0)
            {
                continue;
            }

            result.Add(new TranslationVariantSpec(id, variant.Label ?? string.Empty, variant.Description));
        }

        return result;
    }

    /// <summary>
    /// Generates a new unique variant ID of the form <c>variant1</c>, <c>variant2</c>, ... that is
    /// not reserved by the natural field and does not collide case-insensitively with any existing
    /// ID. <paramref name="number"/> is the numeric suffix used for a default display name.
    /// </summary>
    public static string CreateUniqueVariantId(
        IEnumerable<TranslationVariant?>? existing,
        out int number)
    {
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { NaturalVariantId };
        if (existing is not null)
        {
            foreach (var variant in existing)
            {
                var id = variant?.Id?.Trim();
                if (!string.IsNullOrEmpty(id))
                {
                    usedIds.Add(id);
                }
            }
        }

        return CreateUniqueVariantId(usedIds, out number);
    }

    private static string CreateUniqueVariantId(HashSet<string> usedIds, out int number)
    {
        for (var n = 1; ; n++)
        {
            var candidate = $"variant{n}";
            if (!usedIds.Contains(candidate))
            {
                number = n;
                return candidate;
            }
        }
    }

    /// <summary>
    /// True when <paramref name="id"/> is a valid ASCII identifier and is not the reserved
    /// <c>natural</c> field name (compared case-insensitively).
    /// </summary>
    public static bool IsValidVariantId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        var trimmed = id.Trim();
        if (trimmed.Equals(NaturalVariantId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var first = trimmed[0];
        if (!((first >= 'A' && first <= 'Z') || (first >= 'a' && first <= 'z') || first == '_'))
        {
            return false;
        }

        for (var i = 1; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            if (!((c >= 'A' && c <= 'Z')
                  || (c >= 'a' && c <= 'z')
                  || (c >= '0' && c <= '9')
                  || c == '_'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Runtime null/range guards for values that may come back null or out of range after JSON
    /// deserialization. Intentionally does not overwrite user prompts or the enabled channel set
    /// when they are empty: an empty prompt is a valid runtime fallback and an empty channel set
    /// is a deliberate user choice. Migration of the old built-in translate prompt runs here too.
    /// </summary>
    public void Normalize()
    {
        // Migrate the old built-in translate prompt, which hardcoded the natural/short output
        // format. Truly customized prompts are left verbatim.
        if (string.Equals(
                TranslateSystemPrompt,
                DefaultPrompts.LegacyTranslateSystem,
                StringComparison.Ordinal))
        {
            TranslateSystemPrompt = DefaultPrompts.TranslateSystem;
        }

        Version = CurrentVersion;

        if (!Enum.IsDefined(Language))
        {
            Language = UiLanguage.English;
        }

        if (string.IsNullOrWhiteSpace(EndpointPreset))
        {
            EndpointPreset = DefaultEndpointPreset;
        }
        else
        {
            EndpointPreset = EndpointPreset.Trim();
        }

        ApiEndpoint = string.IsNullOrWhiteSpace(ApiEndpoint)
            ? DefaultApiEndpoint
            : ApiEndpoint.Trim();

        ApiKey = ApiKey?.Trim() ?? string.Empty;

        ModelName = string.IsNullOrWhiteSpace(ModelName)
            ? DefaultModelName
            : ModelName.Trim();

        Temperature = float.IsNaN(Temperature)
            ? DefaultTemperature
            : Math.Clamp(Temperature, MinTemperature, MaxTemperature);

        MiniBarFocusedOpacity = NormalizeMiniBarOpacity(
            MiniBarFocusedOpacity,
            DefaultMiniBarFocusedOpacity);
        MiniBarUnfocusedOpacity = NormalizeMiniBarOpacity(
            MiniBarUnfocusedOpacity,
            DefaultMiniBarUnfocusedOpacity);

        CharacterFacts = CharacterFacts?.Trim() ?? string.Empty;

        // Empty prompts are left as-is on purpose; only null is replaced with the default.
        TranslateSystemPrompt ??= DefaultPrompts.TranslateSystem;
        AskSystemPrompt ??= DefaultPrompts.AskSystem;

        NormalizeTranslationVariants();

        // An empty set is a valid user choice, so only null falls back to defaults.
        EnabledChatTypes ??= new HashSet<XivChatType>(ChatChannels.DefaultEnabled);
    }

    private void NormalizeTranslationVariants()
    {
        if (TranslationVariants is null)
        {
            TranslationVariants = CreateDefaultTranslationVariants();
            return;
        }

        // Keep at most the cap and drop null entries, preserving the order of the remaining ones.
        var entries = new List<TranslationVariant>();
        foreach (var variant in TranslationVariants)
        {
            if (variant is null)
            {
                continue;
            }

            if (entries.Count >= MaxExtraVariants)
            {
                break;
            }

            variant.Label ??= string.Empty;
            variant.Description ??= string.Empty;
            entries.Add(variant);
        }

        // First pass: preserve valid, unique IDs in their original order (first occurrence wins).
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { NaturalVariantId };
        var needsNewId = new bool[entries.Count];
        for (var i = 0; i < entries.Count; i++)
        {
            var candidate = entries[i].Id?.Trim();
            if (IsValidVariantId(candidate) && usedIds.Add(candidate!))
            {
                entries[i].Id = candidate!;
            }
            else
            {
                needsNewId[i] = true;
            }
        }

        // Second pass: assign fresh IDs to null/blank/invalid/duplicate/reserved entries, avoiding
        // every ID preserved in the first pass.
        for (var i = 0; i < entries.Count; i++)
        {
            if (!needsNewId[i])
            {
                continue;
            }

            var newId = CreateUniqueVariantId(usedIds, out _);
            entries[i].Id = newId;
            usedIds.Add(newId);
        }

        TranslationVariants = entries;
    }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
