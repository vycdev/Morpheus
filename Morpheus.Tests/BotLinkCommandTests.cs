using Discord;
using Discord.Commands;
using Discord.WebSocket;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Morpheus.Database;
using Morpheus.Extensions;
using Morpheus.MCP;
using Morpheus.Modules;
using Morpheus.Utilities;
using System.Reflection;

namespace Morpheus.Tests;

[Collection("Environment variable tests")]
public class BotLinkCommandTests
{
    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData("", " ", "", "\t")]
    [InlineData("https://example.com", null, " ", "https://discord.gg/example")]
    [InlineData("https://example.com", "https://github.com/example/bot", "https://example.com/invite", "https://discord.gg/example")]
    public async Task Info_OnlyShowsConfiguredLinks(string? website, string? repository, string? invite, string? support)
    {
        (string Key, string Label, string? Url)[] links =
        [
            ("WEBSITE", "Website", website),
            ("GITHUB_REPO_URL", "GitHub Repository", repository),
            ("BOT_INVITE_URL", "Invite Link", invite),
            ("BOT_SUPPORT_SERVER_URL", "Support Discord Server", support)
        ];
        string?[] originalValues = links.Select(link => Env.Variables.GetValueOrDefault(link.Key)).ToArray();
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        await using DB db = new(new DbContextOptions<DB>());
        await using DiscordSocketClient client = new();
        IUserMessage message = DiscordProxy.Create<IUserMessage>((method, _) => DiscordProxy.DefaultValue(method.ReturnType));
        RecordingMiscModule module = new(new CommandService(), services, db);
        SetCurrentUser(client);
        ((IModuleBase)module).SetContext(new SocketCommandContextExtended(client, message, null, null));

        try
        {
            foreach (var (key, _, url) in links)
            {
                if (url is null)
                    Env.Variables.Remove(key);
                else
                    Env.Variables[key] = url;
            }

            await module.Info();

            Embed embed = Assert.IsType<Embed>(module.ReplyEmbed);
            Assert.Equal("Morpheus", embed.Title);
            Assert.Contains("Version:", embed.Description);
            Assert.Equal(links.Any(link => !string.IsNullOrWhiteSpace(link.Url)), embed.Description.Contains("**Links:**"));
            foreach (var (_, label, url) in links)
            {
                if (string.IsNullOrWhiteSpace(url))
                    Assert.DoesNotContain($"[{label}]", embed.Description);
                else
                    Assert.Contains($"[{label}]({url})", embed.Description);
            }
        }
        finally
        {
            for (int i = 0; i < links.Length; i++)
            {
                if (originalValues[i] is { } originalValue)
                    Env.Variables[links[i].Key] = originalValue;
                else
                    Env.Variables.Remove(links[i].Key);
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("https://discord.com/oauth2/authorize?client_id=123&scope=bot")]
    public async Task GetBotInviteLink_HandlesOptionalConfiguration(string? inviteUrl)
    {
        const string key = "BOT_INVITE_URL";
        bool hadOriginalValue = Env.Variables.TryGetValue(key, out string? originalValue);
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        await using DB db = new(new DbContextOptions<DB>());
        RecordingMiscModule module = new(new CommandService(), services, db);

        try
        {
            if (inviteUrl is null)
                Env.Variables.Remove(key);
            else
                Env.Variables[key] = inviteUrl;

            await module.GetBotInviteLink();

            if (string.IsNullOrWhiteSpace(inviteUrl))
            {
                Assert.Equal("Bot invite link is not configured.", module.ReplyText);
                Assert.Null(module.ReplyEmbed);
            }
            else
            {
                Assert.Equal($"Click [here]({inviteUrl}) to invite the bot to your server.", module.ReplyEmbed?.Description);
            }
        }
        finally
        {
            if (hadOriginalValue)
                Env.Variables[key] = originalValue!;
            else
                Env.Variables.Remove(key);
        }
    }

    private static void SetCurrentUser(DiscordSocketClient client)
    {
        // Discord.Net normally creates the socket user when it connects to Discord.
        Type globalUserType = typeof(SocketUser).Assembly.GetType("Discord.WebSocket.SocketGlobalUser")!;
        const BindingFlags constructorFlags = BindingFlags.Instance | BindingFlags.NonPublic;
        object globalUser = globalUserType.GetConstructor(constructorFlags, [typeof(DiscordSocketClient), typeof(ulong)])!
            .Invoke([client, 1UL]);
        object bot = typeof(SocketSelfUser).GetConstructor(constructorFlags, [typeof(DiscordSocketClient), globalUserType])!
            .Invoke([client, globalUser]);
        typeof(DiscordSocketClient).GetProperty(nameof(DiscordSocketClient.CurrentUser), typeof(SocketSelfUser))!
            .SetValue(client, bot);
    }

    private sealed class RecordingMiscModule(CommandService commands, IServiceProvider services, DB db)
        : MiscModule(commands, services, db)
    {
        public string? ReplyText { get; private set; }
        public Embed? ReplyEmbed { get; private set; }

        protected override Task<IUserMessage> ReplyAsync(
            string? message = null,
            bool isTTS = false,
            Embed? embed = null,
            RequestOptions? options = null,
            AllowedMentions? allowedMentions = null,
            MessageReference? messageReference = null,
            MessageComponent? components = null,
            ISticker[]? stickers = null,
            Embed[]? embeds = null,
            MessageFlags flags = MessageFlags.None)
        {
            ReplyText = message;
            ReplyEmbed = embed;
            return Task.FromResult<IUserMessage>(null!);
        }
    }
}
