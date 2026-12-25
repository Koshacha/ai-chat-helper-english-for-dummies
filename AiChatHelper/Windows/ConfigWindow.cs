using System.Numerics;
using AiChatHelper.Chat;
using AiChatHelper.Llm;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AiChatHelper.Windows;

/// <summary>
/// Settings window. Every change is saved immediately; there is no separate apply step.
/// </summary>
public sealed class ConfigWindow : Window, IDisposable
{
    private const string WindowTitle = "AI Chat Helper Settings###AiChatHelperConfig";

    private const int UrlMaxLength = 512;
    private const int ApiKeyMaxLength = 512;
    private const int ModelMaxLength = 256;
    private const int CharacterFactsMaxLength = 4000;
    private const int PromptMaxLength = 16000;

    private const float TemperatureSliderWidth = 220f;
    private const float CharacterFactsHeight = 96f;
    private const float PromptEditorHeight = 150f;

    private const string CharacterFactsExample =
        "Name: Y'shtola, Race: Miqo'te, Gender: Female, Tone: polite but sarcastic, Main job: White Mage";

    private static readonly Vector4 SectionHeaderColor = new(0.48f, 0.74f, 1.00f, 1f);
    private static readonly Vector4 ErrorColor = new(1.00f, 0.42f, 0.42f, 1f);
    private static readonly Vector4 HintColor = new(0.66f, 0.68f, 0.72f, 1f);

    private readonly Plugin plugin;
    private volatile bool disposed;

    public ConfigWindow(Plugin plugin)
        : base(WindowTitle)
    {
        this.plugin = plugin;

        Size = new Vector2(640, 760);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(500, 500),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        if (disposed)
        {
            return;
        }

        // The bundled font covers Cyrillic, so custom prompts and facts may contain Russian text.
        using var fontScope = plugin.UiFont.Push();
        var config = plugin.Configuration;

        ImGui.TextDisabled("Settings are saved automatically. The API key is stored locally in plain text.");

        DrawApiSettings(config);
        DrawCharacterFacts(config);
        DrawPrompts(config);
        DrawMiniBar(plugin);
        DrawChatChannels(config);
    }

    public void Dispose()
    {
        disposed = true;
    }

    private static void DrawApiSettings(Configuration config)
    {
        DrawSectionHeader("API Settings");

        var selectedPreset = ApiEndpointPresets.FindById(config.EndpointPreset);
        if (ImGui.BeginCombo("API Preset", selectedPreset.Label))
        {
            foreach (var preset in ApiEndpointPresets.All)
            {
                var isSelected = preset.Id == selectedPreset.Id;
                if (ImGui.Selectable($"{preset.Label}##EndpointPreset_{preset.Id}", isSelected))
                {
                    config.EndpointPreset = preset.Id;
                    if (preset.Id != ApiEndpointPresets.CustomId)
                    {
                        config.ApiEndpoint = preset.Endpoint;
                        config.ModelName = preset.DefaultModel;
                    }

                    config.Save();
                }

                if (isSelected)
                {
                    ImGui.SetItemDefaultFocus();
                }
            }

            ImGui.EndCombo();
        }

        ImGui.TextDisabled("Presets fill the endpoint and default model. Both fields remain editable.");
        ImGui.Spacing();

        // Values below are read after the preset combo so a preset picked this frame is shown immediately.
        var endpoint = config.ApiEndpoint;
        if (ImGui.InputText("API Endpoint URL", ref endpoint, UrlMaxLength))
        {
            config.ApiEndpoint = endpoint;
            config.EndpointPreset = ApiEndpointPresets.CustomId;
            config.Save();
        }

        if (EndpointResolver.TryResolve(config.ApiEndpoint, out var resolvedUri, out var endpointError))
        {
            ImGui.TextDisabled($"Requests go to: {resolvedUri}");
        }
        else
        {
            DrawColoredText(ErrorColor, endpointError);
        }

        ImGui.Spacing();

        var apiKey = config.ApiKey;
        if (ImGui.InputText("API Key", ref apiKey, ApiKeyMaxLength, ImGuiInputTextFlags.Password))
        {
            config.ApiKey = apiKey;
            config.Save();
        }

        var modelName = config.ModelName;
        if (ImGui.InputText("Model Name", ref modelName, ModelMaxLength))
        {
            config.ModelName = modelName;
            config.Save();
        }

        var temperature = config.Temperature;
        ImGui.SetNextItemWidth(TemperatureSliderWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.SliderFloat(
                "Temperature",
                ref temperature,
                Configuration.MinTemperature,
                Configuration.MaxTemperature,
                "%.2f"))
        {
            config.Temperature = Math.Clamp(temperature, Configuration.MinTemperature, Configuration.MaxTemperature);
            config.Save();
        }

        ImGui.TextDisabled("Higher values make replies more varied; lower values make them more consistent.");
        ImGui.Spacing();
    }

