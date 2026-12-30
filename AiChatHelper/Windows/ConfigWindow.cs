using System.Numerics;
using AiChatHelper.Chat;
using AiChatHelper.Llm;
using AiChatHelper.Localization;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AiChatHelper.Windows;

/// <summary>
/// Settings window. Every change is saved immediately; there is no separate apply step.
/// </summary>
public sealed class ConfigWindow : Window, IDisposable
{
    private const string WindowClassId = "###AiChatHelperConfig";

    private const int UrlMaxLength = 512;
    private const int ApiKeyMaxLength = 512;
    private const int ModelMaxLength = 256;
    private const int CharacterFactsMaxLength = 4000;
    private const int PromptMaxLength = 16000;
    private const int VariantNameMaxLength = 128;
    private const int VariantDescriptionMaxLength = 1000;

    private const float TemperatureSliderWidth = 220f;
    private const float MiniBarOpacitySliderWidth = 220f;
    private const float CharacterFactsHeight = 96f;
    private const float PromptEditorHeight = 150f;
    private const float VariantDescriptionHeight = 72f;

    private static readonly Vector4 SectionHeaderColor = new(0.48f, 0.74f, 1.00f, 1f);
    private static readonly Vector4 ErrorColor = new(1.00f, 0.42f, 0.42f, 1f);
    private static readonly Vector4 HintColor = new(0.66f, 0.68f, 0.72f, 1f);

    private readonly Plugin plugin;
    private volatile bool disposed;

    public ConfigWindow(Plugin plugin)
        : base(BuildWindowTitle(plugin.Localization.ConfigWindowTitle))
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

        var texts = plugin.Localization;
        RefreshTitle(texts);

        // The bundled font covers Cyrillic, so custom prompts and facts may contain Russian text.
        using var fontScope = plugin.UiFont.Push();
        var config = plugin.Configuration;

        ImGui.TextDisabled(texts.SettingsSavedNote);

        DrawLanguage(config, texts);

        // The language may have changed in DrawLanguage; refresh the rest of the window right away.
        texts = plugin.Localization;
        RefreshTitle(texts);

