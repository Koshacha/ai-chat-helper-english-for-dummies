using System.Collections.Concurrent;
using System.Numerics;
using AiChatHelper.Llm;
using AiChatHelper.Localization;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AiChatHelper.Windows;

/// <summary>
/// Compact always-available quick-translate HUD widget. It only uses Translate mode and keeps the
/// result collapsed until a response arrives. Requests run through the same Plugin.SendAsync path
/// as the main window, so prompts, character facts and chat context are shared.
/// </summary>
public sealed class MiniBarWindow : Window, IDisposable
{
    private const string WindowClassId = "###AiChatHelperMiniBar";

    private const int MaxInputLength = 2000;
    private const long CopyFeedbackMilliseconds = 1500;
    private const long AutoHideDelayMilliseconds = 1000;
    private const long ResultLifetimeMilliseconds = 15000;
    private const float InputWidth = 260f;
    private const float ResultBarThickness = 2f;

    private const ImGuiWindowFlags BaseFlags =
        ImGuiWindowFlags.NoTitleBar
        | ImGuiWindowFlags.AlwaysAutoResize
        | ImGuiWindowFlags.NoScrollbar
        | ImGuiWindowFlags.NoCollapse;

    private static readonly Vector4 TranslateAccent = new(0.45f, 0.74f, 1.00f, 1f);
    private static readonly Vector4 ErrorColor = new(1.00f, 0.42f, 0.42f, 1f);
    private static readonly Vector4 FallbackColor = new(0.95f, 0.78f, 0.45f, 1f);
    private static readonly Vector4 CopiedButton = new(0.20f, 0.52f, 0.30f, 1f);
    private static readonly Vector4 CopiedButtonHovered = new(0.24f, 0.60f, 0.35f, 1f);
    private static readonly Vector4 CopiedButtonActive = new(0.17f, 0.45f, 0.26f, 1f);
    private static readonly Vector4 ResultBarTrack = new(0f, 0f, 0f, 0.35f);

    private readonly Plugin plugin;
    private readonly ConcurrentQueue<AssistantResult> completions = new();

    private string inputText = string.Empty;
    private bool isBusy;
    private AssistantResult? result;
    private string? copiedKey;
    private long copiedUntil;
    private long? hideResultAt;
    private long? resultExpiresAt;
    private bool autoCollapsed;
    private volatile bool disposed;

    public MiniBarWindow(Plugin plugin)
        : base(BuildWindowTitle(plugin.Localization.MiniBarWindowTitle))
    {
        this.plugin = plugin;

        Flags = BuildFlags();
        // Visibility is driven by Plugin from Configuration.ShowMiniBar and the in-world check.
        IsOpen = false;
        DisableWindowSounds = true;
        RespectCloseHotkey = false;
    }

    public override void Update()
    {
        // Refresh the flags from settings so locking or unlocking the position applies immediately.
        Flags = BuildFlags();
        ApplyBackgroundOpacity();
        RefreshTitle(plugin.Localization);
    }

    public override void Draw()
    {
        if (disposed)
        {
            return;
        }

        Flags = BuildFlags();
        ApplyBackgroundOpacity();
        var texts = plugin.Localization;
        RefreshTitle(texts);

        // The bundled font covers Cyrillic, so Russian input remains readable in the mini bar.
        using var fontScope = plugin.UiFont.Push();
        DrainCompletions();
        MaybeAutoHideResult();
        MaybeExpireResult();

        if (IsCollapsed)
        {
            var buttonSize = new Vector2(ImGui.GetFrameHeight(), ImGui.GetFrameHeight());
            DrawCollapseButton(texts, collapsed: true, buttonSize);
            return;
        }

        DrawInputRow(texts);
        DrawResult(texts);
        DrawResultTimerBar();
    }

    internal void RefreshTitle(ILocalization texts) => WindowName = BuildWindowTitle(texts.MiniBarWindowTitle);

    /// <summary>
    /// Effective collapsed state: the persisted manual choice OR the transient cutscene auto-collapse.
    /// </summary>
    internal bool IsCollapsed => plugin.Configuration.MiniBarCollapsed || autoCollapsed;

    internal bool IsAutoCollapsed => autoCollapsed;

