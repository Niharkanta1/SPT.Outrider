using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// A feature that may ask to control bots. Core decides who gets a bot; modules never call each other.
/// An exception turns off only the module that threw it, until the raid ends.
/// </summary>
internal interface IBotModule
{
    ModuleId Id { get; }

    /// <summary>Asks for the bot, or returns null. Repeated at every evaluation while the bot is held.</summary>
    ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot);

    /// <summary>The module now controls the bot.</summary>
    void Start(BotHandle bot, float now);

    /// <summary>Runs about ten times a second while the module controls the bot.</summary>
    /// <returns>Why the module is finished with the bot, or null to continue.</returns>
    string? Tick(BotHandle bot, float now);

    /// <summary>The lease ended. Core stops the bot and restarts its native brain afterwards.</summary>
    void Stop(BotHandle bot, string reason, float now);

    /// <summary>Runs about ten times a second, whether or not the module controls any bot.</summary>
    void Update(float now);

    void BotRemoved(BotHandle bot, bool died, float now);

    void RaidEnded(float now);
}

/// <summary>Stands in for a module that is not built yet. Never asks for a bot.</summary>
internal sealed class StubModule(ModuleId id) : IBotModule
{
    public ModuleId Id => id;

    public ActivityRequest? Propose(BotHandle bot, in BotSnapshot snapshot) => null;

    public void Start(BotHandle bot, float now)
    {
    }

    public string? Tick(BotHandle bot, float now) => "not built";

    public void Stop(BotHandle bot, string reason, float now)
    {
    }

    public void Update(float now)
    {
    }

    public void BotRemoved(BotHandle bot, bool died, float now)
    {
    }

    public void RaidEnded(float now)
    {
    }
}
