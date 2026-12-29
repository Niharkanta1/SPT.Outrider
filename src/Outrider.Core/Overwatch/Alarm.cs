namespace Outrider.Core;

/// <summary>
/// Which shots a bot takes for shots at itself. The game tells a bot only about hits and a few near misses, so bots on their way
/// somewhere walked on while somebody shot at them.
/// </summary>
public static class AlarmRules
{
    /// <summary>Metres between a bullet and a body. Farther away everybody aims worse, and the crack is heard all the same.</summary>
    private const float Near = 2;
    private const float NearPerMetre = 0.02f;

    /// <summary>A bullet that hits the wall in front of the bot counts too.</summary>
    private const float WallBefore = 4;

    /// <summary>Members this close to the bot that is shot at are warned.</summary>
    public const float FriendsWithin = 35;

    /// <summary>The place a bot suspects is wrong by up to this part of the distance.</summary>
    public const float Error = 0.12f;

    /// <summary>What a bot learned from its own eyes is not replaced by a guess before this many seconds.</summary>
    public const float KnowsBetterFor = 4;

    /// <param name="direction">Of length 1.</param>
    /// <param name="reach">Metres to the first wall.</param>
    public static bool IsAimedAt(Vec3 gun, Vec3 direction, float reach, Vec3 chest)
    {
        float x = chest.X - gun.X, y = chest.Y - gun.Y, z = chest.Z - gun.Z;
        float along = x * direction.X + y * direction.Y + z * direction.Z;
        if (along <= 0 || along > reach + WallBefore)
        {
            return false;
        }

        float aside = x * x + y * y + z * z - along * along, most = Near + NearPerMetre * along;
        return aside <= most * most;
    }
}
