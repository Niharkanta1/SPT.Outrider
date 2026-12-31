namespace Outrider.Core;

/// <summary>What a PMC is out for.</summary>
public enum Goal
{
    /// <summary>Go to a place with loot and search it.</summary>
    Loot,

    /// <summary>Go to a place that belongs to a task.</summary>
    Quest,

    /// <summary>Go where bosses live, an airdrop came down or much is to be had, and look for a fight.</summary>
    Hunt,

    /// <summary>Only with a sniper or marksman rifle: go to a high place, watch, then loot nearby.</summary>
    Overlook,

    /// <summary>Go to an exit and leave the raid.</summary>
    Leave,
}

/// <summary>What a scav does for the next minutes.</summary>
public enum Duty
{
    Guard,

    /// <summary>The game's own looting and strolling, within the leash.</summary>
    Roam,

    /// <summary>Goes to a neighbouring place, which becomes its post.</summary>
    Move,
}

/// <summary>In percent. They need not add up to 100.</summary>
public sealed record GoalShares(int Loot = 40, int Quest = 50, int Hunt = 10);

/// <summary>In percent; the rest guards.</summary>
public sealed record DutyShares(int Roam = 20, int Move = 10);

public static class GoalRules
{
    /// <summary>Groups dare more than a single PMC.</summary>
    private const float GroupHunts = 2;
    private const float SniperOverlooks = 0.4f;
    private const float RichLoot = 2;

    /// <param name="dice">0 to 1, two independent rolls.</param>
    public static Goal Draw(GoalShares shares, bool inGroup, bool sniper, (float First, float Second) dice)
    {
        if (sniper && dice.First < SniperOverlooks)
        {
            return Goal.Overlook;
        }

        float hunt = shares.Hunt * (inGroup ? GroupHunts : 1);
        float all = shares.Loot + shares.Quest + hunt;
        float left = dice.Second * all;
        return all <= 0 || left < shares.Quest ? Goal.Quest : left < shares.Quest + shares.Loot ? Goal.Loot : Goal.Hunt;
    }

    public static Duty Draw(DutyShares shares, float dice) =>
        dice * 100 < shares.Move ? Duty.Move : dice * 100 < shares.Move + shares.Roam ? Duty.Roam : Duty.Guard;

    /// <summary>How much this kind of place suits the goal; 0 not at all.</summary>
    public static float Fit(Goal goal, ErrandPlace place) => (goal, place.Kind) switch
    {
        (Goal.Loot, PlaceKind.Loot) => place.Weight * (1 + (2 * place.HotZoneNear)) * (place.Hot ? RichLoot : 1),
        (Goal.Quest, PlaceKind.Task or PlaceKind.PlayerTask) => 1,
        (Goal.Quest, PlaceKind.Favourite) => place.Weight,
        (Goal.Hunt, PlaceKind.Favourite) => 4 * place.Weight,
        (Goal.Hunt, PlaceKind.Airdrop) => 6,
        (Goal.Hunt, PlaceKind.Boss) => 3,
        (Goal.Hunt, PlaceKind.Loot) => place.Hot ? 1 : 0,
        (Goal.Hunt, PlaceKind.Zone) => place.Hot ? 0.7f : 0,
        (Goal.Overlook, PlaceKind.Overlook) => 1,
        _ => 0,
    };

    /// <summary>Seconds at a place before the next goal, for places where the bot stays under our control.</summary>
    public static float Stay(Goal goal, ErrandPlace place, float dice) => goal switch
    {
        Goal.Overlook => 90 + (dice * 120),
        Goal.Hunt => 30 + (dice * 60),
        _ => (20 + (dice * 40)) * (place.Kind == PlaceKind.PlayerTask ? 3 : 1),
    };
}

/// <summary>
/// Which noises keep a calm bot busy. The game lets a bot stand still for minutes because of one shot somewhere, and every
/// further shot begins that anew.
/// </summary>
public static class NoiseRules
{
    /// <summary>Seconds that a bot listens and looks before it goes on. The longest is for the most careful one.</summary>
    /// <param name="listened">It has just waited out another noise, so a further distant one no longer impresses it.</param>
    public static float Patience(Personality who, bool scav, bool listened, bool matters) =>
        !matters ? listened ? 2 : 4 + ((100 - who.Aggression) * 0.06f)
        : (scav ? 20 : 10) + ((100 - who.Aggression) * 0.15f);

