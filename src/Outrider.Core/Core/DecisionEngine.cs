namespace Outrider.Core;

/// <summary>What the engine remembers about one bot between evaluations.</summary>
public sealed class BotMind
{
    public BotTier Tier { get; internal set; } = BotTier.Medium;

    public Lease? Lease { get; private set; }

    /// <summary>Applies a change the engine did not decide, such as a finished action or a lost bot.</summary>
    public void SetLease(Lease? lease) => Lease = lease;
}

public readonly record struct Evaluation(BotTier Tier, LeaseChange Change, Lease? Lease, string Reason);

/// <summary>
/// Decides the update rate and the owner of one bot. Uses only its inputs, so an offline replay
/// of a recording gives the same answers.
/// </summary>
public sealed class DecisionEngine(EngineSettings settings)
{
    public Evaluation Evaluate(BotMind mind, in BotSnapshot bot, ReadOnlySpan<ActivityRequest> requests)
    {
        mind.Tier = TierRules.Choose(mind.Tier, bot, settings);
        Lease? held = mind.Lease;
        ActivityRequest? best = Best(requests, held);
        string? blocked = best is { } wanted ? Block(bot, held, wanted) : null;
        if (best is null || blocked is not null)
        {
            if (held is null)
            {
                return new(mind.Tier, LeaseChange.None, null, blocked ?? "native");
            }

            mind.SetLease(null);
            return new(mind.Tier, LeaseChange.Release, held, blocked ?? "no longer requested");
        }

        ActivityRequest request = best.Value;
        if (held is not null && held.Owner == request.Owner && held.Activity == request.Activity)
        {
            return new(mind.Tier, LeaseChange.None, held, held.Reason);
        }

        var lease = new Lease(request.Owner, request.Activity, request.Reason, bot.Time,
            held?.LayerBefore ?? bot.NativeLayer, held?.PriorityBefore ?? bot.NativePriority);
        mind.SetLease(lease);
        return new(mind.Tier, held is null ? LeaseChange.Grant : LeaseChange.Transfer, lease, request.Reason);
    }

    private static ActivityRequest? Best(ReadOnlySpan<ActivityRequest> requests, Lease? held)
    {
        ActivityRequest? best = null;
        foreach (ActivityRequest request in requests)
        {
            bool keepsOwner = best is { } other && request.Activity == other.Activity && request.Owner == held?.Owner;
            if (best is null || request.Activity < best.Value.Activity || keepsOwner)
            {
                best = request;
            }
        }

        return best;
    }

    /// <returns>Why the native brain must have the bot, or null.</returns>
    private static string? Block(in BotSnapshot bot, Lease? held, ActivityRequest wanted)
    {
        if (bot.Protected && !(wanted.Duel && bot.HasEnemy))
        {
            return "protected bot type";
        }

        // On its way out of the raid a bot may leave an enemy behind that it no longer sees. The module decides when.
        if (bot.HasEnemy && wanted.Activity is not (Activity.Combat or Activity.Extraction))
        {
            return "native combat";
        }

        // The hook pauses the native brain, so anything more urgent than what the bot was doing must get it back.
        return held is not null && bot.NativeWish is not null && bot.NativeWishPriority > held.PriorityBefore
            && !(wanted.Patient && NativeLayers.CanWait(bot.NativeWish))
            ? $"native {bot.NativeWish}"
            : null;
    }
}
