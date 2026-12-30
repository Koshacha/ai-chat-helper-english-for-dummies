namespace AiChatHelper.Localization;

/// <summary>
/// Russian UI catalog.
/// </summary>
public sealed class RussianLocalization : ILocalization
{
    public static RussianLocalization Instance { get; } = new();

    private RussianLocalization()
    {
    }

    public string MainWindowTitle => "Помощник чата AI";

    public string ConfigWindowTitle => "Настройки AI Chat Helper";

    public string MiniBarWindowTitle => "Мини-панель AI Chat Helper";

    public string CommandMainHelp =>
        "Показать/скрыть окно AI Chat Helper. Используйте '/tr bar', чтобы показать/скрыть мини-панель быстрого перевода.";

    public string CommandMiniHelp => "Показать/скрыть компактную мини-панель быстрого перевода.";

    public string CommandConfigHelp => "Показать/скрыть окно настроек AI Chat Helper.";

    public string ContextStatus(int count, int capacity) => $"Контекст: {count}/{capacity}";

    public string ClearContext => "Очистить контекст";

    public string MiniBarButton => "Мини-панель";

    public string MiniBarTooltip => "Показать/скрыть мини-панель быстрого перевода (/trmini)";

    public string SettingsButton => "Настройки";

    public string NoMessagesYet => "Сообщений пока нет.";

    public string EmptyHistoryDescription =>
        "«Перевести» предлагает естественный перевод и любые дополнительные английские варианты, которые вы " +
        "настроите, чтобы скопировать их в чат. «Спросить» отвечает на вопросы о недавнем контексте чата.";

    public string EmptyHistoryFooter =>
        "В чат ничего не отправляется автоматически. Скопируйте подходящий вариант и вставьте его сами.";

    public string TranslateTag => "[Перевод]";

    public string AskTag => "[Вопрос]";

    public string Thinking => "Думает...";

    public string NoResponse => "Нет ответа.";

    public string ErrorLabel => "Ошибка";

    public string UnknownError => "Неизвестная ошибка.";

    public string RawResponseJsonFallback => "Сырой ответ (резервный JSON)";

    public string NaturalLabel => "Естественный";

    public string VariantFallbackLabel => "Вариант";

    public string EmptyResponseLabel => "(пустой ответ)";

    public string IgnoreChatContext => "Игнорировать контекст чата";

    public string EnterToSend => "Enter — отправить";

    public string TranslateButton => "Перевести";

    public string AskButton => "Спросить";

    public string CopyButton => "Копировать";

    public string CopiedButton => "Скопировано!";

    public string TranslateInputHint => "Введите сообщение для перевода...";

    public string AskInputHint => "Задайте вопрос о чате...";

    public string RequestCancelled => "Запрос отменён.";

    public string RequestFailed(string detail) => $"Ошибка запроса: {detail}";

    public string MiniBarInputHint => "Быстрый перевод...";

    public string MiniBarTranslateTooltip => "Перевести (Enter)";

    public string MiniBarTranslatingTooltip => "Перевод...";

    public string MiniBarCopyTooltip => "Копировать";

    public string MiniBarCopiedTooltip => "Скопировано!";

    public string MiniBarClearResultTooltip => "Очистить результат";

    public string MiniBarCollapseTooltip => "Свернуть";

    public string MiniBarExpandTooltip => "Развернуть";

    public string MiniBarRawResponseLabel => "Сырой ответ";

    public string SettingsSavedNote =>
        "Настройки сохраняются автоматически. API-ключ хранится локально в открытом виде.";

    public string LanguageSection => "Язык";

    public string InterfaceLanguageLabel => "Язык интерфейса";

    public string LanguageChangeHint => "Изменения вступают в силу сразу.";

    public string EnglishLanguageName => "Английский";

    public string RussianLanguageName => "Русский";

    public string EnglishFlagTooltip => "Английский — переключить язык интерфейса на английский";

    public string RussianFlagTooltip => "Русский — переключить язык интерфейса на русский";

    public string ApiSettingsSection => "Настройки API";

    public string ApiPresetLabel => "Пресет API";

    public string CustomPresetLabel => "Другой";

    public string ApiPresetHint =>
        "Пресеты заполняют адрес эндпоинта и модель по умолчанию. Оба поля остаются доступными для редактирования.";

    public string ApiEndpointUrlLabel => "URL API-эндпоинта";

    public string RequestsGoTo(string uri) => $"Запросы отправляются на: {uri}";

    public string EndpointEmptyError => "URL API-эндпоинта пуст.";

    public string EndpointInvalidError =>
        "URL API-эндпоинта не является корректным адресом http(s).";

    public string ApiKeyLabel => "API-ключ";

    public string ModelNameLabel => "Название модели";

    public string TemperatureLabel => "Температура";

    public string TemperatureHint =>
        "Большие значения делают ответы более разнообразными, меньшие — более стабильными.";

    public string CharacterFactsSection => "Факты о персонаже";

    public string CharacterFactsDescription =>
        "Эти статичные факты о вашем персонаже (имя, раса, пол, тон, класс и т. д.) отправляются с каждым " +
        "запросом в обоих режимах, чтобы модель знала, кто вы и как говорит ваш персонаж.";

    public string CharacterFactsExampleHint =>
        "Пример: Имя: Я'штола, Раса: Микоте, Пол: Женский, Тон: вежливый, но с сарказмом, Основной класс: Белый маг";

    public string PromptsSection => "Промпты";

    public string PromptsHint => "Оставьте промпт пустым, чтобы использовать встроенный вариант по умолчанию.";

