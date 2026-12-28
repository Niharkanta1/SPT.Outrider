namespace Outrider.Core;

/// <param name="LeastTime">Seconds without any effect before the boldest bots do something else.</param>
/// <param name="CautiousTime">Seconds that the most careful ones wait longer.</param>
/// <param name="SamePlace">Moving less than this counts as staying.</param>
/// <param name="NewsWithin">Somebody of the group saw the enemy at most this many seconds ago.</param>
/// <param name="Effect">A drop of the enemy's health, 0 to 1, that counts as an effect.</param>
/// <param name="MovedEnough">From here on, seeing the enemy again means a new line of fire.</param>
public sealed record StandoffSettings(
    float LeastTime = 25,
    float CautiousTime = 20,
    float SamePlace = 4,
    float NewsWithin = 10,
    float Effect = 0.02f,
    float LeastHealth = 0.4f,
    float MovedEnough = 15,
    float LongestTime = 45,
    float Pause = 20);

/// <summary>
/// Notices a duel that leads nowhere: the same enemy from the same place, no hit on either side. That happens through armoured
/// glass and gaps too narrow for bullets, and the game's bots then shoot for minutes. Contains no game calls.
/// </summary>
public sealed class StandoffClock
{
    private int _enemy;
    private Vec3 _place;
    private float _health;
    private float _since;

    public Vec3 Place => _place;

    /// <param name="sinceHit">Seconds since the bot itself was hit.</param>
    /// <returns>Seconds without effect.</returns>
    public float Update(float now, int enemy, Vec3 place, float enemyHealth, float sinceHit, StandoffSettings settings)
    {
        if (enemy != _enemy || place.DistanceTo(_place) > settings.SamePlace || enemyHealth < _health - settings.Effect || sinceHit < now - _since)
        {
            Restart(now, enemy, place, enemyHealth);
        }

        // Healing of the enemy is no effect of ours, but the next hit must count from there.
        _health = Math.Max(_health, enemyHealth);
        return now - _since;
    }

    public void Restart(float now, int enemy, Vec3 place, float enemyHealth) => (_since, _enemy, _place, _health) = (now, enemy, place, enemyHealth);
}

public static class StandoffRules
{
    private static readonly float[] Angles = [90, -90, 125, -125, 180];
    private static readonly float[] Distances = [30, 20];

    public static float Patience(Personality who, StandoffSettings settings) =>
        settings.LeastTime + ((100 - who.Aggression) / 100 * settings.CautiousTime);

    /// <summary>Places beside and behind the bot, for one that does not dare to go round its enemy.</summary>
    /// <param name="dice">Chooses the side that comes first.</param>
    public static IEnumerable<Vec3> Aside(Vec3 self, Vec3 enemy, float dice)
    {
        float x = enemy.X - self.X;
        float z = enemy.Z - self.Z;
        float length = MathF.Sqrt((x * x) + (z * z));
        if (length < 1)
        {
            yield break;
        }

        x /= length;
        z /= length;
        float side = dice < 0.5f ? -1 : 1;
        foreach (float distance in Distances)
        {
            foreach (float angle in Angles)
            {
                (float sin, float cos) = MathF.SinCos(side * angle * MathF.PI / 180);
                yield return new Vec3(self.X + (((x * cos) - (z * sin)) * distance), self.Y, self.Z + (((x * sin) + (z * cos)) * distance));
            }
        }
    }
}
