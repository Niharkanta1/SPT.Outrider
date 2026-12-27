using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// The first use of code and of game classes takes tens of milliseconds. Doing it while the raid loads
/// keeps it out of the first fight. Runs once per game start and calls no game function.
/// </summary>
internal static class WarmUp
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private static readonly Type[] GameClasses =
    [
        typeof(EFT.BotMemory), typeof(EnemyInfo), typeof(BotReload), typeof(BotWeaponManager), typeof(BotMedecine), typeof(BotFirstAid),
        typeof(BotSurgicalKit), typeof(BotAbstractMeds), typeof(BotCoversData), typeof(CustomNavigationPoint), typeof(GroupPoint),
        typeof(BotLay), typeof(BotCurrentSettings), typeof(BotSettingsInGameModif), typeof(BotAimingData), typeof(AimingManager), typeof(ShootData), typeof(BotMover), typeof(BotSteering), typeof(LayersMaskController),
        typeof(BotTilt), typeof(BotFollower), typeof(BotStandBy), typeof(BotDeadBodyWork), typeof(DeadBody), typeof(ShootFromPlace), typeof(BotShootFromPlace),
    ];

    private static bool _done;

    /// <returns>Milliseconds it took, or null when it was already done.</returns>
    public static double? Run()
    {
        if (_done)
        {
            return null;
        }

        _done = true;
        long start = Stopwatch.GetTimestamp();
        foreach (Type type in GameClasses)
        {
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        }

        foreach (Type type in typeof(WarmUp).Assembly.GetTypes().Concat(typeof(DecisionEngine).Assembly.GetTypes()))
        {
            if (type.ContainsGenericParameters)
            {
                continue;
            }

            foreach (MethodBase method in type.GetMethods(All).Concat<MethodBase>(type.GetConstructors(All)))
            {
                if (!method.IsAbstract && !method.ContainsGenericParameters && !method.IsStaticConstructor())
                {
                    RuntimeHelpers.PrepareMethod(method.MethodHandle);
                }
            }
        }

        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static bool IsStaticConstructor(this MethodBase method) => method.IsConstructor && method.IsStatic;
}