    /// <summary>
    /// Sets the transient cutscene auto-collapse without touching the saved manual preference.
    /// </summary>
    internal void SetAutoCollapsed(bool value) => autoCollapsed = value;

    private static string BuildWindowTitle(string title) => title + WindowClassId;

    public void Dispose()
    {
        autoCollapsed = false;
        disposed = true;
    }

    private ImGuiWindowFlags BuildFlags() =>
        BaseFlags | (plugin.Configuration.LockMiniBarPosition ? ImGuiWindowFlags.NoMove : 0);

    /// <summary>
    /// Applies the focused or unfocused background opacity every frame so focus changes, setting
    /// changes, collapse and cutscene auto-collapse all take effect live. Only the window background
    /// alpha is affected; text, input and controls keep their own colors.
    /// </summary>
    private void ApplyBackgroundOpacity()
    {
        var config = plugin.Configuration;
        var opacity = IsFocused
            ? Configuration.NormalizeMiniBarOpacity(
                config.MiniBarFocusedOpacity,
                Configuration.DefaultMiniBarFocusedOpacity)
            : Configuration.NormalizeMiniBarOpacity(
                config.MiniBarUnfocusedOpacity,
                Configuration.DefaultMiniBarUnfocusedOpacity);
        BgAlpha = opacity;
    }

    private void DrainCompletions()
    {
        while (completions.TryDequeue(out var outcome))
        {
            isBusy = false;
            result = outcome;
            copiedKey = null;
            hideResultAt = null;
            // The lifetime starts when the result becomes available on the UI thread, not at Submit.
            resultExpiresAt = Environment.TickCount64 + ResultLifetimeMilliseconds;

            if (outcome.IsError)
            {
                Plugin.Log.Warning(
                    "AI Chat Helper mini bar request returned an error: {Error}",
                    outcome.Error ?? plugin.Localization.UnknownError);
            }
        }
    }

    private void MaybeExpireResult()
    {
        if (result is null || resultExpiresAt is null)
        {
            return;
        }

        if (Environment.TickCount64 >= resultExpiresAt.Value)
        {
            ClearResult();
        }
    }

    private void MaybeAutoHideResult()
    {
        if (result is null || hideResultAt is null)
        {
            return;
        }

        if (!plugin.Configuration.AutoHideResultAfterCopy)
        {
            hideResultAt = null;
            return;
        }

        if (Environment.TickCount64 >= hideResultAt.Value)
        {
            ClearResult();
        }
    }

    private void DrawInputRow(ILocalization texts)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var inputWidth = InputWidth * scale;
        var buttonSize = new Vector2(ImGui.GetFrameHeight(), ImGui.GetFrameHeight());

        if (DrawCollapseButton(texts, collapsed: false, buttonSize))
        {
            return;
        }

        ImGui.SameLine();

        ImGui.SetNextItemWidth(inputWidth);
        var enterPressed = ImGui.InputTextWithHint(
            "##MiniTranslateInput",
            texts.MiniBarInputHint,
            ref inputText,
            MaxInputLength,
            ImGuiInputTextFlags.EnterReturnsTrue);

        ImGui.SameLine();

        // Enable state is computed after the input was drawn so it reflects the text typed this frame.
        var canSend = !isBusy && !string.IsNullOrWhiteSpace(inputText);
        var buttonClicked = DrawIconButton(
            "##MiniTranslateButton",
            isBusy ? FontAwesomeIcon.Spinner : FontAwesomeIcon.WandMagicSparkles,
            buttonSize,
            isBusy ? texts.MiniBarTranslatingTooltip : texts.MiniBarTranslateTooltip,
            disabled: !canSend);

        if (canSend && (enterPressed || buttonClicked))
        {
            Submit();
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

        inputText = string.Empty;
        ClearResult();
        isBusy = true;

        _ = SendRequestAsync(text);
    }

    /// <summary>
    /// Runs the request off the UI thread and publishes the outcome through the completion queue.
    /// Never touches ImGui or window state directly.
    /// </summary>
    private async Task SendRequestAsync(string text)
    {
        AssistantResult outcome;
        try
        {
            // The mini bar is Translate-only and always includes the current context and character facts.
            outcome = await plugin.SendAsync(AssistantMode.Translate, text, ignoreContext: false).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            outcome = AssistantResult.Failure(AssistantMode.Translate, plugin.Localization.RequestCancelled);
        }
        catch (Exception ex)
        {
            if (!disposed)
            {
                Plugin.Log.Error(ex, "AI Chat Helper mini bar request failed unexpectedly.");
            }

            outcome = AssistantResult.Failure(AssistantMode.Translate, plugin.Localization.RequestFailed(ex.Message));
        }

        completions.Enqueue(outcome);
    }

