namespace Outrider.Core;

/// <summary>How often a bot is evaluated. Never changes what a bot is allowed to know.</summary>
public enum BotTier
{
    High,
    Medium,
    Low,
    Dormant,
}

public static class TierRules
{
    public static BotTier Choose(BotTier current, in BotSnapshot bot, EngineSettings settings)
    {
        BotTier wanted = Classify(bot, settings, 0);

        // Move to a faster tier at once, but to a slower one only when clearly past the limit.
        return wanted <= current ? wanted : (BotTier)Math.Max((int)current, (int)Classify(bot, settings, settings.TierMargin));
    }

    private static BotTier Classify(in BotSnapshot bot, EngineSettings settings, float margin)
    {
        bool fighting = bot.HasEnemy || bot.UnderFire;
        if (fighting)
        {
            // A fight far from every human still needs regular decisions.
            return bot.PlayerDistance <= settings.HighDistance + margin ? BotTier.High : BotTier.Medium;
        }

        return bot.PlayerDistance <= settings.MediumDistance + margin ? BotTier.Medium
            : bot.PlayerDistance <= settings.LowDistance + margin ? BotTier.Low
            : BotTier.Dormant;
    }
}
