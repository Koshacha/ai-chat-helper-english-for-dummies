using System.Text.RegularExpressions;
using Dalamud.Game.Text;

namespace AiChatHelper.Chat;

/// <summary>
/// In-memory FIFO buffer of the most recent tracked chat lines. All access is serialized behind
/// a private lock so async UI/request code can safely take a snapshot.
/// </summary>
public sealed class ChatContextBuffer
{
    public const int Capacity = 20;

    private static readonly Regex WhitespaceRun = new(@"\s+", RegexOptions.Compiled);

    private readonly object gate = new();
    private readonly Queue<string> lines = new(Capacity);

    public int Count
    {
        get
        {
            lock (gate)
            {
                return lines.Count;
            }
        }
    }

    public void Clear()
    {
        lock (gate)
        {
            lines.Clear();
        }
    }

    /// <summary>
    /// Returns a chronological copy of the buffer, oldest line first.
    /// </summary>
    public IReadOnlyList<string> GetSnapshot()
    {
        lock (gate)
        {
            return lines.ToArray();
        }
    }

    /// <summary>
    /// Normalizes and appends a chat line, dropping the oldest entry when the buffer is full.
    /// Returns false when the message is empty or whitespace-only.
    /// </summary>
    public bool Add(XivChatType channel, string? sender, string? message)
    {
        var normalizedMessage = CollapseWhitespace(message);
        if (normalizedMessage.Length == 0)
        {
            return false;
        }

        var normalizedSender = CollapseWhitespace(sender);
        if (normalizedSender.Length == 0)
        {
            normalizedSender = "Unknown";
        }

        var line = $"[{ChatChannels.GetLabel(channel)}] {normalizedSender}: {normalizedMessage}";

        lock (gate)
        {
            if (lines.Count >= Capacity)
            {
                lines.Dequeue();
            }

            lines.Enqueue(line);
        }

        return true;
    }

    private static string CollapseWhitespace(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return WhitespaceRun.Replace(value, " ").Trim();
    }
}
