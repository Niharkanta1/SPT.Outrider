namespace Outrider.Core;

/// <summary>Decides which hits between bots do no damage.</summary>
public static class FriendRules
{
    /// <param name="squad">Both follow the same leader, or one leads the other.</param>
    /// <param name="sameKind">Two USEC, two BEAR, two scavs and so on. Squads of one side may still be enemies.</param>
    /// <param name="enemies">One of them counts the other as an enemy, or is after it right now.</param>
    public static bool AreFriends(bool squad, bool sameKind, bool enemies) => !enemies && (squad || sameKind);
}