    public string TranslateSystemPromptLabel => "Системный промпт перевода";

    public string AskSystemPromptLabel => "Системный промпт вопросов";

    public string ResetToDefaultButton => "Сбросить по умолчанию";

    public string TranslationVariantsSection => "Варианты перевода";

    public string TranslationVariantsDescription =>
        "Естественный перевод включается всегда. У каждого дополнительного варианта есть название, которое " +
        "показывается в результатах, и описание нужного типа перевода; все непустые описания добавляются в " +
        "раздел Output Format системного промпта перевода.";

    public string TranslationVariantsLimitHint(int max) =>
        $"Можно добавить не более {max} дополнительных вариантов.";

    public string VariantNameLabel => "Название";

    public string VariantDescriptionLabel => "Описание";

    public string AddVariantButton => "Добавить вариант";

    public string RemoveVariantButton => "Удалить";

    public string VariantDefaultName(int number) => $"Вариант {number}";

    public string MiniBarSection => "Мини-панель";

    public string MiniBarDescription =>
        "Компактная плавающая панель быстрого перевода, которая остаётся на экране во время игры. " +
        "Включается и выключается через /trmini, /tr bar или кнопку «Мини-панель» в главном окне.";

    public string ShowMiniBarLabel => "Показывать мини-панель";

    public string LockMiniBarPositionLabel => "Закрепить положение мини-панели";

    public string AutoHideResultAfterCopyLabel => "Скрывать результат после копирования";

    public string AutoCollapseMiniBarInCutsceneLabel => "Сворачивать мини-панель во время катсцен";

    public string AutoCollapseMiniBarInCutsceneHint =>
        "Если катсцена длится около 2 секунд, мини-панель сворачивается до кнопки-стрелки и снова " +
        "разворачивается после её окончания. Нажатие на стрелку во время катсцены отменяет это для " +
        "текущей катсцены.";

    public string MiniBarFocusedOpacityLabel => "Непрозрачность фона (в фокусе)";

    public string MiniBarUnfocusedOpacityLabel => "Непрозрачность фона (без фокуса)";

    public string MiniBarOpacityHint =>
        "Меняет только непрозрачность фона мини-панели: 100% — полностью непрозрачный фон, 0% — " +
        "полностью прозрачный. Текст, поле ввода, значки и кнопки всегда остаются непрозрачными. " +
        "Значение «в фокусе» действует, пока панель активна, «без фокуса» — в остальное время.";

    public string MiniBarDragHint =>
        "Перетаскивайте мини-панель за любое пустое место. Её положение сохраняется автоматически.";

    public string ChatChannelsSection => "Каналы чата";

    public string ChatChannelsDescription =>
        "В буфер контекста на 20 сообщений попадают только отмеченные каналы. Изменения применяются к новым " +
        "сообщениям; чтобы удалить старые, используйте «Очистить контекст» в главном окне.";

    public string ChannelSay => "Сказать";

    public string ChannelParty => "Группа";

    public string ChannelAlliance => "Альянс";

    public string ChannelFreeCompany => "Свободная компания";

    public string ChannelTellIncoming => "Личное (входящее)";

    public string ChannelTellOutgoing => "Личное (исходящее)";

    public string ChannelShout => "Крик";

    public string ChannelYell => "Вопль";

    public string ChannelCrossParty => "Межмировая группа";

    public string ChannelLinkshell1 => "Линкшелл 1";

    public string ChannelLinkshell2 => "Линкшелл 2";

    public string ChannelLinkshell3 => "Линкшелл 3";

    public string ChannelLinkshell4 => "Линкшелл 4";

    public string ChannelLinkshell5 => "Линкшелл 5";

    public string ChannelLinkshell6 => "Линкшелл 6";

    public string ChannelLinkshell7 => "Линкшелл 7";

    public string ChannelLinkshell8 => "Линкшелл 8";

    public string ChannelCrossWorldLinkshell1 => "Межмировой линкшелл 1";

    public string ChannelCrossWorldLinkshell2 => "Межмировой линкшелл 2";

    public string ChannelCrossWorldLinkshell3 => "Межмировой линкшелл 3";

    public string ChannelCrossWorldLinkshell4 => "Межмировой линкшелл 4";

    public string ChannelCrossWorldLinkshell5 => "Межмировой линкшелл 5";

    public string ChannelCrossWorldLinkshell6 => "Межмировой линкшелл 6";

    public string ChannelCrossWorldLinkshell7 => "Межмировой линкшелл 7";

    public string ChannelCrossWorldLinkshell8 => "Межмировой линкшелл 8";

    public string ChannelPvPTeam => "Команда PvP";

    public string ChannelNoviceNetwork => "Сеть новичков";

    public string ApiKeyNotConfigured => "API-ключ не указан. Откройте настройки и введите его.";

    public string ModelNameNotConfigured => "Название модели не указано. Откройте настройки и введите его.";

    public string EnterMessageFirst => "Сначала введите сообщение.";

    public string EmptyModelResponse => "Модель вернула пустой ответ.";

    public string RequestTimedOut => "Время ожидания запроса истекло. Проверьте подключение и попробуйте снова.";

    public string NetworkError(string detail) => $"Сетевая ошибка: {detail}";

    public string InvalidJsonResponse => "API вернул некорректный JSON-ответ.";

    public string ApiRequestFailed(int statusCode, string detail) =>
        string.IsNullOrEmpty(detail)
            ? $"Запрос к API не выполнен (HTTP {statusCode})."
            : $"Запрос к API не выполнен ({statusCode}): {detail}";

    public string RedactedMarker => "[скрыто]";
}
