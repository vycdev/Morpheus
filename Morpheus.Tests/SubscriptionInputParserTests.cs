using Morpheus.Utilities;

namespace Morpheus.Tests;

public class SubscriptionInputParserTests
{
    [Fact]
    public void ParseSources_AcceptsWhitespaceCommasNewlinesAndTargetChannel()
    {
        SubscriptionInputParser.SourceList parsed = SubscriptionInputParser.ParseSources(
            "UC-one, UC-two\nUC-three <#123456789>");

        Assert.Equal(123456789UL, parsed.ChannelId);
        Assert.Equal(["UC-one", "UC-two", "UC-three"], parsed.Sources);
    }

    [Fact]
    public void ParseSources_DeduplicatesCaseInsensitively()
    {
        SubscriptionInputParser.SourceList parsed = SubscriptionInputParser.ParseSources("Streamer streamer STREAMER");

        Assert.Single(parsed.Sources);
        Assert.Equal("Streamer", parsed.Sources[0]);
    }

    [Fact]
    public void ParseSources_PreservesDistinctCaseSensitiveYoutubeChannelIds()
    {
        SubscriptionInputParser.SourceList parsed = SubscriptionInputParser.ParseSources(
            "UCaaaaaaaaaaaaaaaaaaaaaa UCaaaaaaaaaaaaaaaaaaaaaA");

        Assert.Equal(
            ["UCaaaaaaaaaaaaaaaaaaaaaa", "UCaaaaaaaaaaaaaaaaaaaaaA"],
            parsed.Sources);
    }

    [Theory]
    [InlineData("https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaA")]
    [InlineData("youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaA")]
    public void ParseSources_PreservesDistinctChannelIdsInsideYoutubeUrls(string input)
    {
        SubscriptionInputParser.SourceList parsed = SubscriptionInputParser.ParseSources(input);

        Assert.Equal(2, parsed.Sources.Count);
    }

    [Theory]
    [InlineData("https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa?feature=share https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaA?feature=share")]
    [InlineData("youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa#videos youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaA#videos")]
    [InlineData("https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa/videos https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaA/videos")]
    public void ParseSources_PreservesDistinctChannelIdsWithUrlSuffix(string input)
    {
        SubscriptionInputParser.SourceList parsed = SubscriptionInputParser.ParseSources(input);

        Assert.Equal(2, parsed.Sources.Count);
    }

    [Fact]
    public void ParseSources_DeduplicatesYoutubeChannelUrlsWithDifferentHostCase()
    {
        SubscriptionInputParser.SourceList parsed = SubscriptionInputParser.ParseSources(
            "https://WWW.YOUTUBE.COM/channel/UCaaaaaaaaaaaaaaaaaaaaaa https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa");

        Assert.Single(parsed.Sources);
    }

    [Fact]
    public void ParseRssSources_PreservesLegacySingleFeedDisplayName()
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed =
            SubscriptionInputParser.ParseRssSources("https://example.com/feed.xml Example feed");