    /// <summary>Where many shoot, a PMC would stand and listen again and again. Shortly after one stop the next one is short.</summary>
    /// <param name="sinceListened">Seconds since it last stopped for a noise.</param>
    public static float Settled(float patience, float sinceListened) => sinceListened < StaysSettled ? Math.Min(patience, ShortStop) : patience;

    private const float ShortStop = 3;

    /// <summary>A bot that is on its way somewhere stops only for noises closer than this.</summary>
    public static float Near(Personality who) => 40 + ((100 - who.Aggression) * 0.4f);

    /// <summary>For a bot that hurries somewhere: only what happens right next to it counts, gunfire or not.</summary>
    /// <param name="sinceListened">Seconds since it last stopped for a noise. Where many shoot, it would stop every few metres otherwise.</param>
    public static bool MattersInHurry(Personality who, float distance, float sinceListened) =>
        distance <= Near(who) * (sinceListened < StaysSettled ? 0.2f : 0.5f);

    /// <summary>Seconds after a stop in which a bot in a hurry stops again only for what is a few steps away.</summary>
    private const float StaysSettled = 45;

    /// <summary>A bot in a hurry listens this much shorter.</summary>
    public const float HurriedPatience = 0.5f;

    /// <param name="danger">The game marks all gunfire this way, however far away and whoever it is meant for.</param>
    public static bool Matters(Personality who, float distance, bool danger) => distance <= Near(who) * (danger ? 1.5f : 1);
}

/// <summary>The game often lets the members of a group fall behind when their leader goes far.</summary>
public static class FollowRules
{
    public const float FallsBehind = 25;
    private const float Together = 10;

    /// <summary>A new way is searched when the leader has gone this far from where the last one ends.</summary>
    private const float Drift = 12;
    public const float Interval = 2;

    public static bool ShouldFollow(bool following, float distance) => distance > (following ? Together : FallsBehind);

    public static bool NeedsNewWay(float goalToLeader) => goalToLeader > Drift;

    /// <summary>
    /// Seconds that a member stays with its leader before the game gets it back. While the leader stands still, the game sends members
    /// away at once, and they would walk back and forth for the rest of the raid.
    /// </summary>
    /// <param name="returns">Times in a row that it was led away again soon after it had come back.</param>
    public static float Stay(int returns) => returns <= 0 ? 0 : Math.Min(20 * MathF.Pow(2, Math.Min(returns - 1, 4)), LongestStay);

    /// <summary>Whether it was led away again, instead of falling behind once more.</summary>
    public static bool WasLedAway(float sinceReturn) => sinceReturn < LedAwayWithin;

    private const float LongestStay = 80;
    private const float LedAwayWithin = 90;
}

/// <summary>A leader on its way waits for members that fell behind, but not for the whole raid.</summary>
public static class WaitRules
{
    private const float TooFar = 60;
    private const float CloseAgain = 25;
    private const float Longest = 45;

    /// <summary>An operation alone takes 70 s.</summary>
    private const float LongestForWounded = 150;

    /// <summary>On the way home the raid ends sooner than the wounds heal. Who is left behind follows on its own.</summary>
    private const float LongestGoingHome = 20;

    /// <param name="gap">To the member farthest behind.</param>
    /// <param name="treats">Somebody that far behind treats wounds.</param>
    /// <param name="waited">Seconds spent waiting on this trip so far.</param>
    public static bool ShouldWait(bool waiting, float gap, bool treats, float waited, bool goesHome = false) =>
        gap > (waiting ? CloseAgain : TooFar) && waited < (goesHome ? LongestGoingHome : treats ? LongestForWounded : Longest);
}

/// <summary>Sends somebody to a place of the player's tasks from time to time.</summary>
public sealed class VisitClock(Func<float> dice)
{
    private const float First = 120;
    private const float Pause = 240;
    private const float Spread = 180;
    private const float RetryAfter = 30;
    private float _next = First;

    public bool IsDue(float now) => now >= _next;

    /// <param name="sent">False when nobody was free.</param>
    public void Tried(float now, bool sent) => _next = now + (sent ? Pause + (dice() * Spread) : RetryAfter);

    /// <summary>Mostly PMCs, sometimes scavs.</summary>
    public bool WantsScavs() => dice() < 0.35f;

    public int Size() => dice() < 0.5f ? 1 : 2;
}
