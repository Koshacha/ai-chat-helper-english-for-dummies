using AiChatHelper.Chat;
using AiChatHelper.Llm;
using AiChatHelper.Localization;
using Dalamud.Configuration;
using Dalamud.Game.Text;

namespace AiChatHelper;

public sealed class Configuration : IPluginConfiguration
{
    public const int CurrentVersion = 1;

    public const string DefaultEndpointPreset = "openai";
    public const string DefaultApiEndpoint = "https://openai.com";
    public const string DefaultModelName = "gpt-4o-mini";
    public const float DefaultTemperature = 0.4f;
    public const float MinTemperature = 0f;
    public const float MaxTemperature = 2f;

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

    public HashSet<XivChatType> EnabledChatTypes { get; set; } = new(ChatChannels.DefaultEnabled);

    /// <summary>Whether the compact quick-translate mini bar is visible on screen.</summary>
    public bool ShowMiniBar { get; set; }

    /// <summary>Collapses the mini bar to just its expand/collapse arrow button.</summary>
    public bool MiniBarCollapsed { get; set; }

    /// <summary>Prevents the mini bar from being dragged when enabled.</summary>
    public bool LockMiniBarPosition { get; set; }

    /// <summary>Collapses the mini bar result one second after a variant is copied.</summary>
    public bool AutoHideResultAfterCopy { get; set; }

    /// <summary>
    /// Runtime null/range guards for values that may come back null or out of range after JSON
    /// deserialization. Intentionally does not overwrite user prompts or the enabled channel set
    /// when they are empty: an empty prompt is a valid runtime fallback and an empty channel set
    /// is a deliberate user choice.
    /// </summary>
    public void Normalize()
    {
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

        CharacterFacts = CharacterFacts?.Trim() ?? string.Empty;

        // Empty prompts are left as-is on purpose; only null is replaced with the default.
        TranslateSystemPrompt ??= DefaultPrompts.TranslateSystem;
        AskSystemPrompt ??= DefaultPrompts.AskSystem;

        // An empty set is a valid user choice, so only null falls back to defaults.
        EnabledChatTypes ??= new HashSet<XivChatType>(ChatChannels.DefaultEnabled);
    }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
