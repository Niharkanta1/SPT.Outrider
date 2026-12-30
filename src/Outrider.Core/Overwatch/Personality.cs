namespace Outrider.Core;

public enum PersonalityProfile
{
    Aggressive,
    Cautious,
    Defensive,
    Tactical,
    Opportunistic,
    Unpredictable,
}

public enum PersonalityChoice
{
    /// <summary>Every bot draws its own, depending on its type.</summary>
    Mixed,
    Aggressive,
    Cautious,
    Defensive,
    Tactical,
    Opportunistic,
    Unpredictable,
}

/// <summary>What a bot prefers to do, not how well it does it. 0 to 100 each.</summary>
public sealed record Personality(PersonalityProfile Profile, float Aggression, float Courage, float Composure, float Persistence)
{
    private const float PersonalShift = 10;

    /// <summary>In the order of <see cref="PersonalityProfile"/>, in percent.</summary>
    private static readonly int[] ScavShares = [30, 15, 15, 15, 20, 5];
    private static readonly int[] TrainedShares = [25, 10, 10, 30, 20, 5];

    public ShelterSettings Shelter { get; } = new();

    /// <summary>Patience, range and length of a search for a lost target.</summary>
    public SearchSettings Search { get; } = new(
        Patience: Between(12, 3, Aggression),
        LongestMemory: Between(90, 240, Persistence),
        Farthest: Between(60, 120, Aggression),
        LongestSearch: Between(30, 120, Persistence),
        MostPlaces: (int)MathF.Round(Between(1, 5, Persistence)));

    /// <summary>Does not look around before it goes to a body.</summary>
    public bool IsReckless => Aggression >= 75;

    /// <summary>Seconds that the bot remembers an enemy after the last news of it.</summary>
    public float MemoryTime => Search.LongestMemory;

    /// <summary>Seconds that it watches a remembered place instead of going there.</summary>
    public float WatchTime => Between(40, 15, Aggression);

    /// <summary>Times the normal spread while under fire.</summary>
    public float PanicSpread => Between(1.5f, 1, Composure);

    /// <summary>Seconds that the panic lasts after the last shot.</summary>
    public float PanicTime => Between(5, 1, Composure);

    /// <param name="dice">Numbers from 0 to 1, fixed for the bot.</param>
    public static Personality Draw(PersonalityChoice choice, string type, Func<int, float> dice)
    {
        PersonalityProfile profile = choice == PersonalityChoice.Mixed ? Pick(type, dice(0)) : (PersonalityProfile)(choice - 1);
        (float aggression, float courage, float composure, float persistence) = profile switch
        {
            PersonalityProfile.Aggressive => (85f, 75f, 55f, 70f),
            PersonalityProfile.Cautious => (25f, 30f, 50f, 40f),
            PersonalityProfile.Defensive => (20f, 60f, 65f, 25f),
            PersonalityProfile.Tactical => (55f, 55f, 80f, 60f),
            PersonalityProfile.Opportunistic => (60f, 35f, 50f, 45f),
            _ => (dice(5) * 100, dice(6) * 100, dice(7) * 100, dice(8) * 100),
        };
        return new Personality(profile, Vary(aggression, 1), Vary(courage, 2), Vary(composure, 3), Vary(persistence, 4));

        float Vary(float value, int die) => Math.Clamp(value + (((dice(die) * 2) - 1) * PersonalShift), 0, 100);
    }

    private static PersonalityProfile Pick(string type, float dice)
    {
        int[] shares = BotTypes.GroupOf(type) == BotGroup.Scav ? ScavShares : TrainedShares;
        float left = dice * 100;
        for (int i = 0; i < shares.Length; i++)
        {
            left -= shares[i];
            if (left < 0)
            {
                return (PersonalityProfile)i;
            }
        }

        return PersonalityProfile.Tactical;
    }

    private static float Between(float low, float high, float slider) => low + ((high - low) * slider / 100);
}

/// <summary>Random numbers that are the same every time for one raid seed, bot and die.</summary>
public static class Dice
{
    public static float Roll(int seed, int bot, int die)
    {
        uint x = (uint)seed;
        x = Mix(x ^ ((uint)bot * 0x9E3779B1));
        x = Mix(x ^ ((uint)die * 0x85EBCA77));
        return x / 4294967296f is var share && share < 1 ? share : 0;
    }

    private static uint Mix(uint x)
    {
        x ^= x >> 16;
        x *= 0x7FEB352D;
        x ^= x >> 15;
        x *= 0x846CA68B;
        return x ^ (x >> 16);
    }
}
