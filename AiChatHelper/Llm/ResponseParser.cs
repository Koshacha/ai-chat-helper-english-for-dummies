using System.Text.Json;
using System.Text.RegularExpressions;

namespace AiChatHelper.Llm;

/// <summary>
/// Extracts the natural translation and any requested extra variant fields from raw model output,
/// tolerating markdown code fences, surrounding prose and malformed JSON. Never throws.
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
    /// <param name="rawContent">Raw assistant message content.</param>
    /// <param name="extraVariantIds">
    /// Requested extra variant field IDs. Keys in the JSON object are matched case-insensitively;
    /// unknown keys are ignored and missing requested keys yield null text.
    /// </param>
    /// <remarks>
    /// Usable JSON with a non-blank <c>natural</c> field yields a non-fallback result. Missing or
    /// blank requested extra variants stay null in <see cref="ParsedTranslation.ExtraVariants"/>
    /// without turning the whole response into fallback. Anything without usable JSON and a
    /// non-blank <c>natural</c> field falls back to the cleaned raw content (code fences stripped
    /// and trimmed).
    /// </remarks>
    public static ParsedTranslation ParseTranslation(
        string? rawContent,
        IReadOnlyList<string>? extraVariantIds = null)
    {
        var requestedIds = BuildRequestedIds(extraVariantIds);

        if (string.IsNullOrWhiteSpace(rawContent))
        {
            return new ParsedTranslation(null, CreateExtras(requestedIds), true);
        }

        foreach (var candidate in EnumerateJsonCandidates(rawContent))
        {
            if (TryParseObject(candidate, requestedIds, out var parsed) && parsed is not null)
            {
                return parsed;
            }
        }

        var fallback = StripSurroundingFence(rawContent);
        return new ParsedTranslation(
            fallback.Length == 0 ? null : fallback,
            CreateExtras(requestedIds),
            true);
    }

    private static List<string> BuildRequestedIds(IReadOnlyList<string>? extraVariantIds)
    {
        var requested = new List<string>();
        if (extraVariantIds is null)
        {
            return requested;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Configuration.NaturalVariantId,
        };

        foreach (var id in extraVariantIds)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            var trimmed = id.Trim();
            if (seen.Add(trimmed))
            {
                requested.Add(trimmed);
            }
        }

        return requested;
    }

    private static Dictionary<string, string?> CreateExtras(IReadOnlyList<string> requestedIds)
    {
        var extras = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in requestedIds)
        {
            extras[id] = null;
        }

        return extras;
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

    private static bool TryParseObject(
        string candidate,
        IReadOnlyList<string> requestedIds,
        out ParsedTranslation? result)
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
            var extras = CreateExtras(requestedIds);
            var requestedLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in requestedIds)
            {
                requestedLookup.TryAdd(id, id);
            }

            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(
                        property.Name,
                        Configuration.NaturalVariantId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    natural = TryGetNonBlankString(property.Value, out var value) ? value : null;
                }
                else if (requestedLookup.TryGetValue(property.Name, out var canonicalId))
                {
                    extras[canonicalId] = TryGetNonBlankString(property.Value, out var value)
                        ? value
                        : null;
                }
            }

            if (natural is null)
            {
                return false;
            }

            result = new ParsedTranslation(natural, extras, false);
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
