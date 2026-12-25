using System.IO;
using AiChatHelper.Chat;
using AiChatHelper.Llm;
using AiChatHelper.Windows;
using Dalamud.Game.Chat;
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

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;

    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    public Configuration Configuration { get; init; }

    public ChatContextBuffer ContextBuffer { get; } = new();

    public readonly WindowSystem WindowSystem = new("AiChatHelper");

    internal IFontHandle UiFont => uiFont;

    internal IFontHandle IconFont => PluginInterface.UiBuilder.IconFontHandle;

    private readonly ConfigWindow configWindow;
    private readonly MainWindow mainWindow;
    private readonly MiniBarWindow miniBarWindow;
    private readonly LlmClient llmClient;
    private readonly IFontHandle uiFont;
    private readonly CancellationTokenSource lifetimeCts = new();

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

        CommandManager.AddHandler(MainCommand, new CommandInfo(OnMainCommand)
        {
            HelpMessage = "Toggle the AI Chat Helper window. Use '/tr bar' to toggle the quick-translate mini bar.",
        });
        CommandManager.AddHandler(MiniCommand, new CommandInfo(OnMiniCommand)
        {
            HelpMessage = "Toggle the compact quick-translate mini bar.",
        });
        CommandManager.AddHandler(ConfigCommand, new CommandInfo(OnConfigCommand)
        {
            HelpMessage = "Toggle the AI Chat Helper settings window.",
        });

        ChatGui.ChatMessage += OnChatMessage;
        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;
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
        var systemPrompt = PromptBuilder.BuildSystemPrompt(
            mode,
            basePrompt,
            Configuration.CharacterFacts,
            contextSnapshot,
            ignoreContext);

        var request = new LlmRequest(
            mode,
            Configuration.ApiEndpoint,
            Configuration.ApiKey,
            Configuration.ModelName,
            Configuration.Temperature,
            systemPrompt,
            userInput);

        return await llmClient.SendAsync(request, lifetimeCts.Token).ConfigureAwait(false);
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

    internal void ToggleConfigUi() => configWindow.Toggle();

    internal void ToggleMainUi() => mainWindow.Toggle();

    internal void ToggleMiniBar() => SetMiniBarVisible(!Configuration.ShowMiniBar);

    internal void SetMiniBarVisible(bool visible)
    {
        if (Configuration.ShowMiniBar == visible && miniBarWindow.IsOpen == visible)
        {
            return;
        }

        Configuration.ShowMiniBar = visible;
        miniBarWindow.IsOpen = visible;
        Configuration.Save();
    }

    public void Dispose()
    {
        lifetimeCts.Cancel();
        Configuration.Save();

        ChatGui.ChatMessage -= OnChatMessage;
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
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