    private void DrawResult(ILocalization texts)
    {
        var current = result;
        if (current is null)
        {
            return;
        }

        var scale = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var frameHeight = ImGui.GetFrameHeight();
        var contentWidth = (InputWidth * scale) + (style.ItemSpacing.X * 2f) + (frameHeight * 2f);

        ImGui.Separator();

        if (current.IsError)
        {
            DrawResultBlock(
                texts,
                "error",
                texts.ErrorLabel,
                current.Error ?? texts.UnknownError,
                ErrorColor,
                showCopy: false,
                showClose: true,
                ErrorColor,
                contentWidth);
            return;
        }

        if (current.IsFallback)
        {
            var fallbackText = current.Variants.Count > 0 ? current.Variants[0].Text : null;
            DrawResultBlock(
                texts,
                "fallback",
                texts.MiniBarRawResponseLabel,
                fallbackText,
                FallbackColor,
                showCopy: true,
                showClose: true,
                textColor: null,
                contentWidth);
            return;
        }

        for (var i = 0; i < current.Variants.Count; i++)
        {
            var variant = current.Variants[i];
            if (i > 0)
            {
                ImGui.Spacing();
            }

            var continueDrawing = DrawResultBlock(
                texts,
                variant.Id,
                GetVariantLabel(variant, texts),
                variant.Text,
                TranslateAccent,
                showCopy: true,
                showClose: i == 0,
                textColor: null,
                contentWidth);

            if (!continueDrawing)
            {
                return;
            }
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

    /// <summary>
    /// Draws one compact result section: a label row with tiny action buttons followed by wrapped text.
    /// Returns false when the close button cleared the result, so the caller stops drawing further sections.
    /// </summary>
    private bool DrawResultBlock(
        ILocalization texts,
        string key,
        string label,
        string? text,
        Vector4 labelColor,
        bool showCopy,
        bool showClose,
        Vector4? textColor,
        float contentWidth)
    {
        var style = ImGui.GetStyle();
        var actionSize = ImGui.GetFrameHeight();
        var startX = ImGui.GetCursorPosX();
        var lineY = ImGui.GetCursorPosY();
        var hasText = !string.IsNullOrEmpty(text);

        ImGui.PushID(key);

        var now = Environment.TickCount64;
        var isCopied = copiedKey == key && now < copiedUntil;
        var copyClicked = false;
        var closeClicked = false;

        // Center the label vertically against the action buttons on the same compact row.
        var labelOffsetY = MathF.Max((actionSize - ImGui.GetTextLineHeight()) * 0.5f, 0f);
        ImGui.SetCursorPos(new Vector2(startX, lineY + labelOffsetY));
        ImGui.TextColored(in labelColor, label);

        var right = startX + contentWidth;
        if (showClose)
        {
            right -= actionSize;
            ImGui.SetCursorPos(new Vector2(right, lineY));
            closeClicked = DrawIconButton(
                "##CloseResult",
                FontAwesomeIcon.Times,
                new Vector2(actionSize, actionSize),
                texts.MiniBarClearResultTooltip);
            right -= style.ItemSpacing.X;
        }

        if (showCopy && hasText)
        {
            right -= actionSize;
            ImGui.SetCursorPos(new Vector2(right, lineY));
            copyClicked = DrawIconButton(
                "##CopyResult",
                isCopied ? FontAwesomeIcon.Check : FontAwesomeIcon.Copy,
                new Vector2(actionSize, actionSize),
                isCopied ? texts.MiniBarCopiedTooltip : texts.MiniBarCopyTooltip,
                highlight: isCopied);
        }

        ImGui.PopID();

        if (closeClicked)
        {
            ClearResult();
            return false;
        }

        if (copyClicked && hasText)
        {
            CopyVariant(key, text!);
        }

        ImGui.SetCursorPos(new Vector2(startX, lineY + actionSize + (style.ItemSpacing.Y * 0.5f)));

        if (!hasText)
        {
            ImGui.TextDisabled(texts.EmptyResponseLabel);
            return true;
        }

        if (textColor is { } color)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, color);
        }

        // AlwaysAutoResize windows expand to fit wrapped text, so wrapping must use the fixed row width.
        ImGui.PushTextWrapPos(startX + contentWidth);
        ImGui.TextWrapped(text!);
        ImGui.PopTextWrapPos();

        if (textColor is not null)
        {
            ImGui.PopStyleColor();
        }

        return true;
    }

