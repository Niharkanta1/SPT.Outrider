using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>One thing that <see cref="Overwatch"/> can do with a bot. At most one runs per bot.</summary>
internal interface ICombatBehaviour
{
    /// <returns>Why the behaviour wants the bot, or null.</returns>
    string? Wants(BotHandle bot, in BotSnapshot snapshot);

    void Start(BotHandle bot, float now);

    /// <returns>Why the native brain must have the bot back at once, or null.</returns>
    string? Interruption(BotHandle bot, in BotSnapshot snapshot);

    /// <summary>About ten times a second.</summary>
    /// <returns>How it ended, or null while it goes on.</returns>
    string? Tick(BotHandle bot, float now);

    void Stop(BotHandle bot, string reason, float now);

    /// <summary>The bot is gone and must not be touched.</summary>
    void Forget(BotHandle bot, string reason, float now);
}
