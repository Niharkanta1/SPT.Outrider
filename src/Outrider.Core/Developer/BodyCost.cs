namespace Outrider.Core;

public enum BodyPart
{
    /// <summary>Nothing is off. Lies between all others, to compare with.</summary>
    Awake,

    /// <summary>The game's own pause of the bot's AI, and no body.</summary>
    Everything,
    Thinking,
    Animators,
    Drawing,
}

/// <param name="FrameMs">Median length of a frame.</param>
/// <param name="Bots">Alive at the end of the step.</param>
public readonly record struct CostStep(BodyPart Off, double FrameMs, int Bots);

/// <param name="PerBot">Milliseconds of a frame that one bot costs less.</param>
/// <param name="Least">The smallest saving of a single step, for all bots; negative when a step was slower than its neighbours.</param>
public readonly record struct CostSaving(BodyPart Off, int Steps, double FrameMs, double PerBot, double Least, double Most);

/// <summary>
/// Finds out what a part of the bots costs: it is off for some seconds, and on before and after. Comparing only neighbours
/// removes what changes slowly, such as weather or the number of bots.
/// </summary>
public static class BodyCost
{
    /// <summary>Awake, one part off, awake, the next part off, and so on.</summary>
    public static IReadOnlyList<BodyPart> Order(int rounds)
    {
        var order = new List<BodyPart> { BodyPart.Awake };
        BodyPart[] parts = [BodyPart.Everything, BodyPart.Thinking, BodyPart.Animators, BodyPart.Drawing];
        for (int round = 0; round < rounds; round++)
        {
            foreach (BodyPart part in round % 2 == 0 ? parts : parts.Reverse())
            {
                order.Add(part);
                order.Add(BodyPart.Awake);
            }
        }

        return order;
    }

    public static IReadOnlyList<CostSaving> Compare(IReadOnlyList<CostStep> steps)
    {
        var found = new List<(BodyPart Off, double Frame, int Bots)>();
        for (int i = 1; i < steps.Count - 1; i++)
        {
            (CostStep before, CostStep step, CostStep after) = (steps[i - 1], steps[i], steps[i + 1]);
            if (step.Off != BodyPart.Awake && before.Off == BodyPart.Awake && after.Off == BodyPart.Awake)
            {
                found.Add((step.Off, ((before.FrameMs + after.FrameMs) / 2) - step.FrameMs, step.Bots));
            }
        }

        return found.GroupBy(entry => entry.Off).OrderBy(group => group.Key).Select(group => new CostSaving(
            group.Key, group.Count(), group.Average(entry => entry.Frame),
            group.Average(entry => entry.Bots == 0 ? 0 : entry.Frame / entry.Bots), group.Min(entry => entry.Frame), group.Max(entry => entry.Frame))).ToArray();
    }
}
