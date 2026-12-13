using System.Text.RegularExpressions;

namespace Morpheus.Utilities;

internal static partial class SubscriptionInputParser
{
    internal sealed record SourceList(IReadOnlyList<string> Sources, ulong? ChannelId);
    internal sealed record RssSource(string Url, string? DisplayName);
    private sealed record RssUrlKey(
        string Scheme,
        string Host,
        int Port,
        string UserInfo,
        string PathAndQuery);

    public static SourceList ParseSources(string input)
    {
        List<string> sources = [];
        ulong? channelId = null;

        foreach (string token in SplitTokens(input))
        {
            Match channel = ChannelMentionRegex().Match(token);
            if (channel.Success && ulong.TryParse(channel.Groups[1].Value, out ulong parsedChannelId))
            {
                channelId ??= parsedChannelId;
                continue;
            }

            sources.Add(token);
        }

        return new SourceList(Deduplicate(sources), channelId);
    }

    public static IReadOnlyList<RssSource> ParseRssSources(string input)
    {
        string[] lines = input.Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length == 1)
        {
            string[] tokens = SplitRssTokens(lines[0]).ToArray();
            string[] urls = tokens.Where(IsHttpUrl).ToArray();
            if (urls.Length > 1)
                return urls
                    .GroupBy(GetRssUrlKey)
                    .Select(group => new RssSource(RemoveRssFragment(group.First()), null))
                    .ToArray();
        }

        List<RssSource> sources = [];
        foreach (string line in lines)
        {
            int separatorIndex = line.IndexOf('|');
            if (separatorIndex < 0)
            {
                int queryIndex = line.IndexOf('?');
                bool sawPathComma = false;
                for (int commaIndex = line.IndexOf(',');
                     commaIndex > 0;
                     commaIndex = line.IndexOf(',', commaIndex + 1))
                {
                    // Inside a query, only a comma preceded by whitespace can introduce a name.
                    bool explicitSeparator = char.IsWhiteSpace(line[commaIndex - 1]);
                    if (queryIndex >= 0 && commaIndex > queryIndex && !explicitSeparator)
                        continue;

                    string candidateUrl = line[..commaIndex].Trim();
                    // Once a whitespace-separated name has begun, its commas
                    // cannot introduce a second display name.
                    if (candidateUrl.Any(char.IsWhiteSpace))
                        break;

                    // Whitespace before a CSV comma makes the delimiter explicit,
                    // even when the complete URL itself contains commas.
                    if (explicitSeparator && IsHttpUrl(candidateUrl))
                    {
                        separatorIndex = commaIndex;
                        break;
                    }

                    // Once a path comma is recognized, preserve any later commas
                    // within that URL token too. A final path segment can also
                    // contain a comma (e.g. feed,latest.xml) without another slash.
                    // An unspaced comma before a plain name remains ambiguous;
                    // use "URL | Name", "URL Name", or "URL ,Name" for that case.
                    int nextSlash = line.IndexOf('/', commaIndex + 1);
                    int nextWhitespace = line.IndexOfAny([' ', '\t'], commaIndex + 1);
                    int nextDot = line.IndexOf('.', commaIndex + 1);
                    bool commaInPath = (nextSlash >= 0 &&
                            (queryIndex < 0 || nextSlash < queryIndex) &&
                            (nextWhitespace < 0 || nextSlash < nextWhitespace)) ||
                        (nextDot >= 0 &&
                            (queryIndex < 0 || nextDot < queryIndex) &&
                            (nextWhitespace < 0 || nextDot < nextWhitespace));
                    sawPathComma |= commaInPath;
                    if (!sawPathComma && IsHttpUrl(candidateUrl))
                    {
                        separatorIndex = commaIndex;
                        break;
                    }
                }

                // A list token cannot contain a display name after a CSV comma or whitespace.
                string[] tokens = SplitRssTokens(line).ToArray();
                if (tokens.Length > 1 &&
                    (separatorIndex < 0 || separatorIndex >= tokens[0].Length) &&
                    tokens.All(token => !token.Any(char.IsWhiteSpace)))
                {
                    string[] urls = tokens.Where(IsHttpUrl).ToArray();
                    if (urls.Length > 1)
                    {
                        sources.AddRange(urls.Select(url => new RssSource(url, null)));
                        continue;
                    }
                }
            }

            string sourcePart = separatorIndex >= 0 ? line[..separatorIndex].Trim() : line;
            string? separatedName = separatorIndex >= 0 ? NullIfWhiteSpace(line[(separatorIndex + 1)..]) : null;
            string[] parts = sourcePart.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 0 || !IsHttpUrl(parts[0]))
                continue;

