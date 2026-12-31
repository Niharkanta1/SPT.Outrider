namespace Outrider.Core;

/// <summary>What decides whether a wound can wait until a fight is over.</summary>
/// <param name="Health">Of the whole body, 0 to 1.</param>
/// <param name="Vital">Of the head or the chest, whichever is worse, 0 to 1.</param>
public readonly record struct WoundState(float Health, float Vital, bool HeavyBleeding);

/// <summary>Keeps bots from treating light wounds in front of an enemy.</summary>
public static class WoundRules
{
    /// <summary>First aid stays forbidden this long after the enemy was last in sight or shooting.</summary>
    public const float WaitAfterFight = 2;

    /// <summary>The game looks for new wounds only every 20 s, which is too long to overlook a heavy bleeding.</summary>
    public const float CheckEvery = 2;
    private const float LeastHealth = 0.5f;
    private const float LeastVital = 0.4f;

    /// <summary>First aid takes 6 s. Close to its end, stopping costs as much time as finishing.</summary>
    private const float NearlyDone = 4;
    private const float FightLasts = 35;
    private const float FightReach = 120;
    private const float ShotsLast = 20;

    /// <summary>Metres. A living enemy this close comes back, whenever it was seen last.</summary>
    private const float AtTheDoor = 25;

    /// <summary>Shots this close mean a fight, whoever fights.</summary>
    public const float ShotsWithin = 60;

    /// <summary>Surgery takes 18 to 20 s. This far in, finishing is quicker than fighting with a destroyed leg.</summary>
    private const float SurgeryNearlyDone = 14;

    /// <summary>Seconds between two injectors, and between two painkillers.</summary>
    public const float InjectorPause = 150;
    public const float PainkillerPause = 240;
    private const float InjectorBelow = 0.6f;
    private const float InjectorQuiet = 1.5f;

    /// <summary>A light bleeding can wait: a fight rarely lasts long enough for it to matter.</summary>
    public static bool CanWait(WoundState wounds) => !wounds.HeavyBleeding && wounds.Health >= LeastHealth && wounds.Vital >= LeastVital;

    /// <summary>
    /// Surgery takes about 20 s without a weapon. In all recordings up to 2026-12-30 bots were hit during 17 of 83 surgeries begun within
    /// 20 s of seeing an enemy, but during 6 of 101 begun later. A bot whose enemy just died has no enemy, but the friends of the dead one
    /// are often near, so what counts is the last fight, not whether there is an enemy now.
    /// </summary>
    /// <param name="sinceFight">Seconds since the bot or its group saw an enemy, or somebody shot at the bot.</param>
    /// <param name="fightDistance">Metres to the enemy then.</param>
    /// <param name="sinceShots">Seconds since the last shot within <see cref="ShotsWithin"/>.</param>
    /// <param name="enemyDistance">Metres to the present enemy; very large without one.</param>
    public static bool IsTooCloseForSurgery(float sinceFight, float fightDistance, float sinceShots, float enemyDistance, bool underFire) =>
        underFire || (sinceFight < FightLasts && fightDistance < FightReach) || sinceShots < ShotsLast || enemyDistance < AtTheDoor;

    /// <summary>A fight has come to a bot during its surgery.</summary>
    public static bool ShouldStopSurgery(bool danger, float running) => danger && running < SurgeryNearlyDone;

    /// <summary>In a fight an injector takes 3 s instead of 20 for surgery, and helps against the pain.</summary>
    /// <param name="sinceDanger">Seconds since the bot saw its enemy or was hit.</param>
    public static bool WantsInjector(float health, bool destroyed, float sinceDanger) =>
        (destroyed || health < InjectorBelow) && sinceDanger >= InjectorQuiet;

    public static bool ShouldStop(WoundState wounds, float running) => CanWait(wounds) && running < NearlyDone;
}
