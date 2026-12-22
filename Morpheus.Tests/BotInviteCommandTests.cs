using Discord;
using Discord.Commands;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Morpheus.Database;
using Morpheus.Modules;
using Morpheus.Utilities;

namespace Morpheus.Tests;

[Collection("Environment variable tests")]
public class BotInviteCommandTests
{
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