        SubscriptionInputParser.RssSource source = Assert.Single(parsed);
        Assert.Equal("https://example.com/feed.xml", source.Url);
        Assert.Equal("Example feed", source.DisplayName);
    }

    [Fact]
    public void ParseRssSources_AcceptsSpaceSeparatedUrls()
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            "https://example.com/feed.xml https://github.com/example/project/releases.atom");

        Assert.Equal(2, parsed.Count);
        Assert.All(parsed, source => Assert.Null(source.DisplayName));
    }

    [Theory]
    [InlineData("https://example.com/feed.xml?tags=release,stable", null)]
    [InlineData("https://example.com/feed.xml?tags=release,stable Example feed", "Example feed")]
    [InlineData("https://example.com/feed.xml?tags=release,stable ,Example feed", "Example feed")]
    [InlineData("https://example.com/feed.xml?tags=release,stable\t, Example feed", "Example feed")]
    [InlineData("https://example.com/feed.xml?tags=release,stable Example, feed", "Example, feed")]
    public void ParseRssSources_PreservesQueryCommasForSingleFeed(string input, string? expectedDisplayName)
    {
        SubscriptionInputParser.RssSource parsed = Assert.Single(SubscriptionInputParser.ParseRssSources(input));

        Assert.Equal("https://example.com/feed.xml?tags=release,stable", parsed.Url);
        Assert.Equal(expectedDisplayName, parsed.DisplayName);
    }

    [Theory]
    [InlineData("https://example.com/feed,latest.xml", null)]
    [InlineData("https://example.com/feed,latest.xml?lang=en", null)]
    [InlineData("https://example.com/feed,latest.xml | Latest", "Latest")]
    public void ParseRssSources_PreservesCommaInFinalPathSegment(string input, string? expectedName)
    {
        SubscriptionInputParser.RssSource parsed = Assert.Single(
            SubscriptionInputParser.ParseRssSources(input));

        Assert.Equal(expectedName is null
            ? input
            : "https://example.com/feed,latest.xml", parsed.Url);
        Assert.Equal(expectedName, parsed.DisplayName);
    }

    [Theory]
    [InlineData("https://example.com/releases,stable/feed.xml?lang=en", null)]
    [InlineData("https://example.com/releases,stable/feed.xml | Releases", "Releases")]
    public void ParseRssSources_PreservesCommaInFeedPath(string input, string? expectedDisplayName)
    {
        SubscriptionInputParser.RssSource parsed = Assert.Single(SubscriptionInputParser.ParseRssSources(input));

        Assert.Equal(expectedDisplayName is null
            ? "https://example.com/releases,stable/feed.xml?lang=en"
            : "https://example.com/releases,stable/feed.xml", parsed.Url);
        Assert.Equal(expectedDisplayName, parsed.DisplayName);
    }

    [Theory]
    [InlineData("https://example.com/releases,stable/feed.xml ,Release feed", "Release feed")]
    [InlineData("https://example.com/releases,stable/feed.xml ,Release/notes", "Release/notes")]
    [InlineData("https://example.com/releases,stable/feed.xml Release, feed", "Release, feed")]
    public void ParseRssSources_PreservesCommaPathWithDisplayName(string input, string expectedName)
    {
        SubscriptionInputParser.RssSource parsed = Assert.Single(SubscriptionInputParser.ParseRssSources(input));

        Assert.Equal("https://example.com/releases,stable/feed.xml", parsed.Url);
        Assert.Equal(expectedName, parsed.DisplayName);
    }

    [Theory]
    [InlineData("https://example.com/releases,stable/feed,latest.xml", null)]
    [InlineData("https://example.com/releases,stable/feed,latest.xml Release feed", "Release feed")]
    [InlineData("https://example.com/releases,stable/feed,latest.xml Release, feed", "Release, feed")]
    [InlineData("https://example.com/releases,stable/feed,latest.xml | Release feed", "Release feed")]
    [InlineData("https://example.com/releases,stable/feed,latest.xml ,Release feed", "Release feed")]
    public void ParseRssSources_PreservesMultipleCommasInFeedPath(string input, string? expectedName)
    {
        SubscriptionInputParser.RssSource parsed = Assert.Single(SubscriptionInputParser.ParseRssSources(input));

        Assert.Equal("https://example.com/releases,stable/feed,latest.xml", parsed.Url);
        Assert.Equal(expectedName, parsed.DisplayName);
    }

    [Theory]
    [InlineData("https://example.com/feed.xml?tags=release,stable", null)]
    [InlineData("https://example.com/feed.xml?tags=release,stable Example feed", "Example feed")]
    [InlineData("https://example.com/feed.xml?tags=release,stable ,Example feed", "Example feed")]
    public void ParseRssSources_PreservesQueryCommasInMultilineInput(string firstSource, string? expectedDisplayName)
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            $"{firstSource}\nhttps://example.org/atom.xml");

        Assert.Equal(
            ["https://example.com/feed.xml?tags=release,stable", "https://example.org/atom.xml"],
            parsed.Select(source => source.Url));
        Assert.Equal(expectedDisplayName, parsed[0].DisplayName);
    }

    [Fact]
    public void ParseRssSources_PreservesQueryCommasInSpaceSeparatedUrls()
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            "https://example.com/feed.xml?tags=release,stable https://example.org/atom.xml");

        Assert.Equal(
            ["https://example.com/feed.xml?tags=release,stable", "https://example.org/atom.xml"],
            parsed.Select(source => source.Url));
    }

    [Theory]
    [InlineData("https://example.com/feed,latest")]
    [InlineData("https://example.com/feed.xml?topics=news|tech")]
    public void ParseRssSources_PreservesSingleLineListPrecedence(string firstUrl)
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            $"{firstUrl} https://example.org/atom.xml");

        Assert.Equal([firstUrl, "https://example.org/atom.xml"], parsed.Select(source => source.Url));
    }

    [Theory]
    [InlineData("https://example.com/feed.xml,https://example.org/atom.xml")]
    [InlineData("https://example.com/feed.xml , https://example.org/atom.xml")]
    [InlineData("https://example.com/feed.xml;https://example.org/atom.xml")]
    public void ParseRssSources_AcceptsPunctuationSeparatedUrls(string input)
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(input);

        Assert.Equal(
            ["https://example.com/feed.xml", "https://example.org/atom.xml"],
            parsed.Select(source => source.Url));
    }

    [Fact]
    public void ParseRssSources_AcceptsOneFeedPerLineWithOptionalNames()
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            "https://example.com/feed.xml | Example\nhttps://example.org/atom.xml Other feed");

        Assert.Collection(parsed,
            first => Assert.Equal("Example", first.DisplayName),
            second => Assert.Equal("Other feed", second.DisplayName));
    }

    [Theory]
    [InlineData(" | ", "Example")]
    [InlineData(" | ", "Example archive at https://example.com/archive")]
    [InlineData(" ", "Example archive at https://example.com/archive")]
    [InlineData(",", "Archive https://example.com/archive")]
    public void ParseRssSources_AcceptsMultipleUrlsOnALineInBulkFiles(string separator, string displayName)
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            $"https://example.com/feed.xml{separator}{displayName}\nhttps://example.org/atom.xml https://example.net/news.xml");

        Assert.Equal(
            ["https://example.com/feed.xml", "https://example.org/atom.xml", "https://example.net/news.xml"],
            parsed.Select(source => source.Url));
        Assert.Equal(displayName, parsed[0].DisplayName);
        Assert.Null(parsed[1].DisplayName);
        Assert.Null(parsed[2].DisplayName);
    }

    [Fact]
    public void ParseRssSources_AcceptsCsvUrlAndDisplayName()
    {
        SubscriptionInputParser.RssSource parsed = Assert.Single(
            SubscriptionInputParser.ParseRssSources("https://example.com/feed.xml,Example feed"));

        Assert.Equal("https://example.com/feed.xml", parsed.Url);
        Assert.Equal("Example feed", parsed.DisplayName);
    }

    [Fact]
    public void ParseRssSources_PreservesUrlsWithCaseSensitivePaths()
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            "https://EXAMPLE.com/Feed.xml\nhttps://example.com/feed.xml\nhttps://example.com/Feed.xml");

        Assert.Equal(
            ["https://EXAMPLE.com/Feed.xml", "https://example.com/feed.xml"],
            parsed.Select(source => source.Url));
    }

    [Fact]
    public void ParseRssSources_PreservesCaseSensitivePathsInSpaceSeparatedUrls()
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            "https://example.com/Feed.xml https://example.com/feed.xml");

        Assert.Equal(
            ["https://example.com/Feed.xml", "https://example.com/feed.xml"],
            parsed.Select(source => source.Url));
    }

    [Theory]
    [InlineData("https://example.com/feed.xml#news https://example.com/feed.xml#releases")]
    [InlineData("https://example.com/feed.xml#news\nhttps://example.com/feed.xml#releases")]
    public void ParseRssSources_IgnoresFragmentsWhenDeduplicating(string input)
    {
        SubscriptionInputParser.RssSource source = Assert.Single(SubscriptionInputParser.ParseRssSources(input));

        Assert.Equal("https://example.com/feed.xml", source.Url);
    }

    [Fact]
    public void ParseRssSources_PreservesQueryWhenRemovingFragments()
    {
        IReadOnlyList<SubscriptionInputParser.RssSource> parsed = SubscriptionInputParser.ParseRssSources(
            "https://example.com/feed.xml?category=news#top\nhttps://example.com/feed.xml?category=releases#top");

        Assert.Equal(
            ["https://example.com/feed.xml?category=news", "https://example.com/feed.xml?category=releases"],
            parsed.Select(source => source.Url));
    }

    [Fact]
    public void ParseRssSources_RemovesFragmentFromSingleFeedWithDisplayName()
    {
        SubscriptionInputParser.RssSource source = Assert.Single(
            SubscriptionInputParser.ParseRssSources("https://example.com/feed.xml#news Example feed"));

        Assert.Equal("https://example.com/feed.xml", source.Url);
        Assert.Equal("Example feed", source.DisplayName);
    }
}
