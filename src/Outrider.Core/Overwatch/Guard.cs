namespace Outrider.Core;

/// <param name="FriendWithin">A bot notices a friend who treats itself this near.</param>
/// <param name="PostWithin">The place to watch from is this near to the friend.</param>
/// <param name="ThreatNearest">Nearer than this, fighting comes before guarding.</param>
/// <param name="LeastHealth">A badly hurt bot looks after itself.</param>
/// <param name="Grace">Between two wounds the friend stops for 5 s. The guard stays.</param>
/// <param name="LongestTime">Surgery takes half a minute, first aid 6 s per wound.</param>
public sealed record GuardSettings(
    float FriendWithin = 30,
    float PostWithin = 12,
    float LongestWay = 25,
    float ThreatNearest = 8,
    float ThreatFarthest = 120,
    float LeastHealth = 0.4f,
    float Grace = 6,
    float LongestTime = 60,
    float Pause = 5);

/// <summary>One member watches the enemy's side while another treats itself. Contains no game calls.</summary>
public static class GuardRules
{
    public static bool Suits(float toFriend, float toThreat, float health, GuardSettings settings) =>
        toFriend <= settings.FriendWithin && toThreat >= settings.ThreatNearest && toThreat <= settings.ThreatFarthest && health >= settings.LeastHealth;

    /// <summary>How good a place is to guard from; lower is better, null is useless. Whether the threat can be seen from it is a slower check.</summary>
    public static float? Score(Vec3 self, Vec3 friend, Vec3 threat, Vec3 place, GuardSettings settings)
    {
        float way = self.DistanceTo(place);
        float near = friend.DistanceTo(place);
        if (way > settings.LongestWay || near > settings.PostWithin || threat.DistanceTo(place) < settings.ThreatNearest)
        {
            return null;
        }

        // In front of the friend is better than behind, but nobody has to run at the enemy.
        float front = Math.Clamp(friend.DistanceTo(threat) - threat.DistanceTo(place), -6, 6);
        return way + (near * 0.3f) - front;
    }

    /// <returns>Why the guard ends, or null.</returns>
    /// <param name="sinceTreatment">Seconds since the friend last treated a wound; 0 while it does.</param>
    public static string? End(float sinceTreatment, float sinceStart, bool friendLives, GuardSettings settings) =>
        !friendLives ? "friend died"
        : sinceTreatment > settings.Grace ? Done
        : sinceStart > settings.LongestTime ? "took too long"
        : null;

    public const string Done = "friend is ready";

    /// <summary>Two bots belong together when one leads the other or both follow the same. Bots without any leader go by the game's group.</summary>
    /// <param name="leader">Number of the leader, or null for a bot that follows nobody.</param>
    public static bool AreTogether(int body, int? leader, int otherBody, int? otherLeader, bool sameGroup) =>
        leader is null && otherLeader is null ? sameGroup : (leader ?? body) == (otherLeader ?? otherBody);
}
