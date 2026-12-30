namespace AiChatHelper.Localization;

/// <summary>
/// English UI catalog. Keeps the original plugin wording.
/// </summary>
public sealed class EnglishLocalization : ILocalization
{
    public static EnglishLocalization Instance { get; } = new();

    private EnglishLocalization()
    {
    }

    public string MainWindowTitle => "AI Chat Helper";

    public string ConfigWindowTitle => "AI Chat Helper Settings";

    public string MiniBarWindowTitle => "AI Chat Helper Mini Bar";

    public string CommandMainHelp =>
        "Toggle the AI Chat Helper window. Use '/tr bar' to toggle the quick-translate mini bar.";

    public string CommandMiniHelp => "Toggle the compact quick-translate mini bar.";

    public string CommandConfigHelp => "Toggle the AI Chat Helper settings window.";

    public string ContextStatus(int count, int capacity) => $"Context: {count}/{capacity}";

    public string ClearContext => "Clear Context";

    public string MiniBarButton => "Mini Bar";

    public string MiniBarTooltip => "Toggle the quick-translate mini bar (/trmini)";

    public string SettingsButton => "Settings";

    public string NoMessagesYet => "No messages yet.";

    public string EmptyHistoryDescription =>
        "Translate gives you Natural plus any extra English variants you configure to copy into chat. " +
        "Ask answers questions about your recent chat context.";

    public string EmptyHistoryFooter =>
        "Nothing is sent to chat automatically. You copy the variant you like and paste it yourself.";

    public string TranslateTag => "[Translate]";

    public string AskTag => "[Ask]";

    public string Thinking => "Thinking...";

    public string NoResponse => "No response.";

    public string ErrorLabel => "Error";

    public string UnknownError => "Unknown error.";

    public string RawResponseJsonFallback => "Raw response (JSON fallback)";

    public string NaturalLabel => "Natural";

    public string VariantFallbackLabel => "Variant";

    public string EmptyResponseLabel => "(empty response)";

    public string IgnoreChatContext => "Ignore chat context";

    public string EnterToSend => "Enter to send";

    public string TranslateButton => "Translate";

    public string AskButton => "Ask";

    public string CopyButton => "Copy";

    public string CopiedButton => "Copied!";

    public string TranslateInputHint => "Type message to translate...";

    public string AskInputHint => "Ask a question about the chat...";

    public string RequestCancelled => "Request cancelled.";

    public string RequestFailed(string detail) => $"Request failed: {detail}";

    public string MiniBarInputHint => "Quick translate...";

    public string MiniBarTranslateTooltip => "Translate (Enter)";

    public string MiniBarTranslatingTooltip => "Translating...";

    public string MiniBarCopyTooltip => "Copy";

    public string MiniBarCopiedTooltip => "Copied!";

    public string MiniBarClearResultTooltip => "Clear result";

    public string MiniBarCollapseTooltip => "Collapse";

    public string MiniBarExpandTooltip => "Expand";

    public string MiniBarRawResponseLabel => "Raw response";

    public string SettingsSavedNote =>
        "Settings are saved automatically. The API key is stored locally in plain text.";

    public string LanguageSection => "Language";

    public string InterfaceLanguageLabel => "Interface language";

    public string LanguageChangeHint => "Changes apply immediately.";

    public string EnglishLanguageName => "English";

    public string RussianLanguageName => "Русский";

    public string EnglishFlagTooltip => "English — switch interface language to English";

    public string RussianFlagTooltip => "Russian — switch interface language to Russian";

    public string ApiSettingsSection => "API Settings";

    public string ApiPresetLabel => "API Preset";

    public string CustomPresetLabel => "Custom";

    public string ApiPresetHint =>
        "Presets fill the endpoint and default model. Both fields remain editable.";

    public string ApiEndpointUrlLabel => "API Endpoint URL";

    public string RequestsGoTo(string uri) => $"Requests go to: {uri}";

    public string EndpointEmptyError => "API endpoint URL is empty.";

    public string EndpointInvalidError => "API endpoint URL is not a valid http(s) URL.";

    public string ApiKeyLabel => "API Key";

    public string ModelNameLabel => "Model Name";

    public string TemperatureLabel => "Temperature";

    public string TemperatureHint =>
        "Higher values make replies more varied; lower values make them more consistent.";

    public string CharacterFactsSection => "Character Facts";

    public string CharacterFactsDescription =>
        "These static facts about your character (name, race, gender, tone, job, and so on) are sent with every " +
        "request in both modes, so the model knows who you are and how your character speaks.";

    public string CharacterFactsExampleHint =>
        "Example: Name: Y'shtola, Race: Miqo'te, Gender: Female, Tone: polite but sarcastic, Main job: White Mage";

    public string PromptsSection => "Prompts";

    public string PromptsHint => "Leave a prompt empty to fall back to the built-in default.";

    public string TranslateSystemPromptLabel => "Translate System Prompt";

    public string AskSystemPromptLabel => "Ask System Prompt";

