using System.Text.Json;
using System.Text.RegularExpressions;

namespace AiChatHelper.Llm;

/// <summary>
/// Extracts the <c>natural</c>/<c>short</c> translation pair from raw model output, tolerating
/// markdown code fences, surrounding prose and malformed JSON. Never throws.
/// </summary>
public static class ResponseParser
{
    private static readonly Regex SurroundingFenceRegex = new(
        @"^```[A-Za-z0-9_-]*[ \t]*\r?\n?(?<body>[\s\S]*?)\r?\n?```$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex FencedBlockRegex = new(
        @"```[A-Za-z0-9_-]*[ \t]*\r?\n?(?<body>[\s\S]*?)```",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Parses raw model content into translation variants.
    /// </summary>
    /// <remarks>
    /// Usable JSON with both <c>natural</c> and <c>short</c> non-blank strings yields a non-fallback
    /// result. Usable JSON with only <c>natural</c> yields a fallback result carrying that value.
    /// Anything else falls back to the cleaned raw content (code fences stripped and trimmed).
    /// </remarks>
    public static ParsedTranslation ParseTranslation(string? rawContent)
    {
        if (string.IsNullOrWhiteSpace(rawContent))
        {
            return new ParsedTranslation(null, null, true);
        }

        ParsedTranslation? partial = null;
        foreach (var candidate in EnumerateJsonCandidates(rawContent))
        {
            if (!TryParseObject(candidate, out var parsed) || parsed is null)
            {
                continue;
            }

            if (!parsed.IsFallback)
            {
                return parsed;
            }

            partial ??= parsed;
        }

        if (partial is not null)
        {
            return partial;
        }

        var fallback = StripSurroundingFence(rawContent);
        return new ParsedTranslation(fallback.Length == 0 ? null : fallback, null, true);
    }

    private static IEnumerable<string> EnumerateJsonCandidates(string rawContent)
    {
        var trimmed = rawContent.Trim();
        yield return trimmed;

        var unfenced = StripSurroundingFence(rawContent);
        if (!string.Equals(unfenced, trimmed, StringComparison.Ordinal))
        {
            yield return unfenced;
        }

        foreach (Match match in FencedBlockRegex.Matches(rawContent))
        {
            var body = match.Groups["body"].Value.Trim();
            if (body.Length > 0)
            {
                yield return body;
            }
        }

        for (var i = 0; i < rawContent.Length; i++)
        {
            if (rawContent[i] == '{' && TryExtractBalancedObject(rawContent, i, out var candidate))
            {
                yield return candidate;
            }
        }
    }

    private static bool TryParseObject(string candidate, out ParsedTranslation? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(candidate);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            string? natural = null;
            string? shortText = null;

            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, "natural", StringComparison.OrdinalIgnoreCase))
                {
                    natural = TryGetNonBlankString(property.Value, out var value) ? value : null;
                }
                else if (string.Equals(property.Name, "short", StringComparison.OrdinalIgnoreCase))
                {
                    shortText = TryGetNonBlankString(property.Value, out var value) ? value : null;
                }
            }

            if (natural is null)
            {
                return false;
            }

            result = shortText is null
                ? new ParsedTranslation(natural, null, true)
                : new ParsedTranslation(natural, shortText, false);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryGetNonBlankString(JsonElement element, out string value)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (!string.IsNullOrWhiteSpace(text))
            {
                value = text.Trim();
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    private static string StripSurroundingFence(string text)
    {
        var trimmed = text.Trim();
        var match = SurroundingFenceRegex.Match(trimmed);
        return match.Success ? match.Groups["body"].Value.Trim() : trimmed;
    }

    /// <summary>
    /// Extracts the balanced JSON-looking object starting at <paramref name="start"/>, ignoring
    /// braces that appear inside quoted strings and respecting backslash escapes.
    /// </summary>
    private static bool TryExtractBalancedObject(string text, int start, out string candidate)
    {
        candidate = string.Empty;
        if (start < 0 || start >= text.Length || text[start] != '{')
        {
            return false;
        }

        var depth = 0;
        var inString = false;
        var escaped = false;

        for (var i = start; i < text.Length; i++)
        {
            var c = text[i];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (c == '"')
            {
                inString = true;
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    candidate = text.Substring(start, i - start + 1);
                    return true;
                }
            }
        }

        return false;
    }
}