    private static void DrawCharacterFacts(Configuration config)
    {
        DrawSectionHeader("Character Facts");
        ImGui.TextWrapped(
            "These static facts about your character (name, race, gender, tone, job, and so on) are sent with every " +
            "request in both modes, so the model knows who you are and how your character speaks.");
        ImGui.Spacing();

        var facts = config.CharacterFacts ?? string.Empty;
        if (facts.Length == 0)
        {
            // Visible placeholder example, shown only while the field is empty. It is never saved as a value.
            DrawHintText($"Example: {CharacterFactsExample}");
        }

        var height = CharacterFactsHeight * ImGuiHelpers.GlobalScale;
        if (ImGui.InputTextMultiline(
                "##CharacterFacts",
                ref facts,
                CharacterFactsMaxLength,
                new Vector2(-1f, height)))
        {
            config.CharacterFacts = facts;
            config.Save();
        }

        ImGui.Spacing();
    }

    private static void DrawPrompts(Configuration config)
    {
        DrawSectionHeader("Prompts");
        ImGui.TextWrapped("Leave a prompt empty to fall back to the built-in default.");
        ImGui.Spacing();

        DrawPromptEditor(
            config,
            "Translate System Prompt",
            "##TranslateSystemPrompt",
            config.TranslateSystemPrompt,
            DefaultPrompts.TranslateSystem,
            static (target, value) => target.TranslateSystemPrompt = value);

        DrawPromptEditor(
            config,
            "Ask System Prompt",
            "##AskSystemPrompt",
            config.AskSystemPrompt,
            DefaultPrompts.AskSystem,
            static (target, value) => target.AskSystemPrompt = value);
    }

    private static void DrawPromptEditor(
        Configuration config,
        string label,
        string fieldLabel,
        string currentValue,
        string defaultValue,
        Action<Configuration, string> apply)
    {
        ImGui.PushID(fieldLabel);

        ImGui.Text(label);
        var value = currentValue;
        var height = PromptEditorHeight * ImGuiHelpers.GlobalScale;
        if (ImGui.InputTextMultiline(fieldLabel, ref value, PromptMaxLength, new Vector2(-1f, height)))
        {
            apply(config, value);
            config.Save();
        }

        if (ImGui.Button("Reset to Default"))
        {
            apply(config, defaultValue);
            config.Save();
        }

        ImGui.PopID();
        ImGui.Spacing();
    }

    private static void DrawMiniBar(Plugin plugin)
    {
        var config = plugin.Configuration;
        DrawSectionHeader("Mini Bar");
        ImGui.TextWrapped(
            "A compact floating quick-translate bar that stays on screen while you play. " +
            "Toggle it with /trmini, /tr bar, or the Mini Bar button in the main window.");
        ImGui.Spacing();

        var show = config.ShowMiniBar;
        if (ImGui.Checkbox("Show Mini Bar", ref show))
        {
            plugin.SetMiniBarVisible(show);
        }

        var locked = config.LockMiniBarPosition;
        if (ImGui.Checkbox("Lock Mini Bar position", ref locked))
        {
            config.LockMiniBarPosition = locked;
            config.Save();
        }

        var autoHide = config.AutoHideResultAfterCopy;
        if (ImGui.Checkbox("Auto-hide result after Copy", ref autoHide))
        {
            config.AutoHideResultAfterCopy = autoHide;
            config.Save();
        }

        ImGui.TextDisabled("Drag the mini bar by any empty area to move it. Its position is saved automatically.");
        ImGui.Spacing();
    }

    private static void DrawChatChannels(Configuration config)
    {
        DrawSectionHeader("Chat Channels");
        ImGui.TextWrapped(
            "Only checked channels are added to the 20-message context buffer. Changes apply to new messages; " +
            "use Clear Context in the main window to remove old ones.");
        ImGui.Spacing();

        if (!ImGui.BeginTable("##ChannelsTable", 2, ImGuiTableFlags.SizingStretchSame))
        {
            return;
        }

        var index = 0;
        foreach (var option in ChatChannels.Supported)
        {
            if (index % 2 == 0)
            {
                ImGui.TableNextRow();
            }

            ImGui.TableNextColumn();

            var enabled = config.EnabledChatTypes.Contains(option.Type);
            if (ImGui.Checkbox($"{option.Label}##Channel_{option.Type}", ref enabled))
            {
                if (enabled)
                {
                    config.EnabledChatTypes.Add(option.Type);
                }
                else
                {
                    config.EnabledChatTypes.Remove(option.Type);
                }

                config.Save();
            }

            index++;
        }

        ImGui.EndTable();
        ImGui.Spacing();
    }

    private static void DrawSectionHeader(string title)
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        DrawColoredText(SectionHeaderColor, title);
    }

    private static void DrawHintText(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, HintColor);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    private static void DrawColoredText(Vector4 color, string text)
    {
        // TextColored takes the color as an in-parameter; pass the local copy.
        ImGui.TextColored(in color, text);
    }
}