    public string ResetToDefaultButton => "Reset to Default";

    public string TranslationVariantsSection => "Translation Variants";

    public string TranslationVariantsDescription =>
        "Natural is always included as the main translation. Each extra variant has a name shown in the " +
        "results and a description of the desired translation type; all non-empty descriptions are " +
        "appended to the translation system prompt's Output Format section.";

    public string TranslationVariantsLimitHint(int max) => $"You can add up to {max} extra variants.";

    public string VariantNameLabel => "Name";

    public string VariantDescriptionLabel => "Description";

    public string AddVariantButton => "Add Variant";

    public string RemoveVariantButton => "Remove";

    public string VariantDefaultName(int number) => $"Variant {number}";

    public string MiniBarSection => "Mini Bar";

    public string MiniBarDescription =>
        "A compact floating quick-translate bar that stays on screen while you play. " +
        "Toggle it with /trmini, /tr bar, or the Mini Bar button in the main window.";

    public string ShowMiniBarLabel => "Show Mini Bar";

    public string LockMiniBarPositionLabel => "Lock Mini Bar position";

    public string AutoHideResultAfterCopyLabel => "Auto-hide result after Copy";

    public string AutoCollapseMiniBarInCutsceneLabel => "Auto-collapse Mini Bar during cutscenes";

    public string AutoCollapseMiniBarInCutsceneHint =>
        "After a cutscene has been running for about 2 seconds, the Mini Bar collapses to its arrow " +
        "button and expands again when the cutscene ends. Clicking the arrow during a cutscene overrides " +
        "this for that cutscene.";

    public string MiniBarFocusedOpacityLabel => "Background opacity (focused)";

    public string MiniBarUnfocusedOpacityLabel => "Background opacity (unfocused)";

    public string MiniBarOpacityHint =>
        "Controls only the Mini Bar background opacity: 100% is fully opaque and 0% is fully transparent. " +
        "Text, input, icons and buttons stay fully opaque. The focused value applies while the bar is active, " +
        "the unfocused value otherwise.";

    public string MiniBarDragHint =>
        "Drag the mini bar by any empty area to move it. Its position is saved automatically.";

    public string ChatChannelsSection => "Chat Channels";

    public string ChatChannelsDescription =>
        "Only checked channels are added to the 20-message context buffer. Changes apply to new messages; " +
        "use Clear Context in the main window to remove old ones.";

    public string ChannelSay => "Say";

    public string ChannelParty => "Party";

    public string ChannelAlliance => "Alliance";

    public string ChannelFreeCompany => "Free Company";

    public string ChannelTellIncoming => "Tell (incoming)";

    public string ChannelTellOutgoing => "Tell (outgoing)";

    public string ChannelShout => "Shout";

    public string ChannelYell => "Yell";

    public string ChannelCrossParty => "Cross-world Party";

    public string ChannelLinkshell1 => "Linkshell 1";

    public string ChannelLinkshell2 => "Linkshell 2";

    public string ChannelLinkshell3 => "Linkshell 3";

    public string ChannelLinkshell4 => "Linkshell 4";

    public string ChannelLinkshell5 => "Linkshell 5";

    public string ChannelLinkshell6 => "Linkshell 6";

    public string ChannelLinkshell7 => "Linkshell 7";

    public string ChannelLinkshell8 => "Linkshell 8";

    public string ChannelCrossWorldLinkshell1 => "Cross-world Linkshell 1";

    public string ChannelCrossWorldLinkshell2 => "Cross-world Linkshell 2";

    public string ChannelCrossWorldLinkshell3 => "Cross-world Linkshell 3";

    public string ChannelCrossWorldLinkshell4 => "Cross-world Linkshell 4";

    public string ChannelCrossWorldLinkshell5 => "Cross-world Linkshell 5";

    public string ChannelCrossWorldLinkshell6 => "Cross-world Linkshell 6";

    public string ChannelCrossWorldLinkshell7 => "Cross-world Linkshell 7";

    public string ChannelCrossWorldLinkshell8 => "Cross-world Linkshell 8";

    public string ChannelPvPTeam => "PvP Team";

    public string ChannelNoviceNetwork => "Novice Network";

    public string ApiKeyNotConfigured => "API key is not configured. Open Settings and enter one.";

    public string ModelNameNotConfigured => "Model name is not configured. Open Settings and enter one.";

    public string EnterMessageFirst => "Enter a message first.";

    public string EmptyModelResponse => "The model returned an empty response.";

    public string RequestTimedOut => "The request timed out. Check your connection and try again.";

    public string NetworkError(string detail) => $"Network error: {detail}";

    public string InvalidJsonResponse => "The API returned an invalid JSON response.";

    public string ApiRequestFailed(int statusCode, string detail) =>
        string.IsNullOrEmpty(detail)
            ? $"API request failed (HTTP {statusCode})."
            : $"API request failed ({statusCode}): {detail}";

    public string RedactedMarker => "[redacted]";
}