        DrawApiSettings(config, texts);
        DrawCharacterFacts(config, texts);
        DrawPrompts(config, texts);
        DrawTranslationVariants(config, texts);
        DrawMiniBar(plugin, texts);
        DrawChatChannels(config, texts);
    }

    internal void RefreshTitle(ILocalization texts) => WindowName = BuildWindowTitle(texts.ConfigWindowTitle);

    private static string BuildWindowTitle(string title) => title + WindowClassId;

    public void Dispose()
    {
        disposed = true;
    }

    private void DrawLanguage(Configuration config, ILocalization texts)
    {
        DrawSectionHeader(texts.LanguageSection);
        ImGui.Text(texts.InterfaceLanguageLabel);
        LanguageFlagSelector.Draw(texts, config.Language, plugin.SetLanguage);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(
            config.Language == UiLanguage.Russian ? texts.RussianLanguageName : texts.EnglishLanguageName);
        ImGui.TextDisabled(texts.LanguageChangeHint);
        ImGui.Spacing();
    }

    private static void DrawApiSettings(Configuration config, ILocalization texts)
    {
        DrawSectionHeader(texts.ApiSettingsSection);

        var selectedPreset = ApiEndpointPresets.FindById(config.EndpointPreset);
        if (ImGui.BeginCombo(texts.ApiPresetLabel, GetPresetLabel(selectedPreset, texts)))
        {
            foreach (var preset in ApiEndpointPresets.All)
            {
                var isSelected = preset.Id == selectedPreset.Id;
                var presetLabel = GetPresetLabel(preset, texts);
                if (ImGui.Selectable($"{presetLabel}##EndpointPreset_{preset.Id}", isSelected))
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

        ImGui.TextDisabled(texts.ApiPresetHint);
        ImGui.Spacing();

        // Values below are read after the preset combo so a preset picked this frame is shown immediately.
        var endpoint = config.ApiEndpoint;
        if (ImGui.InputText(texts.ApiEndpointUrlLabel, ref endpoint, UrlMaxLength))
        {
            config.ApiEndpoint = endpoint;
            config.EndpointPreset = ApiEndpointPresets.CustomId;
            config.Save();
        }

        if (EndpointResolver.TryResolveStatus(config.ApiEndpoint, out var resolvedUri, out var endpointError))
        {
            ImGui.TextDisabled(texts.RequestsGoTo(resolvedUri!.ToString()));
        }
        else
        {
            DrawColoredText(ErrorColor, EndpointResolver.GetErrorMessage(endpointError, texts));
        }

        ImGui.Spacing();

        var apiKey = config.ApiKey;
        if (ImGui.InputText(texts.ApiKeyLabel, ref apiKey, ApiKeyMaxLength, ImGuiInputTextFlags.Password))
        {
            config.ApiKey = apiKey;
            config.Save();
        }

        var modelName = config.ModelName;
        if (ImGui.InputText(texts.ModelNameLabel, ref modelName, ModelMaxLength))
        {
            config.ModelName = modelName;
            config.Save();
        }

        var temperature = config.Temperature;
        ImGui.SetNextItemWidth(TemperatureSliderWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.SliderFloat(
                texts.TemperatureLabel,
                ref temperature,
                Configuration.MinTemperature,
                Configuration.MaxTemperature,
                "%.2f"))
        {
            config.Temperature = Math.Clamp(temperature, Configuration.MinTemperature, Configuration.MaxTemperature);
            config.Save();
        }

        ImGui.TextDisabled(texts.TemperatureHint);
        ImGui.Spacing();
    }

    private static string GetPresetLabel(ApiEndpointPreset preset, ILocalization texts) =>
        preset.Id == ApiEndpointPresets.CustomId ? texts.CustomPresetLabel : preset.Label;

    private static void DrawCharacterFacts(Configuration config, ILocalization texts)
    {
        DrawSectionHeader(texts.CharacterFactsSection);
        ImGui.TextWrapped(texts.CharacterFactsDescription);
        ImGui.Spacing();

        var facts = config.CharacterFacts ?? string.Empty;
        if (facts.Length == 0)
        {
            // Visible placeholder example, shown only while the field is empty. It is never saved as a value.
            DrawHintText(texts.CharacterFactsExampleHint);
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

    private static void DrawPrompts(Configuration config, ILocalization texts)
    {
        DrawSectionHeader(texts.PromptsSection);
        ImGui.TextWrapped(texts.PromptsHint);
        ImGui.Spacing();

        DrawPromptEditor(
            config,
            texts.TranslateSystemPromptLabel,
            "##TranslateSystemPrompt",
            config.TranslateSystemPrompt,
            DefaultPrompts.TranslateSystem,
            static (target, value) => target.TranslateSystemPrompt = value,
            texts.ResetToDefaultButton);

        DrawPromptEditor(
            config,
            texts.AskSystemPromptLabel,
            "##AskSystemPrompt",
            config.AskSystemPrompt,
            DefaultPrompts.AskSystem,
            static (target, value) => target.AskSystemPrompt = value,
            texts.ResetToDefaultButton);
    }

    private static void DrawPromptEditor(
        Configuration config,
        string label,
        string fieldLabel,
        string currentValue,
        string defaultValue,
        Action<Configuration, string> apply,
        string resetLabel)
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

        if (ImGui.Button(resetLabel))
        {
            apply(config, defaultValue);
            config.Save();
        }

        ImGui.PopID();
        ImGui.Spacing();
    }

    private static void DrawTranslationVariants(Configuration config, ILocalization texts)
    {
        DrawSectionHeader(texts.TranslationVariantsSection);
        ImGui.TextWrapped(texts.TranslationVariantsDescription);
        ImGui.Spacing();

        // Normalize guarantees a non-null list, but be defensive if called before Normalize.
        config.TranslationVariants ??= Configuration.CreateDefaultTranslationVariants();

        TranslationVariant? removeTarget = null;
        foreach (var variant in config.TranslationVariants)
        {
            if (variant is null)
            {
                continue;
            }

            // Stable per-variant ID scoped by the internal variant ID, so renaming the label does
            // not reset ImGui widget state.
            ImGui.PushID(variant.Id);

            var label = variant.Label ?? string.Empty;
            if (ImGui.InputText(texts.VariantNameLabel, ref label, VariantNameMaxLength))
            {
                variant.Label = label;
                config.Save();
            }

            ImGui.Text(texts.VariantDescriptionLabel);
            var description = variant.Description ?? string.Empty;
            var height = VariantDescriptionHeight * ImGuiHelpers.GlobalScale;
            if (ImGui.InputTextMultiline(
                    "##VariantDescription",
                    ref description,
                    VariantDescriptionMaxLength,
                    new Vector2(-1f, height)))
            {
                variant.Description = description;
                config.Save();
            }

            if (ImGui.Button(texts.RemoveVariantButton))
            {
                // Defer removal until after the iteration finishes.
                removeTarget = variant;
            }

            ImGui.PopID();
            ImGui.Spacing();
        }

        if (removeTarget is not null)
        {
            config.TranslationVariants.Remove(removeTarget);
            config.Save();
        }

        var canAdd = config.TranslationVariants.Count < Configuration.MaxExtraVariants;
        ImGui.BeginDisabled(!canAdd);
        if (ImGui.Button(texts.AddVariantButton) && canAdd)
        {
            var id = Configuration.CreateUniqueVariantId(config.TranslationVariants, out var number);
            config.TranslationVariants.Add(new TranslationVariant
            {
                Id = id,
                Label = texts.VariantDefaultName(number),
                Description = string.Empty,
            });
            config.Save();
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.TextDisabled(texts.TranslationVariantsLimitHint(Configuration.MaxExtraVariants));
        ImGui.Spacing();
    }

    private static void DrawMiniBar(Plugin plugin, ILocalization texts)
    {
        var config = plugin.Configuration;
        DrawSectionHeader(texts.MiniBarSection);
        ImGui.TextWrapped(texts.MiniBarDescription);
        ImGui.Spacing();

        var show = config.ShowMiniBar;
        if (ImGui.Checkbox(texts.ShowMiniBarLabel, ref show))
        {
            plugin.SetMiniBarVisible(show);
        }

        var locked = config.LockMiniBarPosition;
        if (ImGui.Checkbox(texts.LockMiniBarPositionLabel, ref locked))
        {
            config.LockMiniBarPosition = locked;
            config.Save();
        }

        var autoHide = config.AutoHideResultAfterCopy;
        if (ImGui.Checkbox(texts.AutoHideResultAfterCopyLabel, ref autoHide))
        {
            config.AutoHideResultAfterCopy = autoHide;
            config.Save();
        }

        var autoCollapse = config.AutoCollapseMiniBarInCutscene;
        if (ImGui.Checkbox(texts.AutoCollapseMiniBarInCutsceneLabel, ref autoCollapse))
        {
            plugin.SetAutoCollapseMiniBarInCutscene(autoCollapse);
        }

        DrawHintText(texts.AutoCollapseMiniBarInCutsceneHint);

        var focusedOpacity = config.MiniBarFocusedOpacity * 100f;
        ImGui.SetNextItemWidth(MiniBarOpacitySliderWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.SliderFloat(
                texts.MiniBarFocusedOpacityLabel,
                ref focusedOpacity,
                Configuration.MinMiniBarOpacity * 100f,
                Configuration.MaxMiniBarOpacity * 100f,
                "%.0f%%"))
        {
            config.MiniBarFocusedOpacity = Configuration.NormalizeMiniBarOpacity(
                focusedOpacity / 100f,
                Configuration.DefaultMiniBarFocusedOpacity);
            config.Save();
        }

        var unfocusedOpacity = config.MiniBarUnfocusedOpacity * 100f;
        ImGui.SetNextItemWidth(MiniBarOpacitySliderWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.SliderFloat(
                texts.MiniBarUnfocusedOpacityLabel,
                ref unfocusedOpacity,
                Configuration.MinMiniBarOpacity * 100f,
                Configuration.MaxMiniBarOpacity * 100f,
                "%.0f%%"))
        {
            config.MiniBarUnfocusedOpacity = Configuration.NormalizeMiniBarOpacity(
                unfocusedOpacity / 100f,
                Configuration.DefaultMiniBarUnfocusedOpacity);
            config.Save();
        }

        DrawHintText(texts.MiniBarOpacityHint);
        ImGui.TextDisabled(texts.MiniBarDragHint);
        ImGui.Spacing();
    }

    private static void DrawChatChannels(Configuration config, ILocalization texts)
    {
        DrawSectionHeader(texts.ChatChannelsSection);
        ImGui.TextWrapped(texts.ChatChannelsDescription);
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
            if (ImGui.Checkbox($"{option.GetLabel(texts)}##Channel_{option.Type}", ref enabled))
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
