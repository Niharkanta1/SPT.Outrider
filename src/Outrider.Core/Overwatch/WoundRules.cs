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

    /// <summary>A light bleeding can wait: a fight rarely lasts long enough for it to matter.</summary>
    public static bool CanWait(WoundState wounds) => !wounds.HeavyBleeding && wounds.Health >= LeastHealth && wounds.Vital >= LeastVital;

    public static bool ShouldStop(WoundState wounds, float running) => CanWait(wounds) && running < NearlyDone;
}
