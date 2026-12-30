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

    // Movement is implemented by the custom anchored drag logic, so ImGui's built-in
    // window dragging must stay disabled to avoid double movement.
    private const ImGuiWindowFlags BaseFlags =
        ImGuiWindowFlags.NoTitleBar
        | ImGuiWindowFlags.AlwaysAutoResize
        | ImGuiWindowFlags.NoScrollbar
        | ImGuiWindowFlags.NoCollapse
        | ImGuiWindowFlags.NoMove;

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

    // Adaptive layout state. The anchor offset is measured from the viewport edge
    // corresponding to the active quadrant, so viewport resizes keep the same edge.
    private bool hasAnchor;
    private bool resultsAbove;
    private bool buttonOnRight;
    private Vector2 anchorOffset;
    private bool isDragging;
    private Vector2 lastDragMousePos;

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

    public override void PreDraw()
    {
        if (disposed)
        {
            return;
        }

        Flags = BuildFlags();
        RefreshTitle(plugin.Localization);

        // Update result state and measure layout before Begin so explicit size and anchored
        // positioning are applied in the same frame as result/expiry/collapse changes.
        using var fontScope = plugin.UiFont.Push();
        DrainCompletions();
        MaybeAutoHideResult();
        MaybeExpireResult();
        UpdateAdaptiveLayout();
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

        var windowPos = ImGui.GetWindowPos();
        var windowSize = ImGui.GetWindowSize();
        if (!hasAnchor)
        {
            // Initial classification uses the window's actual position on first appearance.
            var viewport = ImGui.GetMainViewport();
            ClassifyQuadrant(windowPos, windowSize, viewport);
            SetAnchorFromRect(windowPos, windowSize, viewport);
            hasAnchor = true;
        }

        if (IsCollapsed)
        {
            var buttonSize = new Vector2(ImGui.GetFrameHeight(), ImGui.GetFrameHeight());
            DrawCollapseButton(texts, collapsed: true, buttonSize);
            UpdateDragState();
            return;
        }

        if (resultsAbove)
        {
            if (result is not null)
            {
                DrawResult(texts);
                if (result is not null)
                {
                    DrawSeparator();
                }
            }

            if (DrawInputRow(texts))
            {
                UpdateDragState();
                return;
            }
        }
        else
        {
            if (DrawInputRow(texts))
            {
                UpdateDragState();
                return;
            }

            if (result is not null)
            {
                DrawSeparator();
                DrawResult(texts);
            }
        }

        DrawResultTimerBar();
        UpdateDragState();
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

    private void UpdateAdaptiveLayout()
    {
        var viewport = ImGui.GetMainViewport();
        var desiredSize = MeasureWindowSize(plugin.Localization);
        ImGui.SetNextWindowSize(desiredSize, ImGuiCond.Always);

        if (!hasAnchor)
        {
            // Let ImGui place the window on its first appearance; Draw() classifies the
            // actual rectangle and records the anchor for subsequent frames.
            return;
        }

        if (plugin.Configuration.LockMiniBarPosition)
        {
            isDragging = false;
        }

        if (isDragging)
        {
            var mouse = ImGui.GetMousePos();
            var delta = mouse - lastDragMousePos;
            lastDragMousePos = mouse;

            var anchorPosition = GetAnchorPosition(viewport) + delta;
            var topLeft = ClampToViewport(anchorPosition - (desiredSize * GetPivot()), desiredSize, viewport);

            // Only reclassify in response to actual drag movement, never from
            // programmatic height/width changes while the mouse is merely held down.
            if (delta != Vector2.Zero)
            {
                var center = topLeft + (desiredSize * 0.5f);
                var viewportCenter = viewport.Pos + (viewport.Size * 0.5f);
                resultsAbove = center.Y > viewportCenter.Y;
                buttonOnRight = center.X > viewportCenter.X;
            }

            // Preserve the dragged rectangle and derive the new anchor corner from it.
            SetAnchorFromRect(topLeft, desiredSize, viewport);
            ImGui.SetNextWindowPos(GetAnchorPosition(viewport), ImGuiCond.Always, GetPivot());

            // Consume the release-frame mouse delta before ending the drag so fast
            // flicks and releases still land on the final cursor position.
            if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
            {
                isDragging = false;
            }

            return;
        }

        var pivot = GetPivot();
        var targetAnchor = GetAnchorPosition(viewport);
        var anchoredTopLeft = ClampToViewport(targetAnchor - (desiredSize * pivot), desiredSize, viewport);
        var clampedAnchor = anchoredTopLeft + (desiredSize * pivot);
        ImGui.SetNextWindowPos(clampedAnchor, ImGuiCond.Always, pivot);
    }

    private Vector2 MeasureWindowSize(ILocalization texts)
    {
        var style = ImGui.GetStyle();
        var padding = style.WindowPadding;
        var frameHeight = ImGui.GetFrameHeight();

        if (IsCollapsed)
        {
            var content = MathF.Ceiling(frameHeight);
            return new Vector2(
                MathF.Ceiling(content + (padding.X * 2f)),
                MathF.Ceiling(content + (padding.Y * 2f)));
        }

        var contentWidth = GetContentWidth();
        var spacingY = style.ItemSpacing.Y;
        var contentHeight = frameHeight;
        if (result is not null)
        {
            var resultHeight = MeasureResult(texts, contentWidth, frameHeight, spacingY);
            contentHeight += (spacingY * 2f) + GetSeparatorThickness() + resultHeight;
        }

        // Quantize content so window padding and anchor edges stay pixel-consistent as height changes.
        var quantizedWidth = MathF.Ceiling(contentWidth);
        var quantizedHeight = MathF.Ceiling(contentHeight);
        return new Vector2(
            MathF.Ceiling(quantizedWidth + (padding.X * 2f)),
            MathF.Ceiling(quantizedHeight + (padding.Y * 2f)));
    }

    private float MeasureResult(
        ILocalization texts,
        float contentWidth,
        float frameHeight,
        float spacingY)
    {
        var current = result!;
        if (current.IsError)
        {
            return MeasureResultBlock(
                current.Error ?? texts.UnknownError,
                contentWidth,
                frameHeight,
                spacingY);
        }

        if (current.IsFallback)
        {
            var fallbackText = current.Variants.Count > 0 ? current.Variants[0].Text : null;
            return MeasureResultBlock(
                fallbackText,
                contentWidth,
                frameHeight,
                spacingY);
        }

        var height = 0f;
        for (var i = 0; i < current.Variants.Count; i++)
        {
            var variant = current.Variants[i];
            if (i > 0)
            {
                height += spacingY * 2f;
            }

            height += MeasureResultBlock(variant.Text, contentWidth, frameHeight, spacingY);
        }

        return height;
    }

    private static float MeasureResultBlock(
        string? text,
        float contentWidth,
        float frameHeight,
        float spacingY)
    {
        var hasText = !string.IsNullOrEmpty(text);
        var textHeight = hasText
            ? ImGui.CalcTextSize(text!, false, contentWidth).Y
            : ImGui.GetTextLineHeight();
        return frameHeight + (spacingY * 0.5f) + textHeight;
    }

    private static float GetContentWidth()
    {
        var style = ImGui.GetStyle();
        var frameHeight = ImGui.GetFrameHeight();
        return (InputWidth * ImGuiHelpers.GlobalScale) + (style.ItemSpacing.X * 2f) + (frameHeight * 2f);
    }

    private static float GetSeparatorThickness() => MathF.Max(ImGuiHelpers.GlobalScale, 1f);

    private Vector2 GetPivot() => new(buttonOnRight ? 1f : 0f, resultsAbove ? 1f : 0f);

    private Vector2 GetAnchorPosition(ImGuiViewportPtr viewport)
    {
        var x = buttonOnRight
            ? viewport.Pos.X + viewport.Size.X - anchorOffset.X
            : viewport.Pos.X + anchorOffset.X;
        var y = resultsAbove
            ? viewport.Pos.Y + viewport.Size.Y - anchorOffset.Y
            : viewport.Pos.Y + anchorOffset.Y;
        return new Vector2(x, y);
    }

    private void SetAnchorFromRect(Vector2 topLeft, Vector2 size, ImGuiViewportPtr viewport)
    {
        var anchorPosition = topLeft + (size * GetPivot());
        var right = viewport.Pos.X + viewport.Size.X;
        var bottom = viewport.Pos.Y + viewport.Size.Y;
        anchorOffset = new Vector2(
            buttonOnRight ? right - anchorPosition.X : anchorPosition.X - viewport.Pos.X,
            resultsAbove ? bottom - anchorPosition.Y : anchorPosition.Y - viewport.Pos.Y);
    }

    private static Vector2 ClampToViewport(Vector2 topLeft, Vector2 size, ImGuiViewportPtr viewport)
    {
        var maxX = MathF.Max(viewport.Pos.X, viewport.Pos.X + viewport.Size.X - size.X);
        var maxY = MathF.Max(viewport.Pos.Y, viewport.Pos.Y + viewport.Size.Y - size.Y);
        return new Vector2(
            Math.Clamp(topLeft.X, viewport.Pos.X, maxX),
            Math.Clamp(topLeft.Y, viewport.Pos.Y, maxY));
    }

    private void ClassifyQuadrant(Vector2 topLeft, Vector2 size, ImGuiViewportPtr viewport)
    {
        var center = topLeft + (size * 0.5f);
        var viewportCenter = viewport.Pos + (viewport.Size * 0.5f);
        resultsAbove = center.Y > viewportCenter.Y;
        buttonOnRight = center.X > viewportCenter.X;
    }

    private void UpdateDragState()
    {
        if (isDragging)
        {
            if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
            {
                isDragging = false;
            }

            return;
        }

        if (plugin.Configuration.LockMiniBarPosition)
        {
            return;
        }

        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)
            && ImGui.IsWindowHovered()
            && !ImGui.IsAnyItemHovered()
            && !ImGui.IsAnyItemActive())
        {
            isDragging = true;
            lastDragMousePos = ImGui.GetMousePos();
        }
    }

    public void Dispose()
    {
        autoCollapsed = false;
        disposed = true;
    }

    private ImGuiWindowFlags BuildFlags() => BaseFlags;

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

    private bool DrawInputRow(ILocalization texts)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var inputWidth = InputWidth * scale;
        var buttonSize = new Vector2(ImGui.GetFrameHeight(), ImGui.GetFrameHeight());

        if (!buttonOnRight)
        {
            if (DrawCollapseButton(texts, collapsed: false, buttonSize))
            {
                return true;
            }

            ImGui.SameLine();
        }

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

        var collapseClicked = false;
        if (buttonOnRight)
        {
            ImGui.SameLine();
            collapseClicked = DrawCollapseButton(texts, collapsed: false, buttonSize);
        }

        if (canSend && (enterPressed || buttonClicked))
        {
            Submit();
        }

        return collapseClicked;
    }

    private static void DrawSeparator()
    {
        var thickness = GetSeparatorThickness();
        var start = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(0f, thickness));

        var drawList = ImGui.GetWindowDrawList();
        var color = ImGui.GetColorU32(ImGuiCol.Separator);
        drawList.AddRectFilled(start, new Vector2(start.X + GetContentWidth(), start.Y + thickness), color);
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

        var contentWidth = GetContentWidth();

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
        var actionsWidth = 0f;
        if (showClose)
        {
            actionsWidth += actionSize + style.ItemSpacing.X;
        }

        if (showCopy && hasText)
        {
            actionsWidth += actionSize + style.ItemSpacing.X;
        }

        var labelMaxWidth = MathF.Max(0f, contentWidth - actionsWidth);
        ImGui.SetCursorPos(new Vector2(startX, lineY + labelOffsetY));
        var labelClipMin = ImGui.GetCursorScreenPos();
        var labelClipMax = new Vector2(labelClipMin.X + labelMaxWidth, labelClipMin.Y + ImGui.GetTextLineHeight());
        ImGui.PushClipRect(labelClipMin, labelClipMax, true);
        ImGui.TextColored(in labelColor, label);
        ImGui.PopClipRect();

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
            ImGui.SetCursorPos(new Vector2(startX, lineY + actionSize + style.ItemSpacing.Y));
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
        var barMin = resultsAbove
            ? windowPos
            : new Vector2(windowPos.X, windowPos.Y + windowSize.Y - barHeight);
        var barMax = resultsAbove
            ? new Vector2(windowPos.X + windowSize.X, windowPos.Y + barHeight)
            : windowPos + windowSize;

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
        var icon = buttonOnRight
            ? (collapsed ? FontAwesomeIcon.AngleLeft : FontAwesomeIcon.AngleRight)
            : (collapsed ? FontAwesomeIcon.AngleRight : FontAwesomeIcon.AngleLeft);
        var clicked = DrawIconButton(
            "##MiniCollapseButton",
            icon,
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
