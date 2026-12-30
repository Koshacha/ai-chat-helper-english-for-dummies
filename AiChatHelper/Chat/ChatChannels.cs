using AiChatHelper.Localization;
using Dalamud.Game.Text;

namespace AiChatHelper.Chat;

public sealed record ChatChannelOption(XivChatType Type, Func<ILocalization, string> LabelSelector)
{
    /// <summary>Stable English label used in prompt context and as a default display label.</summary>
    public string Label => LabelSelector(LocalizationCatalog.For(UiLanguage.English));

    public string GetLabel(ILocalization texts) => LabelSelector(texts);
}

public static class ChatChannels
{
    private static readonly ChatChannelOption[] SupportedOptions =
    [
        new(XivChatType.Say, static texts => texts.ChannelSay),
        new(XivChatType.Party, static texts => texts.ChannelParty),
        new(XivChatType.Alliance, static texts => texts.ChannelAlliance),
        new(XivChatType.FreeCompany, static texts => texts.ChannelFreeCompany),
        new(XivChatType.TellIncoming, static texts => texts.ChannelTellIncoming),
        new(XivChatType.TellOutgoing, static texts => texts.ChannelTellOutgoing),
        new(XivChatType.Shout, static texts => texts.ChannelShout),
        new(XivChatType.Yell, static texts => texts.ChannelYell),
        new(XivChatType.CrossParty, static texts => texts.ChannelCrossParty),
        new(XivChatType.Ls1, static texts => texts.ChannelLinkshell1),
        new(XivChatType.Ls2, static texts => texts.ChannelLinkshell2),
        new(XivChatType.Ls3, static texts => texts.ChannelLinkshell3),
        new(XivChatType.Ls4, static texts => texts.ChannelLinkshell4),
        new(XivChatType.Ls5, static texts => texts.ChannelLinkshell5),
        new(XivChatType.Ls6, static texts => texts.ChannelLinkshell6),
        new(XivChatType.Ls7, static texts => texts.ChannelLinkshell7),
        new(XivChatType.Ls8, static texts => texts.ChannelLinkshell8),
        new(XivChatType.CrossLinkShell1, static texts => texts.ChannelCrossWorldLinkshell1),
        new(XivChatType.CrossLinkShell2, static texts => texts.ChannelCrossWorldLinkshell2),
        new(XivChatType.CrossLinkShell3, static texts => texts.ChannelCrossWorldLinkshell3),
        new(XivChatType.CrossLinkShell4, static texts => texts.ChannelCrossWorldLinkshell4),
        new(XivChatType.CrossLinkShell5, static texts => texts.ChannelCrossWorldLinkshell5),
        new(XivChatType.CrossLinkShell6, static texts => texts.ChannelCrossWorldLinkshell6),
        new(XivChatType.CrossLinkShell7, static texts => texts.ChannelCrossWorldLinkshell7),
        new(XivChatType.CrossLinkShell8, static texts => texts.ChannelCrossWorldLinkshell8),
        new(XivChatType.PvPTeam, static texts => texts.ChannelPvPTeam),
        new(XivChatType.NoviceNetwork, static texts => texts.ChannelNoviceNetwork),
    ];

    private static readonly XivChatType[] DefaultEnabledTypes = SupportedOptions
        .Where(option => option.Type is not (XivChatType.PvPTeam or XivChatType.NoviceNetwork))
        .Select(option => option.Type)
        .ToArray();

    /// <summary>
    /// Chat channels the plugin can track, in display order.
    /// </summary>
    public static IReadOnlyList<ChatChannelOption> Supported { get; } = Array.AsReadOnly(SupportedOptions);

    /// <summary>
    /// Channels enabled for a fresh configuration: every supported channel except PvP Team and
    /// Novice Network.
    /// </summary>
    public static IReadOnlyList<XivChatType> DefaultEnabled { get; } = Array.AsReadOnly(DefaultEnabledTypes);

    /// <summary>
    /// Stable English channel label used in the prompt context buffer, or the enum member name
    /// for anything else.
    /// </summary>
    public static string GetLabel(XivChatType type)
    {
        foreach (var option in SupportedOptions)
        {
            if (option.Type == type)
            {
                return option.Label;
            }
        }

        return type.ToString();
    }
}
