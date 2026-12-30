using System.Collections.Concurrent;
using System.Numerics;
using AiChatHelper.Chat;
using AiChatHelper.Llm;
using AiChatHelper.Localization;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AiChatHelper.Windows;

/// <summary>
/// Main interaction window: chat context controls, the in-memory request history and the message
/// input area. History lives only for the lifetime of the window and is never persisted.
/// </summary>
public sealed class MainWindow : Window, IDisposable
{
    private const string WindowClassId = "###AiChatHelperMain";

    private const int MaxInputLength = 2000;
    private const long CopyFeedbackMilliseconds = 1500;
    private const float MinHistoryHeight = 140f;
    private const float HistoryHintTopPadding = 24f;
    private const float MinToggleButtonWidth = 90f;
    private const float MinSendButtonWidth = 72f;
    private const float MinInputWidth = 120f;
    private const float MinCopyButtonWidth = 64f;
    private const float CardPaddingX = 10f;
    private const float CardPaddingY = 8f;
    private const float EstimatedInputAreaSpacing = 12f;

    private static readonly Vector4 TranslateAccent = new(0.45f, 0.74f, 1.00f, 1f);
    private static readonly Vector4 AskAccent = new(0.98f, 0.74f, 0.36f, 1f);
    private static readonly Vector4 ErrorColor = new(1.00f, 0.42f, 0.42f, 1f);
    private static readonly Vector4 FallbackColor = new(0.95f, 0.78f, 0.45f, 1f);
    private static readonly Vector4 HintColor = new(0.66f, 0.68f, 0.72f, 1f);
    private static readonly Vector4 ActiveModeButton = new(0.20f, 0.42f, 0.72f, 1f);
    private static readonly Vector4 ActiveModeButtonHovered = new(0.24f, 0.48f, 0.80f, 1f);
    private static readonly Vector4 ActiveModeButtonActive = new(0.16f, 0.36f, 0.64f, 1f);
    private static readonly Vector4 CopiedButton = new(0.20f, 0.52f, 0.30f, 1f);
    private static readonly Vector4 CopiedButtonHovered = new(0.24f, 0.60f, 0.35f, 1f);
    private static readonly Vector4 CopiedButtonActive = new(0.17f, 0.45f, 0.26f, 1f);

    private readonly Plugin plugin;
    private readonly List<HistoryEntry> history = new();
    private readonly ConcurrentQueue<PendingCompletion> completions = new();

    private AssistantMode mode = AssistantMode.Translate;
    private string inputText = string.Empty;
    private bool ignoreChatContext;
    private bool isBusy;
    private int nextEntryId;
    private string? copiedKey;
    private long copiedUntil;
    private bool scrollToBottom;
    private bool focusInput;
    private volatile bool disposed;