            string? displayName = separatedName ?? (parts.Length == 2 ? NullIfWhiteSpace(parts[1]) : null);
            sources.Add(new RssSource(parts[0], displayName));
        }

        return sources
            .GroupBy(source => GetRssUrlKey(source.Url))
            .Select(group =>
            {
                RssSource source = group.First();
                return source with { Url = RemoveRssFragment(source.Url) };
            })
            .ToArray();
    }

    private static RssUrlKey GetRssUrlKey(string value)
    {
        Uri uri = new(value, UriKind.Absolute);
        return new RssUrlKey(
            uri.Scheme.ToLowerInvariant(),
            uri.IdnHost.ToLowerInvariant(),
            uri.Port,
            uri.UserInfo,
            uri.PathAndQuery);
    }

    internal static string RemoveRssFragment(string value)
    {
        int fragmentIndex = value.IndexOf('#');
        return fragmentIndex >= 0 ? value[..fragmentIndex] : value;
    }

    private static IEnumerable<string> SplitTokens(string input) => input
        .Split([' ', '\t', '\r', '\n', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<string> SplitRssTokens(string input) => RssUrlSeparatorRegex()
        .Split(input)
        .Where(token => !string.IsNullOrWhiteSpace(token));

    private static IReadOnlyList<string> Deduplicate(IEnumerable<string> values)
    {
        List<string> unique = [];
        HashSet<string> seenCaseSensitive = new(StringComparer.Ordinal);
        HashSet<string> seenCaseInsensitive = new(StringComparer.OrdinalIgnoreCase);

        foreach (string value in values)
        {
            string? caseSensitiveKey = GetCaseSensitiveYoutubeChannelKey(value);
            HashSet<string> seen = caseSensitiveKey is not null
                ? seenCaseSensitive
                : seenCaseInsensitive;

            if (seen.Add(caseSensitiveKey ?? value))
                unique.Add(value);
        }

        return unique;
    }

    private static string? GetCaseSensitiveYoutubeChannelKey(string value)
    {
        if (YoutubeChannelIdRegex().IsMatch(value))
            return value;

        string url = value.Contains("://", StringComparison.Ordinal) ? value : $"https://{value}";
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
            !uri.Host.Equals("youtube.com", StringComparison.OrdinalIgnoreCase) &&
            !uri.Host.Equals("www.youtube.com", StringComparison.OrdinalIgnoreCase) &&
            !uri.Host.Equals("m.youtube.com", StringComparison.OrdinalIgnoreCase) &&
            !uri.Host.Equals("music.youtube.com", StringComparison.OrdinalIgnoreCase))
            return null;

        const string channelPrefix = "/channel/";
        if (!uri.AbsolutePath.StartsWith(channelPrefix, StringComparison.Ordinal))
            return null;

        string channelPath = uri.AbsolutePath[channelPrefix.Length..];
        int slashIndex = channelPath.IndexOf('/');
        string channelId = slashIndex >= 0 ? channelPath[..slashIndex] : channelPath;
        if (!YoutubeChannelIdRegex().IsMatch(channelId))
            return null;

        // URL hosts are case-insensitive, but the channel ID in the path is not.
        return uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant() + uri.PathAndQuery + uri.Fragment;
    }

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static string? NullIfWhiteSpace(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex("^<#(\\d+)>$")]
    private static partial Regex ChannelMentionRegex();

    [GeneratedRegex("^UC[0-9A-Za-z_-]{22}$")]
    private static partial Regex YoutubeChannelIdRegex();

    [GeneratedRegex(@"(?:\s*[,;]\s*|\s+)(?=https?://)", RegexOptions.IgnoreCase)]
    private static partial Regex RssUrlSeparatorRegex();
}
