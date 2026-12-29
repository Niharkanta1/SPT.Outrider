using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// Lets the person at this machine watch bots without being an enemy of anybody. The game judges everybody again and again,
/// so its bots have to forget the person each time. For testing only; never touches other players.
/// </summary>
internal sealed class Unseen(PluginSettings settings, RaidRole role, ManualLogSource log)
{
    private bool _failed;

    /// <summary>Staged fights need it, whatever the setting says.</summary>
    public bool Forced { get; set; }

    /// <summary>It was on for at least a part of this raid.</summary>
    public bool WasOn { get; private set; }

    /// <summary>Times a bot had to forget the person.</summary>
    public int Forgotten { get; private set; }

    /// <summary>About ten times a second, before a bot that has just noticed somebody can shoot.</summary>
    public void Update(IEnumerable<BotHandle> bots)
    {
        if (_failed || !(settings.Unseen.Value || Forced) || !role.RunsAi() || role == RaidRole.Headless
            || Singleton<GameWorld>.Instance.MainPlayer is not { } you || you == null)
        {
            return;
        }

        if (!WasOn)
        {
            WasOn = true;
            log.LogMessage("[Unseen] On: bots do not count you as an enemy.");
        }

        try
        {
            foreach (BotHandle bot in bots)
            {
                if (bot.IsAlive() && !bot.Asleep && bot.Ignore(you))
                {
                    Forgotten++;
                }
            }
        }
        catch (Exception error)
        {
            _failed = true;
            log.LogError($"[Unseen] Failed; bots can see you again in this raid: {error}");
        }
    }
}
