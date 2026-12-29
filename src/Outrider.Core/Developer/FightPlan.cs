namespace Outrider.Core;

/// <summary>One side of a staged fight.</summary>
/// <param name="Fight">Number of the fight, from 1.</param>
public sealed record FightTeam(int Fight, string Side, SkillLevel Level, SquadStyle Style)
{
    public override string ToString() => $"{Side} ({Level}, {Style})";
}

public sealed record StagedFight(FightTeam Usec, FightTeam Bear);

/// <summary>Reads which groups fight each other, such as "Hard Operators vs Easy Rookies; Normal Ghosts vs Hard Raiders".</summary>
public static class FightPlan
{
    public const string Default = "Hard Operators vs Hard Raiders; VeryHard Operators vs Easy Rookies; Normal Ghosts vs Hard Raiders";

    /// <returns>The fights that could be read, and the parts that could not.</returns>
    public static (IReadOnlyList<StagedFight> Fights, IReadOnlyList<string> Unknown) Read(string text)
    {
        var fights = new List<StagedFight>();
        var unknown = new List<string>();
        foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] sides = part.Split(" vs ", StringSplitOptions.TrimEntries);
            int number = fights.Count + 1;
            if (sides.Length == 2 && Team(number, "USEC", sides[0]) is { } usec && Team(number, "BEAR", sides[1]) is { } bear)
            {
                fights.Add(new StagedFight(usec, bear));
            }
            else
            {
                unknown.Add(part);
            }
        }

        return (fights, unknown);
    }

    private static FightTeam? Team(int fight, string side, string text)
    {
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 2 && Named(words[0], out SkillLevel level) && Named(words[1], out SquadStyle style) ? new FightTeam(fight, side, level, style) : null;
    }

    /// <summary>Numbers would be read as values too, so only names count.</summary>
    private static bool Named<T>(string word, out T value) where T : struct, Enum =>
        Enum.TryParse(word, true, out value) && Enum.GetNames<T>().Contains(word, StringComparer.OrdinalIgnoreCase);
}

/// <summary>How a staged fight went.</summary>
public sealed class FightResult(StagedFight fight)
{
    public StagedFight Fight { get; } = fight;

    /// <summary>Metres between the two groups at the start.</summary>
    public float Distance { get; set; }

    public int UsecCame { get; set; }

    public int BearCame { get; set; }

    public int UsecLeft { get; set; }

    public int BearLeft { get; set; }

    /// <summary>Seconds of the raid.</summary>
    public float Start { get; set; }

    public float? FirstDeath { get; set; }

    public float End { get; set; }

    /// <summary>Why there was no fight or no end.</summary>
    public string? Problem { get; set; }

    public string Winner => UsecCame == 0 || BearCame == 0 ? "no fight"
        : UsecLeft > 0 && BearLeft == 0 ? "USEC"
        : BearLeft > 0 && UsecLeft == 0 ? "BEAR"
        : UsecLeft == 0 ? "nobody"
        : "not decided";
}
