namespace AiChatHelper.Localization;

/// <summary>
/// Selects the strongly typed localization catalog for a <see cref="UiLanguage"/>.
/// </summary>
public static class LocalizationCatalog
{
    public static ILocalization For(UiLanguage language) => language switch
    {
        UiLanguage.Russian => RussianLocalization.Instance,
        UiLanguage.English => EnglishLocalization.Instance,
        _ => EnglishLocalization.Instance,
    };
}
