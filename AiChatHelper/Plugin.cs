using AiChatHelper.Chat;
using AiChatHelper.Llm;
using AiChatHelper.Windows;
using Dalamud.Game.Chat;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace AiChatHelper;

public sealed class Plugin : IDalamudPlugin
{
    private const string MainCommand = "/tr";
    private const string ConfigCommand = "/trconfig";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;

    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    public Configuration Configuration { get; init; }

    public ChatContextBuffer ContextBuffer { get; } = new();

    public readonly WindowSystem WindowSystem = new("AiChatHelper");

    private readonly ConfigWindow configWindow;
    private readonly MainWindow mainWindow;
    private readonly LlmClient llmClient;
    private readonly CancellationTokenSource lifetimeCts = new();

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Configuration.Normalize();

        llmClient = new LlmClient();
        configWindow = new ConfigWindow(this);
        mainWindow = new MainWindow(this);

        WindowSystem.AddWindow(configWindow);
        WindowSystem.AddWindow(mainWindow);

        CommandManager.AddHandler(MainCommand, new CommandInfo(OnMainCommand)
        {
            HelpMessage = "Toggle the AI Chat Helper window.",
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

    private void OnMainCommand(string command, string arguments) => ToggleMainUi();

    private void OnConfigCommand(string command, string arguments) => ToggleConfigUi();

    internal void ToggleConfigUi() => configWindow.Toggle();

    internal void ToggleMainUi() => mainWindow.Toggle();

    public void Dispose()
    {
        lifetimeCts.Cancel();
        Configuration.Save();

        ChatGui.ChatMessage -= OnChatMessage;
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;

        CommandManager.RemoveHandler(MainCommand);
        CommandManager.RemoveHandler(ConfigCommand);

        WindowSystem.RemoveAllWindows();

        configWindow.Dispose();
        mainWindow.Dispose();
        llmClient.Dispose();
        lifetimeCts.Dispose();
    }
}
