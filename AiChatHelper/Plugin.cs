using System.IO;
using AiChatHelper.Chat;
using AiChatHelper.Llm;
using AiChatHelper.Localization;
using AiChatHelper.Windows;
using Dalamud.Game.Chat;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace AiChatHelper;

public sealed class Plugin : IDalamudPlugin
{
    private const string MainCommand = "/tr";
    private const string MiniCommand = "/trmini";
    private const string ConfigCommand = "/trconfig";
    private const long CutsceneAutoCollapseDelayMilliseconds = 2000;

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;

    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    [PluginService] internal static IClientState ClientState { get; private set; } = null!;

    [PluginService] internal static ICondition Condition { get; private set; } = null!;

    public Configuration Configuration { get; init; }

    public ILocalization Localization => LocalizationCatalog.For(Configuration.Language);

    public ChatContextBuffer ContextBuffer { get; } = new();

    public readonly WindowSystem WindowSystem = new("AiChatHelper");

    internal IFontHandle UiFont => uiFont;

    internal IFontHandle IconFont => PluginInterface.UiBuilder.IconFontHandle;

    private readonly ConfigWindow configWindow;
    private readonly MainWindow mainWindow;
    private readonly MiniBarWindow miniBarWindow;
    private readonly LlmClient llmClient;
    private readonly CommandInfo mainCommandInfo;
    private readonly CommandInfo miniCommandInfo;
    private readonly CommandInfo configCommandInfo;
    private readonly IFontHandle uiFont;
    private readonly CancellationTokenSource lifetimeCts = new();

    // Transient cutscene state. None of this is persisted.
    private bool cutsceneActive;
    private long cutsceneStartedAt;
    private bool cutsceneAutoCollapseTriggered;
    private bool cutsceneAutoCollapseSuppressed;
    private bool mainWindowWasOpenBeforeCutscene;
    private bool configWindowWasOpenBeforeCutscene;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Configuration.Normalize();

        uiFont = CreateUiFontHandle();
        llmClient = new LlmClient();
        configWindow = new ConfigWindow(this);
        mainWindow = new MainWindow(this);
        miniBarWindow = new MiniBarWindow(this);

        WindowSystem.AddWindow(configWindow);
        WindowSystem.AddWindow(mainWindow);
        WindowSystem.AddWindow(miniBarWindow);

        var texts = Localization;
        mainCommandInfo = new CommandInfo(OnMainCommand)
        {
            HelpMessage = texts.CommandMainHelp,
        };
        miniCommandInfo = new CommandInfo(OnMiniCommand)
        {
            HelpMessage = texts.CommandMiniHelp,
        };
        configCommandInfo = new CommandInfo(OnConfigCommand)
        {
            HelpMessage = texts.CommandConfigHelp,
        };

        CommandManager.AddHandler(MainCommand, mainCommandInfo);
        CommandManager.AddHandler(MiniCommand, miniCommandInfo);
        CommandManager.AddHandler(ConfigCommand, configCommandInfo);

        // We manage cutscene hiding ourselves so the Mini Bar's arrow can stay visible when enabled.
        PluginInterface.UiBuilder.DisableCutsceneUiHide = true;

        UpdateWindowVisibility(IsInGameWorld);

        ChatGui.ChatMessage += OnChatMessage;
        PluginInterface.UiBuilder.Draw += OnDraw;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;

