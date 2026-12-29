using Outrider.Core.Recording;

namespace Outrider.Core;

/// <summary>
/// The last enemy a bot knew about, and where it believed that enemy to be. The game drops both after about 50 s,
/// often while the bot still hides and heals. Holds only what the bot itself could know.
/// </summary>
public sealed class ContactMemory
{
    private const float SamePlace = 1;

    /// <summary>The game's number of that player or bot.</summary>
    public int Enemy { get; private set; }

    public bool Human { get; private set; }

    public Vec3 Place { get; private set; }

    /// <summary>When the bot last learned something new about it.</summary>
    public float Since { get; private set; }

    /// <summary>False once the bot looked into it, or the enemy is dead.</summary>
    public bool IsOpen { get; private set; }

    public void Learn(KnowledgeRecord known)
    {
        bool news = known.Enemy != Enemy || known.Sight != "NotVisible" || known.Believed.DistanceTo(Place) > SamePlace;
        if (news)
        {
            (Enemy, Human, Place, Since, IsOpen) = (known.Enemy, known.Human, known.Believed, known.Time, true);
        }
    }

    /// <summary>Somebody shoots at the bot or its friends from about there.</summary>
    /// <returns>False when the bot knows more already.</returns>
    public bool Suspect(int enemy, bool human, Vec3 place, float now)
    {
        if (IsOpen && now - Since < AlarmRules.KnowsBetterFor)
        {
            return false;
        }

        (Enemy, Human, Place, Since, IsOpen) = (enemy, human, place, now, true);
        return true;
    }

    public void Settle() => IsOpen = false;
}

public enum ContactPlan
{
    None,

    /// <summary>Stay and watch the direction it would come from.</summary>
    Watch,

    /// <summary>Go there and look.</summary>
    Search,
}

/// <summary>What a bot does about an enemy that only it still remembers.</summary>
public static class ContactRules
{
    private const float GoesFrom = 40;
    private const float HealthToGo = 0.5f;
    private const float WatchRange = 150;

    /// <param name="fromHome">Metres from the bot's post to the remembered place.</param>
    /// <param name="limit">Largest distance from its post that the bot searches.</param>
    public static ContactPlan Choose(ContactMemory memory, Personality personality, float now, Vec3 position, float health, float fromHome, float limit)
    {
        float distance = position.DistanceTo(memory.Place);
        if (!memory.IsOpen || now - memory.Since > personality.MemoryTime || distance < personality.Search.Nearest || distance > WatchRange)
        {
            return ContactPlan.None;
        }

        bool goes = personality.Aggression >= GoesFrom && health >= HealthToGo && distance <= personality.Search.Farthest && fromHome <= limit;
        return goes ? ContactPlan.Search : ContactPlan.Watch;
    }
}
