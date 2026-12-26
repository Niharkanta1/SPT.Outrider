using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// Lets the person at this machine watch bots without dying: their own body takes no damage. For testing only.
/// Never touches other players, and does nothing on a Fika client or a headless.
/// </summary>
internal sealed class Practice(PluginSettings settings, RaidRole role, ManualLogSource log)
{
    private float? _before;

    /// <summary>The scripted test needs it, whatever the setting says.</summary>
    public bool Forced { get; set; }

    /// <summary>It was on for at least a part of this raid.</summary>
    public bool WasOn { get; private set; }

    public void EverySecond()
    {
        bool wanted = (settings.Practice.Value || Forced) && role.RunsAi() && role != RaidRole.Headless;
        if ((!wanted && _before is null) || Singleton<GameWorld>.Instance.MainPlayer is not { } player || player == null
            || player.ActiveHealthController is not { } health)
        {
            return;
        }

        if (wanted && health.DamageCoeff != 0)
        {
            _before ??= health.DamageCoeff;
            health.SetDamageCoeff(0);
            WasOn = true;
            log.LogMessage("[Practice] On: you take no damage.");
        }
        else if (!wanted && _before is { } before)
        {
            health.SetDamageCoeff(before);
            _before = null;
            log.LogMessage("[Practice] Off: you take damage again.");
        }
    }
}