        Log.Information("AI Chat Helper loaded.");
    }

    /// <summary>
    /// Builds the system prompt for the requested mode from the current configuration and a snapshot
    /// of the context buffer, then sends the request without blocking the caller.
    /// </summary>
    public async Task<AssistantResult> SendAsync(AssistantMode mode, string userInput, bool ignoreContext)
    {
        var contextSnapshot = ContextBuffer.GetSnapshot();
        var basePrompt = mode == AssistantMode.Ask
            ? Configuration.AskSystemPrompt
            : Configuration.TranslateSystemPrompt;
        var variantSnapshot = mode == AssistantMode.Translate
            ? Configuration.GetEffectiveTranslationVariants()
            : Array.Empty<TranslationVariantSpec>();
        var systemPrompt = PromptBuilder.BuildSystemPrompt(
            mode,
            basePrompt,
            Configuration.CharacterFacts,
            contextSnapshot,
            ignoreContext,
            variantSnapshot);

        var request = new LlmRequest(
            mode,
            Configuration.ApiEndpoint,
            Configuration.ApiKey,
            Configuration.ModelName,
            Configuration.Temperature,
            systemPrompt,
            userInput,
            variantSnapshot);

        return await llmClient.SendAsync(request, Localization, lifetimeCts.Token).ConfigureAwait(false);
    }

    private void OnChatMessage(IHandleableChatMessage message)
    {
        var type = message.LogKind;
        if (!Configuration.EnabledChatTypes.Contains(type))
        {
            return;
        }

        ContextBuffer.Add(type, message.Sender.TextValue, message.Message.TextValue);
    }

    private void OnMainCommand(string command, string arguments)
    {
        if (arguments.Trim().Equals("bar", StringComparison.OrdinalIgnoreCase))
        {
            ToggleMiniBar();
            return;
        }

        ToggleMainUi();
    }

    private void OnMiniCommand(string command, string arguments) => ToggleMiniBar();

    private void OnConfigCommand(string command, string arguments) => ToggleConfigUi();

    internal void SetLanguage(UiLanguage language)
    {
        if (Configuration.Language == language)
        {
            return;
        }

        Configuration.Language = language;
        Configuration.Save();
        ApplyLanguage();
    }

    /// <summary>
    /// Pushes the active language into all runtime UI surfaces that do not read it while drawing.
    /// </summary>
    private void ApplyLanguage()
    {
        var texts = Localization;
        mainCommandInfo.HelpMessage = texts.CommandMainHelp;
        miniCommandInfo.HelpMessage = texts.CommandMiniHelp;
        configCommandInfo.HelpMessage = texts.CommandConfigHelp;
        mainWindow.RefreshTitle(texts);
        configWindow.RefreshTitle(texts);
        miniBarWindow.RefreshTitle(texts);
    }

    internal void ToggleConfigUi()
    {
        if (cutsceneActive)
        {
            // Keep the window hidden during the cutscene; remember the user's latest intent.
            configWindowWasOpenBeforeCutscene = !configWindowWasOpenBeforeCutscene;
            configWindow.IsOpen = false;
            return;
        }

        configWindow.Toggle();
    }

    internal void ToggleMainUi()
    {
        if (cutsceneActive)
        {
            // Keep the window hidden during the cutscene; remember the user's latest intent.
            mainWindowWasOpenBeforeCutscene = !mainWindowWasOpenBeforeCutscene;
            mainWindow.IsOpen = false;
            return;
        }

        mainWindow.Toggle();
    }

    internal void ToggleMiniBar() => SetMiniBarVisible(!Configuration.ShowMiniBar);

    internal void SetMiniBarVisible(bool visible)
    {
        if (Configuration.ShowMiniBar != visible)
        {
            Configuration.ShowMiniBar = visible;
            Configuration.Save();
        }

        UpdateWindowVisibility(IsInGameWorld);
    }

    internal void SetAutoCollapseMiniBarInCutscene(bool enabled)
    {
        if (Configuration.AutoCollapseMiniBarInCutscene != enabled)
        {
            Configuration.AutoCollapseMiniBarInCutscene = enabled;
            Configuration.Save();
        }

        if (!enabled)
        {
            // Turning the option off clears the transient state immediately.
            miniBarWindow.SetAutoCollapsed(false);
        }

        UpdateWindowVisibility(IsInGameWorld);
    }

    internal void NotifyMiniBarManualToggle()
    {
        if (cutsceneActive)
        {
            // A manual arrow click wins for the rest of this cutscene.
            cutsceneAutoCollapseSuppressed = true;
        }
    }

    /// <summary>
    /// True while the player is an in-world character and not on a loading/zoning screen.
    /// Kept separate from Mini Bar preference so later features (such as cutscene handling) can
    /// extend this check without touching saved settings.
    /// </summary>
    private static bool IsInGameWorld =>
        ClientState.IsLoggedIn
        && !Condition[ConditionFlag.BetweenAreas]
        && !Condition[ConditionFlag.BetweenAreas51];

    private static bool IsCutscenePlaying =>
        PluginInterface.UiBuilder.CutsceneActive
        || Condition[ConditionFlag.WatchingCutscene]
        || Condition[ConditionFlag.WatchingCutscene78]
        || Condition[ConditionFlag.OccupiedInCutSceneEvent];

    private void OnDraw()
    {
        var inGameWorld = IsInGameWorld;
        UpdateCutsceneState(inGameWorld);
        UpdateWindowVisibility(inGameWorld);
        WindowSystem.Draw();
    }

    /// <summary>
    /// Tracks cutscenes while in the game world, debounces the one-shot auto-collapse by two
    /// seconds, and restores transient state when the cutscene ends or the player leaves the world.
    /// </summary>
    private void UpdateCutsceneState(bool inGameWorld)
    {
        var now = Environment.TickCount64;
        var isCutscene = inGameWorld && IsCutscenePlaying;

        if (isCutscene)
        {
            if (!cutsceneActive)
            {
                cutsceneActive = true;
                cutsceneStartedAt = now;
                cutsceneAutoCollapseTriggered = false;
                cutsceneAutoCollapseSuppressed = false;

                mainWindowWasOpenBeforeCutscene = mainWindow.IsOpen;
                configWindowWasOpenBeforeCutscene = configWindow.IsOpen;
            }

            if (!Configuration.AutoCollapseMiniBarInCutscene && miniBarWindow.IsAutoCollapsed)
            {
                miniBarWindow.SetAutoCollapsed(false);
            }

            if (Configuration.AutoCollapseMiniBarInCutscene
                && !cutsceneAutoCollapseTriggered
                && !cutsceneAutoCollapseSuppressed
                && now - cutsceneStartedAt >= CutsceneAutoCollapseDelayMilliseconds)
            {
                miniBarWindow.SetAutoCollapsed(true);
                cutsceneAutoCollapseTriggered = true;
            }

            return;
        }

        if (cutsceneActive)
        {
            EndCutscene();
        }
        else if (miniBarWindow.IsAutoCollapsed)
        {
            // Transient state must never outlive a cutscene or the in-world session.
            miniBarWindow.SetAutoCollapsed(false);
        }
    }

    private void EndCutscene()
    {
        cutsceneActive = false;
        cutsceneStartedAt = 0;
        cutsceneAutoCollapseTriggered = false;
        cutsceneAutoCollapseSuppressed = false;
        miniBarWindow.SetAutoCollapsed(false);

        mainWindow.IsOpen = mainWindowWasOpenBeforeCutscene;
        configWindow.IsOpen = configWindowWasOpenBeforeCutscene;
        mainWindowWasOpenBeforeCutscene = false;
        configWindowWasOpenBeforeCutscene = false;
    }

    private void ResetTransientCutsceneState()
    {
        miniBarWindow.SetAutoCollapsed(false);
        cutsceneActive = false;
        cutsceneStartedAt = 0;
        cutsceneAutoCollapseTriggered = false;
        cutsceneAutoCollapseSuppressed = false;
        mainWindowWasOpenBeforeCutscene = false;
        configWindowWasOpenBeforeCutscene = false;
    }

    private void UpdateWindowVisibility(bool inGameWorld)
    {
        if (cutsceneActive)
        {
            // Dalamud's cutscene hiding is disabled so the Mini Bar arrow can remain visible, so
            // MainWindow and ConfigWindow are hidden here to keep the previous behavior.
            mainWindow.IsOpen = false;
            configWindow.IsOpen = false;
        }

        var miniBarCutsceneHidden = cutsceneActive && !Configuration.AutoCollapseMiniBarInCutscene;
        var shouldShowMiniBar = Configuration.ShowMiniBar && inGameWorld && !miniBarCutsceneHidden;
        if (miniBarWindow.IsOpen != shouldShowMiniBar)
        {
            miniBarWindow.IsOpen = shouldShowMiniBar;
        }
    }

    public void Dispose()
    {
        lifetimeCts.Cancel();
        Configuration.Save();

        ResetTransientCutsceneState();
        PluginInterface.UiBuilder.DisableCutsceneUiHide = false;

        ChatGui.ChatMessage -= OnChatMessage;
        PluginInterface.UiBuilder.Draw -= OnDraw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

        CommandManager.RemoveHandler(MainCommand);
        CommandManager.RemoveHandler(MiniCommand);
        CommandManager.RemoveHandler(ConfigCommand);

        WindowSystem.RemoveAllWindows();

        configWindow.Dispose();
        mainWindow.Dispose();
        miniBarWindow.Dispose();
        uiFont.Dispose();
        llmClient.Dispose();
        lifetimeCts.Dispose();
    }

    private static IFontHandle CreateUiFontHandle()
    {
        var assemblyDirectory = PluginInterface.AssemblyLocation.Directory?.FullName ?? string.Empty;
        var fontPath = Path.Combine(assemblyDirectory, "Assets", "NotoSans-Regular.ttf");
        var atlas = PluginInterface.UiBuilder.FontAtlas;

        if (!File.Exists(fontPath))
        {
            Log.Warning(
                "AI Chat Helper UI font was not found at {FontPath}; falling back to the default font.",
                fontPath);
            return atlas.NewDelegateFontHandle(
                step => step.OnPreBuild(tk => tk.AddDalamudDefaultFont(UiBuilder.DefaultFontSizePx)));
        }

        return atlas.NewDelegateFontHandle(step => step.OnPreBuild(tk =>
        {
            var fontConfig = new SafeFontConfig
            {
                SizePx = UiBuilder.DefaultFontSizePx,
                // Basic Latin, Latin-1, Greek, Cyrillic and common punctuation, dashes and quotes.
                GlyphRanges =
                [
                    0x0020, 0x007E,
                    0x00A0, 0x00FF,
                    0x0370, 0x03FF,
                    0x0400, 0x04FF,
                    0x2010, 0x2027,
                    0x2030, 0x205E,
                    0,
                ],
            };

            tk.Font = tk.AddFontFromFile(fontPath, fontConfig);
        }));
    }
}