    public MainWindow(Plugin plugin)
        : base(BuildWindowTitle(plugin.Localization.MainWindowTitle))
    {
        this.plugin = plugin;

        Size = new Vector2(560, 660);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(460, 500),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void OnOpen()
    {
        focusInput = true;
    }

    public override void Draw()
    {
        if (disposed)
        {
            return;
        }

        var texts = plugin.Localization;
        RefreshTitle(texts);

        // The bundled font covers Cyrillic, so Russian input remains readable in the window.
        using var fontScope = plugin.UiFont.Push();
        DrainCompletions();
        DrawTopBar(texts);
        ImGui.Separator();
        DrawHistory(texts);
        DrawInputArea(texts);
    }

    internal void RefreshTitle(ILocalization texts) => WindowName = BuildWindowTitle(texts.MainWindowTitle);

    private static string BuildWindowTitle(string title) => title + WindowClassId;

    public void Dispose()
    {
        disposed = true;
    }

    private void DrainCompletions()
    {
        while (completions.TryDequeue(out var completion))
        {
            completion.Entry.Result = completion.Result;
            completion.Entry.IsPending = false;
            isBusy = false;
            scrollToBottom = true;

            if (completion.Result.IsError)
            {
                Plugin.Log.Warning(
                    "AI Chat Helper request returned an error: {Error}",
                    completion.Result.Error ?? plugin.Localization.UnknownError);
            }
        }
    }

    private void DrawTopBar(ILocalization texts)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(texts.ContextStatus(plugin.ContextBuffer.Count, ChatContextBuffer.Capacity));
        ImGui.SameLine();

        if (ImGui.Button(texts.ClearContext))
        {
            plugin.ContextBuffer.Clear();
        }

        ImGui.SameLine();
        var showMiniBar = plugin.Configuration.ShowMiniBar;
        if (showMiniBar)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, ActiveModeButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, ActiveModeButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, ActiveModeButtonActive);
        }

        if (ImGui.Button(texts.MiniBarButton))
        {
            plugin.ToggleMiniBar();
        }

        if (showMiniBar)
        {
            ImGui.PopStyleColor(3);
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip(texts.MiniBarTooltip);
        }

        ImGui.SameLine();
        if (ImGui.Button(texts.SettingsButton))
        {
            plugin.ToggleConfigUi();
        }
    }

    private void DrawHistory(ILocalization texts)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        // Reserve room for the mode toggle, checkbox, input row and status line below the history,
        // including their spacing and a little slack so the outer window does not start scrolling.
        var reserve = (ImGui.GetFrameHeight() * 3f)
                      + (ImGui.GetTextLineHeight() * 2f)
                      + (style.ItemSpacing.Y * 6f)
                      + (EstimatedInputAreaSpacing * scale);
        var historyHeight = MathF.Max(ImGui.GetContentRegionAvail().Y - reserve, MinHistoryHeight * scale);

        ImGui.BeginChild("##History", new Vector2(0f, historyHeight), true);
        if (history.Count == 0)
        {
            DrawEmptyHistoryHint(scale, texts);
        }
        else
        {
            foreach (var entry in history)
            {
                if (entry.IsUser)
                {
                    DrawUserEntry(entry, texts);
                }
                else
                {
                    DrawAssistantEntry(entry, texts);
                }
            }
        }

        if (scrollToBottom)
        {
            ImGui.SetScrollHereY(1.0f);
            scrollToBottom = false;
        }

        ImGui.EndChild();
    }

    private static void DrawEmptyHistoryHint(float scale, ILocalization texts)
    {
        ImGui.Dummy(new Vector2(0f, HistoryHintTopPadding * scale));
        ImGui.TextDisabled(texts.NoMessagesYet);
        ImGui.Spacing();

        ImGui.PushStyleColor(ImGuiCol.Text, HintColor);
        ImGui.TextWrapped(texts.EmptyHistoryDescription);
        ImGui.Spacing();
        ImGui.TextWrapped(texts.EmptyHistoryFooter);
        ImGui.PopStyleColor();
    }

    private static void DrawUserEntry(HistoryEntry entry, ILocalization texts)
    {
        var isAsk = entry.Mode == AssistantMode.Ask;
        var label = isAsk ? texts.AskTag : texts.TranslateTag;
        var accent = isAsk ? AskAccent : TranslateAccent;

        DrawColoredText(accent, label);
        ImGui.SameLine();
        ImGui.TextWrapped(entry.Text);
        ImGui.Spacing();
    }

    private void DrawAssistantEntry(HistoryEntry entry, ILocalization texts)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var cardWidth = ImGui.GetContentRegionAvail().X;
        var tableFlags = ImGuiTableFlags.Borders | ImGuiTableFlags.SizingStretchSame;

        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(CardPaddingX, CardPaddingY) * scale);
        if (ImGui.BeginTable($"##AnswerCard{entry.Id}", 1, tableFlags, new Vector2(cardWidth, 0f)))
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            DrawAssistantBody(entry, texts);
            ImGui.EndTable();
        }

        ImGui.PopStyleVar();
        ImGui.Spacing();
    }

    private void DrawAssistantBody(HistoryEntry entry, ILocalization texts)
    {
        if (entry.IsPending)
        {
            ImGui.TextDisabled(texts.Thinking);
            return;
        }

        var result = entry.Result;
        if (result is null)
        {
            ImGui.TextDisabled(texts.NoResponse);
            return;
        }

        if (result.IsError)
        {
            DrawColoredText(ErrorColor, texts.ErrorLabel);
            ImGui.TextWrapped(result.Error ?? texts.UnknownError);
            return;
        }

        if (entry.Mode == AssistantMode.Translate)
        {
            if (result.IsFallback)
            {
                var fallbackText = result.Variants.Count > 0 ? result.Variants[0].Text : null;
                DrawCopyableSection(
                    texts,
                    entry.Id,
                    texts.RawResponseJsonFallback,
                    ":fallback",
                    fallbackText,
                    FallbackColor);
            }
            else
            {
                for (var i = 0; i < result.Variants.Count; i++)
                {
                    var variant = result.Variants[i];
                    if (i > 0)
                    {
                        ImGui.Separator();
                    }

                    DrawCopyableSection(
                        texts,
                        entry.Id,
                        GetVariantLabel(variant, texts),
                        $":{variant.Id}",
                        variant.Text,
                        TranslateAccent);
                }
            }
        }
        else
        {
            DrawCopyableSection(texts, entry.Id, label: null, ":answer", result.Text, AskAccent);
        }
    }

    private static string GetVariantLabel(TranslationVariantResult variant, ILocalization texts)
    {
        // Natural is a built-in label, so it follows the active UI language even for older results.
        if (string.Equals(
                variant.Id,
                Configuration.NaturalVariantId,
                StringComparison.OrdinalIgnoreCase))
        {
            return texts.NaturalLabel;
        }

        return !string.IsNullOrWhiteSpace(variant.Label)
            ? variant.Label
            : texts.VariantFallbackLabel;
    }

    private void DrawCopyableSection(
        ILocalization texts,
        int entryId,
        string? label,
        string keySuffix,
        string? text,
        Vector4 labelColor)
    {
        if (label is not null)
        {
            DrawColoredText(labelColor, label);
        }

        var value = text ?? string.Empty;
        if (value.Length == 0)
        {
            ImGui.TextDisabled(texts.EmptyResponseLabel);
            return;
        }

        ImGui.TextWrapped(value);
        DrawCopyButton(texts, entryId, keySuffix, value);
    }

    private void DrawCopyButton(ILocalization texts, int entryId, string keySuffix, string text)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var key = $"{entryId}:{keySuffix}";
        var isCopied = copiedKey == key && Environment.TickCount64 < copiedUntil;
        var label = isCopied ? texts.CopiedButton : texts.CopyButton;

        var textWidth = MathF.Max(
            ImGui.CalcTextSize(texts.CopyButton).X,
            ImGui.CalcTextSize(texts.CopiedButton).X);
        var buttonWidth = MathF.Max(textWidth, MinCopyButtonWidth * scale) + (ImGui.GetStyle().FramePadding.X * 2f);

        if (isCopied)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, CopiedButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, CopiedButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, CopiedButtonActive);
        }

        ImGui.PushID(key);
        if (ImGui.Button(label, new Vector2(buttonWidth, 0f)))
        {
            ImGui.SetClipboardText(text);
            copiedKey = key;
            copiedUntil = Environment.TickCount64 + CopyFeedbackMilliseconds;
        }
        ImGui.PopID();

        if (isCopied)
        {
            ImGui.PopStyleColor(3);
        }
    }

    private void DrawInputArea(ILocalization texts)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();

        DrawModeToggle(texts, style, scale);
        ImGui.Checkbox(texts.IgnoreChatContext, ref ignoreChatContext);
        DrawInputRow(texts, style, scale);
        DrawStatusLine(texts);
    }

    private void DrawModeToggle(ILocalization texts, ImGuiStylePtr style, float scale)
    {
        var spacing = style.ItemSpacing.X;
        var availableWidth = ImGui.GetContentRegionAvail().X;
        var buttonWidth = MathF.Max((availableWidth - spacing) * 0.5f, MinToggleButtonWidth * scale);

        // "###..." keeps the visible label while giving the mode buttons IDs distinct from the submit button.
        DrawModeButton(AssistantMode.Translate, $"{texts.TranslateButton}###ModeTranslate", buttonWidth);
        ImGui.SameLine();
        DrawModeButton(AssistantMode.Ask, $"{texts.AskButton}###ModeAsk", buttonWidth);
    }

    private void DrawModeButton(AssistantMode buttonMode, string label, float width)
    {
        var isActive = mode == buttonMode;
        if (isActive)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, ActiveModeButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, ActiveModeButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, ActiveModeButtonActive);
        }

        if (ImGui.Button(label, new Vector2(width, 0f)) && !isActive)
        {
            mode = buttonMode;
        }

        if (isActive)
        {
            ImGui.PopStyleColor(3);
        }
    }

    private void DrawInputRow(ILocalization texts, ImGuiStylePtr style, float scale)
    {
        var isTranslate = mode == AssistantMode.Translate;
        var hint = isTranslate ? texts.TranslateInputHint : texts.AskInputHint;
        var sendLabel = isTranslate ? texts.TranslateButton : texts.AskButton;

        var sendWidth = MathF.Max(ImGui.CalcTextSize(texts.TranslateButton).X, MinSendButtonWidth * scale)
                        + (style.FramePadding.X * 2f);
        var spacing = style.ItemSpacing.X;
        var inputWidth = MathF.Max(ImGui.GetContentRegionAvail().X - sendWidth - spacing, MinInputWidth * scale);

        ImGui.SetNextItemWidth(inputWidth);
        if (focusInput)
        {
            ImGui.SetKeyboardFocusHere();
            focusInput = false;
        }

        var enterPressed = ImGui.InputTextWithHint(
            "##MessageInput",
            hint,
            ref inputText,
            MaxInputLength,
            ImGuiInputTextFlags.EnterReturnsTrue);

        ImGui.SameLine();

        // Enable state is computed after the input was drawn so it reflects the text typed this frame.
        var canSend = !isBusy && !string.IsNullOrWhiteSpace(inputText);
        var sendClicked = false;
        ImGui.BeginDisabled(!canSend);
        if (ImGui.Button(sendLabel, new Vector2(sendWidth, 0f)))
        {
            sendClicked = true;
        }
        ImGui.EndDisabled();

        if ((enterPressed && !ImGui.GetIO().KeyShift) || sendClicked)
        {
            Submit();
        }
    }

    private void DrawStatusLine(ILocalization texts)
    {
        if (isBusy)
        {
            DrawColoredText(TranslateAccent, texts.Thinking);
        }
        else
        {
            ImGui.TextDisabled(texts.EnterToSend);
        }
    }

    private void Submit()
    {
        if (isBusy)
        {
            return;
        }

        var text = inputText.Trim();
        if (text.Length == 0)
        {
            return;
        }

        // Capture the mode and context toggle at submit time so later UI changes cannot affect this request.
        var requestMode = mode;
        var ignoreContext = ignoreChatContext;

        var userEntry = new HistoryEntry
        {
            Id = nextEntryId++,
            IsUser = true,
            Mode = requestMode,
            Text = text,
        };
        var pendingEntry = new HistoryEntry
        {
            Id = nextEntryId++,
            IsUser = false,
            Mode = requestMode,
            IsPending = true,
        };

        history.Add(userEntry);
        history.Add(pendingEntry);
        inputText = string.Empty;
        isBusy = true;
        scrollToBottom = true;

        _ = SendRequestAsync(pendingEntry, requestMode, text, ignoreContext);
    }

    /// <summary>
    /// Runs the request off the UI thread and publishes the outcome through the completion queue.
    /// Never touches ImGui or history state directly.
    /// </summary>
    private async Task SendRequestAsync(HistoryEntry pending, AssistantMode requestMode, string text, bool ignoreContext)
    {
        AssistantResult result;
        try
        {
            result = await plugin.SendAsync(requestMode, text, ignoreContext).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = AssistantResult.Failure(requestMode, plugin.Localization.RequestCancelled);
        }
        catch (Exception ex)
        {
            if (!disposed)
            {
                Plugin.Log.Error(ex, "AI Chat Helper request failed unexpectedly.");
            }

            result = AssistantResult.Failure(requestMode, plugin.Localization.RequestFailed(ex.Message));
        }

        completions.Enqueue(new PendingCompletion(pending, result));
    }

    private static void DrawColoredText(Vector4 color, string text)
    {
        // TextColored takes the color as an in-parameter; pass a local copy.
        ImGui.TextColored(in color, text);
    }

    private sealed class HistoryEntry
    {
        public int Id { get; init; }

        public bool IsUser { get; init; }

        public AssistantMode Mode { get; init; }

        public string Text { get; init; } = string.Empty;

        public bool IsPending { get; set; }

        public AssistantResult? Result { get; set; }
    }

    private sealed record PendingCompletion(HistoryEntry Entry, AssistantResult Result);
}
