namespace Outrider.Core;

public enum Advantage
{
    None,
    Reloading,
    Healing,
    Hurt,
    Outnumbered,
}

/// <summary>What a bot can notice about its enemy. Leave out what it neither saw nor heard.</summary>
/// <param name="Health">0 to 1; 1 when unknown.</param>
/// <param name="Attackers">Members of the bot's group with the same enemy, itself included.</param>
public readonly record struct EnemyTrouble(bool Reloading, bool Healing, float Health, int Attackers);

/// <param name="NewsWithin">Seconds since the bot itself saw the enemy.</param>
/// <param name="LongestHop">Metres from one cover to the next.</param>
/// <param name="LeastGain">Metres that one hop must bring it closer.</param>
public sealed record PushSettings(
    float Nearest = 12,
    float Farthest = 60,
    float LeastHealth = 0.55f,
    float NewsWithin = 10,
    float SeesTroubleFor = 4,
    float HearsWithin = 25,
    float EnemyHurt = 0.45f,
    int Gang = 3,
    float ShortestHop = 4,
    float LongestHop = 18,
    float LeastGain = 5,
    float KeepAway = 6,
    int MostHops = 3,
    float LongestTime = 25,
    float LookTime = 1.2f,
    float Pause = 25);

/// <summary>A bot uses a moment of weakness: it runs from cover to cover towards its enemy. Contains no game calls.</summary>
public static class PushRules
{
    public static bool Suits(float distance, float health, float sinceSeen, PushSettings settings) =>
        distance >= settings.Nearest && distance <= settings.Farthest && health >= settings.LeastHealth && sinceSeen >= 0 && sinceSeen <= settings.NewsWithin;

    public static Advantage Find(EnemyTrouble enemy, PushSettings settings) =>
        enemy.Reloading ? Advantage.Reloading
        : enemy.Healing ? Advantage.Healing
        : enemy.Health <= settings.EnemyHurt ? Advantage.Hurt
        : enemy.Attackers >= settings.Gang ? Advantage.Outnumbered
        : Advantage.None;

    /// <summary>Asked once per chance. Bold bots take most of them, careful ones few.</summary>
    /// <param name="dice">0 to 1.</param>
    public static bool Dares(Personality who, float dice) => dice * 100 < (who.Aggression * 0.7f) + (who.Courage * 0.3f);

    /// <returns>Lower is better; null is useless.</returns>
    public static float? Score(Vec3 bot, Vec3 enemy, Vec3 place, PushSettings settings)
    {
        float way = bot.DistanceTo(place);
        float left = place.DistanceTo(enemy);
        float gain = bot.DistanceTo(enemy) - left;
        return way < settings.ShortestHop || way > settings.LongestHop || gain < settings.LeastGain || left < settings.KeepAway ? null : way - (gain * 1.5f);
    }
}
