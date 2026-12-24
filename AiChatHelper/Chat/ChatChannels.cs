using Dalamud.Game.Text;

namespace AiChatHelper.Chat;

public sealed record ChatChannelOption(XivChatType Type, string Label);

public static class ChatChannels
{
    private static readonly ChatChannelOption[] SupportedOptions = BuildSupportedOptions();

    private static readonly IReadOnlyDictionary<XivChatType, string> LabelsByType =
        SupportedOptions.ToDictionary(option => option.Type, option => option.Label);

    private static readonly XivChatType[] DefaultEnabledTypes = SupportedOptions
        .Where(option => option.Type is not (XivChatType.PvPTeam or XivChatType.NoviceNetwork))
        .Select(option => option.Type)
        .ToArray();

    /// <summary>
    /// Chat channels the plugin can track, in display order.
    /// </summary>
    public static IReadOnlyList<ChatChannelOption> Supported { get; } = SupportedOptions;

    /// <summary>
    /// Channels enabled for a fresh configuration: every supported channel except PvP Team and
    /// Novice Network.
    /// </summary>
    public static IReadOnlyList<XivChatType> DefaultEnabled { get; } = DefaultEnabledTypes;

    /// <summary>
    /// Friendly English label for a tracked channel, or the enum member name for anything else.
    /// </summary>
    public static string GetLabel(XivChatType type) =>
        LabelsByType.TryGetValue(type, out var label) ? label : type.ToString();

    private static ChatChannelOption[] BuildSupportedOptions()
    {
        var options = new List<ChatChannelOption>
        {
            new(XivChatType.Say, "Say"),
            new(XivChatType.Party, "Party"),
            new(XivChatType.Alliance, "Alliance"),
            new(XivChatType.FreeCompany, "Free Company"),
            new(XivChatType.TellIncoming, "Tell (incoming)"),
            new(XivChatType.TellOutgoing, "Tell (outgoing)"),
            new(XivChatType.Shout, "Shout"),
            new(XivChatType.Yell, "Yell"),
            new(XivChatType.CrossParty, "Cross-world Party"),
            new(XivChatType.Ls1, "Linkshell 1"),
            new(XivChatType.Ls2, "Linkshell 2"),
            new(XivChatType.Ls3, "Linkshell 3"),
            new(XivChatType.Ls4, "Linkshell 4"),
            new(XivChatType.Ls5, "Linkshell 5"),
            new(XivChatType.Ls6, "Linkshell 6"),
            new(XivChatType.Ls7, "Linkshell 7"),
            new(XivChatType.Ls8, "Linkshell 8"),
            new(XivChatType.CrossLinkShell1, "Cross-world Linkshell 1"),
            new(XivChatType.CrossLinkShell2, "Cross-world Linkshell 2"),
            new(XivChatType.CrossLinkShell3, "Cross-world Linkshell 3"),
            new(XivChatType.CrossLinkShell4, "Cross-world Linkshell 4"),
            new(XivChatType.CrossLinkShell5, "Cross-world Linkshell 5"),
            new(XivChatType.CrossLinkShell6, "Cross-world Linkshell 6"),
            new(XivChatType.CrossLinkShell7, "Cross-world Linkshell 7"),
            new(XivChatType.CrossLinkShell8, "Cross-world Linkshell 8"),
            new(XivChatType.PvPTeam, "PvP Team"),
            new(XivChatType.NoviceNetwork, "Novice Network"),
        };

        return options.ToArray();
    }
}
