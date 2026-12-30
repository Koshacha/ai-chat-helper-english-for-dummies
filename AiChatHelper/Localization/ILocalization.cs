namespace AiChatHelper.Localization;

/// <summary>
/// Every plugin-owned user-facing string. Both language catalogs implement this interface, so a
/// missing translation is a compile-time error instead of a silent fallback.
/// </summary>
public interface ILocalization
{
    // Window titles

    string MainWindowTitle { get; }

    string ConfigWindowTitle { get; }

    string MiniBarWindowTitle { get; }

    // Command help

    string CommandMainHelp { get; }

    string CommandMiniHelp { get; }

    string CommandConfigHelp { get; }

    // Main window

    string ContextStatus(int count, int capacity);

    string ClearContext { get; }

    string MiniBarButton { get; }

    string MiniBarTooltip { get; }

    string SettingsButton { get; }

    string NoMessagesYet { get; }

    string EmptyHistoryDescription { get; }

    string EmptyHistoryFooter { get; }

    string TranslateTag { get; }

    string AskTag { get; }

    string Thinking { get; }

    string NoResponse { get; }

    string ErrorLabel { get; }

    string UnknownError { get; }

    string RawResponseJsonFallback { get; }

    string NaturalLabel { get; }

    string VariantFallbackLabel { get; }

    string EmptyResponseLabel { get; }

    string IgnoreChatContext { get; }

    string EnterToSend { get; }

    string TranslateButton { get; }

    string AskButton { get; }

    string CopyButton { get; }

    string CopiedButton { get; }

    string TranslateInputHint { get; }

    string AskInputHint { get; }

    string RequestCancelled { get; }

    string RequestFailed(string detail);

    // Mini bar

    string MiniBarInputHint { get; }

    string MiniBarTranslateTooltip { get; }

    string MiniBarTranslatingTooltip { get; }

    string MiniBarCopyTooltip { get; }

    string MiniBarCopiedTooltip { get; }

    string MiniBarClearResultTooltip { get; }

    string MiniBarCollapseTooltip { get; }

    string MiniBarExpandTooltip { get; }

    string MiniBarRawResponseLabel { get; }

    // Settings window

    string SettingsSavedNote { get; }

    string LanguageSection { get; }

    string InterfaceLanguageLabel { get; }

    string LanguageChangeHint { get; }

    string EnglishLanguageName { get; }

    string RussianLanguageName { get; }

    string EnglishFlagTooltip { get; }

    string RussianFlagTooltip { get; }

    string ApiSettingsSection { get; }

    string ApiPresetLabel { get; }

    string CustomPresetLabel { get; }

    string ApiPresetHint { get; }

    string ApiEndpointUrlLabel { get; }

    string RequestsGoTo(string uri);

    string EndpointEmptyError { get; }

    string EndpointInvalidError { get; }

    string ApiKeyLabel { get; }

    string ModelNameLabel { get; }

    string TemperatureLabel { get; }

    string TemperatureHint { get; }

    string CharacterFactsSection { get; }

    string CharacterFactsDescription { get; }

    string CharacterFactsExampleHint { get; }

    string PromptsSection { get; }

    string PromptsHint { get; }

    string TranslateSystemPromptLabel { get; }

    string AskSystemPromptLabel { get; }

    string ResetToDefaultButton { get; }

    string TranslationVariantsSection { get; }

    string TranslationVariantsDescription { get; }

    string TranslationVariantsLimitHint(int max);

    string VariantNameLabel { get; }

    string VariantDescriptionLabel { get; }

    string AddVariantButton { get; }

    string RemoveVariantButton { get; }

    string VariantDefaultName(int number);

    string MiniBarSection { get; }

    string MiniBarDescription { get; }

    string ShowMiniBarLabel { get; }

    string LockMiniBarPositionLabel { get; }

    string AutoHideResultAfterCopyLabel { get; }

    string AutoCollapseMiniBarInCutsceneLabel { get; }

    string AutoCollapseMiniBarInCutsceneHint { get; }

    string MiniBarFocusedOpacityLabel { get; }

    string MiniBarUnfocusedOpacityLabel { get; }

    string MiniBarOpacityHint { get; }

    string MiniBarDragHint { get; }

    string ChatChannelsSection { get; }

    string ChatChannelsDescription { get; }

    string ChannelSay { get; }

    string ChannelParty { get; }

    string ChannelAlliance { get; }

    string ChannelFreeCompany { get; }

    string ChannelTellIncoming { get; }

    string ChannelTellOutgoing { get; }

    string ChannelShout { get; }

    string ChannelYell { get; }

    string ChannelCrossParty { get; }

    string ChannelLinkshell1 { get; }

    string ChannelLinkshell2 { get; }

    string ChannelLinkshell3 { get; }

    string ChannelLinkshell4 { get; }

    string ChannelLinkshell5 { get; }

    string ChannelLinkshell6 { get; }

    string ChannelLinkshell7 { get; }

    string ChannelLinkshell8 { get; }

    string ChannelCrossWorldLinkshell1 { get; }

    string ChannelCrossWorldLinkshell2 { get; }

    string ChannelCrossWorldLinkshell3 { get; }

    string ChannelCrossWorldLinkshell4 { get; }

    string ChannelCrossWorldLinkshell5 { get; }

    string ChannelCrossWorldLinkshell6 { get; }

    string ChannelCrossWorldLinkshell7 { get; }

    string ChannelCrossWorldLinkshell8 { get; }

    string ChannelPvPTeam { get; }

    string ChannelNoviceNetwork { get; }

    // Validation and error messages

    string ApiKeyNotConfigured { get; }

    string ModelNameNotConfigured { get; }

    string EnterMessageFirst { get; }

    string EmptyModelResponse { get; }

    string RequestTimedOut { get; }

    string NetworkError(string detail);

    string InvalidJsonResponse { get; }

    string ApiRequestFailed(int statusCode, string detail);

    string RedactedMarker { get; }
}