    private void CopyVariant(string key, string text)
    {
        ImGui.SetClipboardText(text);

        var now = Environment.TickCount64;
        copiedKey = key;
        copiedUntil = now + CopyFeedbackMilliseconds;
        hideResultAt = plugin.Configuration.AutoHideResultAfterCopy
            ? now + AutoHideDelayMilliseconds
            : null;
        // Copying leaves resultExpiresAt untouched so the 15-second result lifetime keeps running.
    }

    /// <summary>
    /// Clears only the displayed translation result and its transient state. The input field is
    /// intentionally never touched here, so expiry never discards text the user typed meanwhile.
    /// </summary>
    private void ClearResult()
    {
        result = null;
        copiedKey = null;
        hideResultAt = null;
        resultExpiresAt = null;
    }

    private void DrawResultTimerBar()
    {
        if (result is null || resultExpiresAt is null)
        {
            return;
        }

        var remaining = resultExpiresAt.Value - Environment.TickCount64;
        if (remaining <= 0)
        {
            return;
        }

        var progress = Math.Clamp((float)remaining / ResultLifetimeMilliseconds, 0f, 1f);
        var scale = ImGuiHelpers.GlobalScale;
        var barHeight = ResultBarThickness * scale;
        var windowPos = ImGui.GetWindowPos();
        var windowSize = ImGui.GetWindowSize();
        var barMin = new Vector2(windowPos.X, windowPos.Y + windowSize.Y - barHeight);
        var barMax = windowPos + windowSize;

        // Draw through the window draw list so the bar never affects layout or auto-resize.
        var drawList = ImGui.GetWindowDrawList();
        drawList.PushClipRect(windowPos, windowPos + windowSize, true);
        drawList.AddRectFilled(barMin, barMax, ToColor(ResultBarTrack));

        var fillMax = new Vector2(barMin.X + ((barMax.X - barMin.X) * progress), barMax.Y);
        drawList.AddRectFilled(barMin, fillMax, ToColor(TranslateAccent));
        drawList.PopClipRect();
    }

    private static uint ToColor(Vector4 color) => ImGui.ColorConvertFloat4ToU32(color);

    private bool DrawCollapseButton(ILocalization texts, bool collapsed, Vector2 size)
    {
        var clicked = DrawIconButton(
            "##MiniCollapseButton",
            collapsed ? FontAwesomeIcon.AngleRight : FontAwesomeIcon.AngleLeft,
            size,
            collapsed ? texts.MiniBarExpandTooltip : texts.MiniBarCollapseTooltip);

        if (clicked)
        {
            // A manual toggle always wins over any transient cutscene auto-collapse and is persisted.
            var wasCollapsed = IsCollapsed;
            autoCollapsed = false;
            plugin.Configuration.MiniBarCollapsed = !wasCollapsed;
            plugin.Configuration.Save();
            plugin.NotifyMiniBarManualToggle();
        }

        return clicked;
    }

    private bool DrawIconButton(
        string id,
        FontAwesomeIcon icon,
        Vector2 size,
        string tooltip,
        bool disabled = false,
        bool highlight = false)
    {
        if (disabled)
        {
            ImGui.BeginDisabled();
        }

        if (highlight)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, CopiedButton);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, CopiedButtonHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, CopiedButtonActive);
        }

        bool clicked;
        using (plugin.IconFont.Push())
        {
            clicked = ImGui.Button($"{icon.ToIconString()}{id}", size);
        }

        var hovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);

        if (highlight)
        {
            ImGui.PopStyleColor(3);
        }

        if (disabled)
        {
            ImGui.EndDisabled();
        }

        if (hovered)
        {
            ImGui.SetTooltip(tooltip);
        }

        return clicked;
    }
}
