using System.Numerics;
using AiChatHelper.Localization;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AiChatHelper.Windows;

/// <summary>
/// Reusable language picker: two clickable flag buttons drawn directly with ImGui draw lists
/// (no external images or icon fonts). The selected flag gets an accent border and background.
/// </summary>
internal static class LanguageFlagSelector
{
    private const float FlagWidth = 42f;
    private const float FlagHeight = 28f;
    private const float FlagPadding = 5f;
    private const float ButtonRounding = 4f;

    private static readonly Vector4 SelectedBackground = new(0.20f, 0.42f, 0.72f, 0.65f);
    private static readonly Vector4 SelectedBackgroundHovered = new(0.24f, 0.48f, 0.80f, 0.75f);
    private static readonly Vector4 SelectedBackgroundActive = new(0.16f, 0.36f, 0.64f, 0.85f);
    private static readonly Vector4 SelectedBorder = new(0.62f, 0.84f, 1.00f, 1f);
    private static readonly Vector4 NormalBorder = new(1f, 1f, 1f, 0.22f);

    public static void Draw(ILocalization texts, UiLanguage current, Action<UiLanguage> onSelected)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var flagSize = new Vector2(FlagWidth, FlagHeight) * scale;
        var padding = FlagPadding * scale;
        var buttonSize = flagSize + new Vector2(padding * 2f, padding * 2f);

        DrawFlagButton(
            "##LanguageEnglish",
            UiLanguage.English,
            texts.EnglishFlagTooltip,
            current,
            flagSize,
            padding,
            buttonSize,
            scale,
            onSelected);

        ImGui.SameLine();

        DrawFlagButton(
            "##LanguageRussian",
            UiLanguage.Russian,
            texts.RussianFlagTooltip,
            current,
            flagSize,
            padding,
            buttonSize,
            scale,
            onSelected);
    }

    private static void DrawFlagButton(
        string id,
        UiLanguage language,
        string tooltip,
        UiLanguage current,
        Vector2 flagSize,
        float padding,
        Vector2 buttonSize,
        float scale,
        Action<UiLanguage> onSelected)
    {
        var selected = current == language;

        if (selected)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, SelectedBackground);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, SelectedBackgroundHovered);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, SelectedBackgroundActive);
        }

        var clicked = ImGui.Button(id, buttonSize);

        if (selected)
        {
            ImGui.PopStyleColor(3);
        }

        var hovered = ImGui.IsItemHovered();
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var drawList = ImGui.GetWindowDrawList();

        var flagMin = new Vector2(
            ((min.X + max.X) * 0.5f) - (flagSize.X * 0.5f),
            ((min.Y + max.Y) * 0.5f) - (flagSize.Y * 0.5f));
        var flagMax = flagMin + flagSize;

        drawList.PushClipRect(flagMin, flagMax, true);
        if (language == UiLanguage.Russian)
        {
            DrawRussianFlag(drawList, flagMin, flagMax);
        }
        else
        {
            DrawUkFlag(drawList, flagMin, flagMax);
        }

        drawList.PopClipRect();

        var borderColor = selected ? SelectedBorder : NormalBorder;
        var borderThickness = (selected ? 2.5f : 1f) * scale;
        drawList.AddRect(min, max, ToColor(borderColor), ButtonRounding * scale, borderThickness);

        if (hovered)
        {
            ImGui.SetTooltip(tooltip);
        }

        if (clicked)
        {
            onSelected(language);
        }
    }

    private static void DrawRussianFlag(ImDrawListPtr drawList, Vector2 min, Vector2 max)
    {
        var stripeHeight = (max.Y - min.Y) / 3f;

        drawList.AddRectFilled(min, new Vector2(max.X, min.Y + stripeHeight), ToColor(new Vector4(0.98f, 0.98f, 0.98f, 1f)));
        drawList.AddRectFilled(
            new Vector2(min.X, min.Y + stripeHeight),
            new Vector2(max.X, min.Y + (stripeHeight * 2f)),
            ToColor(new Vector4(0.18f, 0.35f, 0.70f, 1f)));
        drawList.AddRectFilled(
            new Vector2(min.X, min.Y + (stripeHeight * 2f)),
            max,
            ToColor(new Vector4(0.85f, 0.12f, 0.16f, 1f)));
    }

    private static void DrawUkFlag(ImDrawListPtr drawList, Vector2 min, Vector2 max)
    {
        var width = max.X - min.X;
        var height = max.Y - min.Y;

        var blue = ToColor(new Vector4(0.01f, 0.20f, 0.48f, 1f));
        var white = ToColor(new Vector4(0.97f, 0.97f, 0.97f, 1f));
        var red = ToColor(new Vector4(0.86f, 0.10f, 0.16f, 1f));

        drawList.AddRectFilled(min, max, blue);

        // Diagonal crosses first, then the upright cross, as on the real flag.
        var whiteDiagonal = MathF.Max(width * 0.14f, 1.5f);
        var redDiagonal = MathF.Max(width * 0.05f, 1f);
        var topRight = new Vector2(max.X, min.Y);
        var bottomLeft = new Vector2(min.X, max.Y);

        drawList.AddLine(min, max, white, whiteDiagonal);
        drawList.AddLine(topRight, bottomLeft, white, whiteDiagonal);
        drawList.AddLine(min, max, red, redDiagonal);
        drawList.AddLine(topRight, bottomLeft, red, redDiagonal);

        var centerX = (min.X + max.X) * 0.5f;
        var centerY = (min.Y + max.Y) * 0.5f;
        var topCenter = new Vector2(centerX, min.Y);
        var bottomCenter = new Vector2(centerX, max.Y);
        var leftCenter = new Vector2(min.X, centerY);
        var rightCenter = new Vector2(max.X, centerY);

        var whiteCross = MathF.Max(height * 0.20f, 1.5f);
        var redCross = MathF.Max(height * 0.12f, 1f);

        drawList.AddLine(topCenter, bottomCenter, white, whiteCross);
        drawList.AddLine(leftCenter, rightCenter, white, whiteCross);
        drawList.AddLine(topCenter, bottomCenter, red, redCross);
        drawList.AddLine(leftCenter, rightCenter, red, redCross);
    }

    private static uint ToColor(Vector4 color) => ImGui.ColorConvertFloat4ToU32(color);
}
