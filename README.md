# Morpheus
[![Join the chat at https://discord.gg/nU63sFMcnX](https://img.shields.io/discord/1165553796223602708?style=flat-square&logo=discord&logoColor=white&label=Discord&color=%237289DA&link=https%3A%2F%2Fdiscord.gg%2FnU63sFMcnX)](https://discord.gg/nU63sFMcnX) 

Morpheus is a feature-rich Discord bot written in C# using Discord.NET and Entity Framework Core. It provides moderation helpers, a quotes subsystem with approval workflows, activity tracking, interactions (buttons/menus), and utility commands — all driven by a PostgreSQL database.

Key features include: quote submission & approval, per-quote voting/rating, guild-configurable approval channels, user activity jobs, and extensible command modules.

## Commands

A full, auto-generated list of bot commands and metadata is available in the repository: [COMMANDS.md](./COMMANDS.md).

Click the link to view command summaries, aliases, parameters, and rate limits.

## Create a custom emoji from an image

Attach an image to a message with `!addemoji happy_cat`, or reply to a message containing an image attachment or a Discord image preview with the same command. Replace `!` with your server's command prefix if it differs. Omit the name to use the filename when possible. Morpheus adds a numeric suffix if the name is already taken.

Both you and Morpheus need the Create Expressions permission in the server. Still images are converted to PNG and scaled to fit within 128 × 128 pixels. Animated GIF and WebP files keep their frames and must be 256 KiB or smaller.

## Notable characteristics

### A deeply nuanced XP system (arguably the most advanced of any Discord bot)
Morpheus evaluates messages through multiple, complementary signals designed to reward thoughtful contributions and de‑incentivize spam:

- Diminishing returns for length: XP grows with message length but tapers logarithmically, so very long messages don’t blow out the scale.
- Quality and anti‑spam signals:
	- Similarity suppression via 64‑bit SimHash on normalized trigram shingles to penalize near‑duplicates and copypasta.
	- Time‑gap smoothing with a logarithmic 0–5s recovery curve to discourage burst spam while keeping normal chat flow rewarding.
	- Typing‑speed cap (WPM) to reduce XP for unrealistically fast, low‑effort sequences.
- Context‑aware baselines: Each guild maintains an exponential moving average (EMA) of message length (N≈500), so “long” and “short” are relative to that server’s culture.
- Per‑user analytics: Per‑guild message count, average message length, and EMA are tracked and surfaced in leaderboards and graphs.

The result is balanced progression that feels fair across servers with different norms, while being robust against obvious gaming tactics.

### Leaderboards you’ll actually use
- XP leaderboards (guild/global) for all‑time and past N days.
- Messages‑sent leaderboards (guild/global) for all‑time and past N days.
- Average message length leaderboards (guild all‑time and global all‑time, globally weighted by message count).
- Unlimited pagination and “your rank” shown in every leaderboard.

Example commands: `leaderboard`, `leaderboardpast`, `globalleaderboard`, `globalleaderboardpast`,
`leaderboardmessages`, `leaderboardmessagespast`, `globalleaderboardmessages`, `globalleaderboardmessagespast`,
`leaderboardavglength`, `globalleaderboardavglength`.

### Quotes and level-up messages

Quotes
- Members can submit text quotes with `addquote` once they reach the server's minimum level, which defaults to 5. Administrators bypass the level requirement and can change it with `setquoteminlevel <level>`. Set it to 0 to let members submit at any level.
- Quotes are stored per guild and can be shared globally by guilds that opt in.
- Submissions may require approval: a configurable approvals channel can be set per guild and add/remove requests post an approval message with interactive buttons so members can vote. Approval thresholds (add/remove required approvals) are configurable.
- Administrators may bypass approvals or force-approve/remove when permitted. Quotes support upvote/downvote and numeric rating commands; aggregated scores are used by commands like `quoteoftheday`, `quoteoftheweek`, `quoteofthemonth`, and the `listquotes` / `listquotesglobal` listings.

Level-up messages
- Level-up announcements are guild-configurable. Admins can set a channel to receive automatic level-up notifications and an optional separate channel for level-up quote posts.
- All channel targets and related toggles are stored in the guild configuration and can be changed via the guild administration commands (see `GuildModule`).
- There is also an administrative command to invalidate the XP of a specific message (reply to the message to run it); this will zero the recorded XP for that message and adjust the affected user totals.

### Activity graphs that scale
- Per‑day and cumulative XP charts for top users; also 7‑day rolling averages for smoother trends.
- Guild and global variants, with optional explicit date ranges and a configurable maximum window (ACTIVITY_GRAPHS_MAX_DAYS).
- Fast aggregation and PNG output suitable for quick sharing.
- The possibility to mention any list of users for a given graph.

### Automatic activity roles (daily)
- Administrators can enable activity roles with `!toggleactivityroles`. Use your server's command prefix in place of `!` if it differs. Morpheus needs the Manage Roles permission.
- Morpheus ranks current non-bot members by total XP earned in that server over the past 30 days, highest first. Members need a positive XP total to qualify. The top 1%, 5%, 10%, 20%, and 30% roles are cumulative, so a member can earn several roles. Morpheus calculates each tier as a percentage of eligible members and rounds up to a whole member.
- The daily job creates missing roles, compares current non-bot role holders with the latest rankings, and adds or removes roles where assignments differ.

### A dynamic, XP-driven economy
Morpheus features a fully integrated economic system where value is directly tied to server activity:

- **Universal Basic Income (UBI):** A central pool of wealth is periodically distributed to all users. This pool is funded by a 0.01% daily wealth tax on all liquid balances, stock trading fees, profit taxes, and generous user donations.
- **Social-Stock Market:** Buy and sell "shares" of users, channels, or entire guilds. Stock prices are algorithmically determined by XP production: if an entity is more active today than their 7-day average, their stock price rises. Daily fluctuations are capped at ±10% to maintain stability.
- **High-Stakes Interaction:**
    - **Stealing:** Risk your own capital to attempt to pickpocket or heist other users. Success depends on the victim's "paranoia" (whether they've been robbed recently). Failure results in a settlement payment to the victim.
    - **Slots:** Gamble against the server's "Slots Vault" — a central bank that grows with losses and pays out from its own reserves.
- **Wealth Transfers:** Securely send money to other users, with a 5% fee (contributed to the UBI pool) to discourage circular loops and encourage a healthy velocity of money.

## MCP server

Morpheus can expose a standard Model Context Protocol server at
`/api/mcp`. Its standalone `MCP_API_URLS` listener defaults to
`http://127.0.0.1:5268`, and the endpoint is disabled unless `MCP_API_KEY` is
set. Clients authenticate through the `Authorization` header using the configured
bearer token.

Browser origins are restricted by `MCP_ALLOWED_ORIGINS` (a comma-separated
list of exact `http` or `https` origins), and requests are rate limited by
`MCP_RATE_LIMIT_PER_MINUTE` (default: 60). Read-only tools expose aggregate
guild/activity data, approved quotes, and a live registry-derived command
manifest. Leaderboards use the canonical Morpheus text commands through
`run_command` rather than a separate MCP query implementation.

The `run_command` tool supports every non-hidden Morpheus text command and
alias. Its default `validate` mode runs the normal Discord.Net command lookup,
permission/cooldown preconditions, and argument parser without invoking the
command body. Live `execute` mode is disabled unless
`MCP_COMMAND_EXECUTION_ENABLED=true`; it requires an idempotency key, captures
the invoking channel's replies for the MCP client, and can perform the same
database, Discord, file, and network side effects as the corresponding text
command. Caller permissions are always resolved from Morpheus's current Discord
session rather than accepted from the MCP request.

The API key authorizes the complete MCP tool surface and should be shared only
with trusted clients. Rate limiting uses the direct client IP address; reverse
proxies should preserve distinct trusted client connections or configure
forwarded headers at the deployment boundary.

The endpoint uses MCP Streamable HTTP and supports standard methods including
`initialize`, `tools/list`, and `tools/call`.

See [MCP command integration](./docs/MCP_COMMANDS.md) before enabling command
execution or connecting an MCP client.

## Discord gateway watchdog

Morpheus monitors the Discord gateway connection and exits when it remains in
any non-connected state for five minutes. Container deployments should use a
restart policy such as `unless-stopped` so a gateway connection that becomes
stuck after a network outage is recovered automatically.

| Environment variable | Default | Configuration |
| --- | --- | --- |
| `DISCORD_GATEWAY_WATCHDOG_ENABLED` | `true` | Set to `false` to disable |
| `DISCORD_GATEWAY_WATCHDOG_TIMEOUT_SECONDS` | `300` | 30–3600 whole seconds |
| `DISCORD_GATEWAY_WATCHDOG_CHECK_INTERVAL_SECONDS` | `15` | 1–60 whole seconds, strictly less than the timeout |

Morpheus uses the default for any timing setting that is unset, blank, or cannot
be parsed as an integer. It validates the resulting settings at startup, even
when the watchdog is disabled. Values outside the allowed ranges or a check
interval equal to or greater than the timeout prevent startup.

## Contributing


Contributions welcome! If you'd like to contribute bug fixes, new features, or improvements, please read the contributing guide for setup, workflow, and expectations: [CONTRIBUTING.md](./CONTRIBUTING.md).

Any help is appreciated — small PRs and clear descriptions make reviews faster.
