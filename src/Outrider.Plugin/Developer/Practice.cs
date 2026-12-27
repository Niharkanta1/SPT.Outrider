using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// Lets the person at this machine watch bots without dying: their own body takes no damage
/// and never tires. For testing only.
/// Never touches other players, and does nothing on a Fika client or a headless.
/// </summary>
internal sealed class Practice(PluginSettings settings, RaidRole role, ManualLogSource log)
{
    private float? _before;
    private bool _tireless;

    /// <summary>The scripted test needs it, whatever the setting says.</summary>
    public bool Forced { get; set; }

    /// <summary>It was on for at least a part of this raid.</summary>
    public bool WasOn { get; private set; }

    public void EverySecond()
    {
        bool wanted = (settings.Practice.Value || Forced) && role.RunsAi() && role != RaidRole.Headless;
        if ((!wanted && _before is null && !_tireless) || Singleton<GameWorld>.Instance.MainPlayer is not { } player || player == null
            || player.ActiveHealthController is not { } health)
        {
            return;
        }

        SetTireless(player, wanted);
        if (wanted && health.DamageCoeff != 0)
        {
            _before ??= health.DamageCoeff;
            health.SetDamageCoeff(0);
            WasOn = true;
            log.LogMessage("[Practice] On: you take no damage and your stamina does not run out.");
        }
        else if (!wanted && _before is { } before)
        {
            health.SetDamageCoeff(before);
            _before = null;
            log.LogMessage("[Practice] Off: you take damage again.");
        }
    }

    /// <summary>
    /// The game's own force mode: nothing uses up stamina, and it still recovers. Repeated every second,
    /// in case the game resets it.
    /// </summary>
    private void SetTireless(Player player, bool wanted)
    {
        if ((!wanted && !_tireless) || player.Physical is not { } body)
        {
            return;
        }

        Force(body.Stamina, wanted);
        Force(body.HandsStamina, wanted);
        Force(body.Oxygen, wanted);
        _tireless = wanted;
    }

    private static void Force(Stamina? stamina, bool on)
    {
        if (stamina is not null && stamina.ForceMode != on)
        {
            stamina.ForceMode = on;
        }
    }
}
