namespace Outrider.Core;

public enum SquadStyle
{
    /// <summary>Push hard together, loud.</summary>
    Raiders,

    /// <summary>Quiet, flank, stay calm.</summary>
    Operators,

    /// <summary>Avoid fights and wait.</summary>
    Ghosts,

    /// <summary>Loud and disorderly.</summary>
    Rookies,
    Regulars,
}

public enum SquadChoice
{
    /// <summary>Every group draws its own, by kind and level.</summary>
    Mixed,
    Raiders,
    Operators,
    Ghosts,
    Rookies,
    Regulars,

    /// <summary>Groups have no character of their own and do not flank.</summary>
    Off,
}

/// <summary>The character of a group. It pulls its members' own characters halfway towards it.</summary>
/// <param name="Tactics">How often a member goes round the side while another keeps the enemy busy, in percent; none below 40.</param>
/// <param name="Talk">How often a member says what it does, in percent.</param>
public sealed record Squad(SquadStyle Style, float Aggression, float Courage, float Composure, float Persistence, float Tactics, float Talk)
{
    /// <summary>In the order of <see cref="SquadStyle"/>, in percent.</summary>
    private static readonly int[] ScavShares = [15, 0, 10, 40, 35];
    private static readonly int[] LowPmcShares = [15, 5, 10, 40, 30];
    private static readonly int[] MiddlePmcShares = [25, 20, 15, 10, 30];
    private static readonly int[] HighPmcShares = [25, 40, 15, 0, 20];

    /// <summary>A calm group keeps its courage better when it loses people.</summary>
    public float CourageAfterLosses => 0.5f + (Composure / 250);

    public static Squad Of(SquadStyle style) => style switch
    {
        SquadStyle.Raiders => new(style, 90, 80, 60, 85, 50, 80),
        SquadStyle.Operators => new(style, 60, 65, 90, 65, 95, 20),
        SquadStyle.Ghosts => new(style, 20, 35, 70, 30, 75, 0),
        SquadStyle.Rookies => new(style, 55, 30, 20, 40, 10, 100),
        _ => new(SquadStyle.Regulars, 50, 50, 50, 50, 50, 50),
    };

    /// <param name="level">Highest level in the group; counts for PMCs only.</param>
    public static Squad? Draw(SquadChoice choice, BotGroup kind, int level, float dice)
    {
        if (choice is SquadChoice.Off || kind is not (BotGroup.Pmc or BotGroup.Scav))
        {
            return null;
        }

        if (choice != SquadChoice.Mixed)
        {
            return Of((SquadStyle)(choice - 1));
        }

        int[] shares = kind == BotGroup.Scav ? ScavShares : level < 15 ? LowPmcShares : level < 40 ? MiddlePmcShares : HighPmcShares;
        float left = dice * 100;
        for (int i = 0; i < shares.Length; i++)
        {
            left -= shares[i];
            if (left < 0)
            {
                return Of((SquadStyle)i);
            }
        }

        return Of(SquadStyle.Regulars);
    }

    public Personality Shape(Personality own) => new(own.Profile, Half(own.Aggression, Aggression), Half(own.Courage, Courage),
        Half(own.Composure, Composure), Half(own.Persistence, Persistence));

    public Personality AfterLosses(Personality own) =>
        new(own.Profile, own.Aggression, own.Courage * CourageAfterLosses, own.Composure, own.Persistence);

    /// <summary>Half of a group of three or more is gone.</summary>
    public static bool IsBroken(int most, int living) => most >= 3 && living * 2 <= most;

    private static float Half(float own, float squad) => (own + squad) / 2;
}
