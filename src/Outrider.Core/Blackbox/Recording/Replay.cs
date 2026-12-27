namespace Outrider.Core.Recording;

public sealed record ReplayDifference(float Time, int Bot, string Recorded, string Replayed);

public sealed record ReplayResult(int Decisions, IReadOnlyList<ReplayDifference> Differences);

/// <summary>Feeds recorded inputs through the same engine and lists decisions that come out differently.</summary>
public static class Replay
{
    public static ReplayResult Run(IEnumerable<BlackboxRecord> records, EngineSettings? settings = null)
    {
        var minds = new Dictionary<int, BotMind>();
        var differences = new List<ReplayDifference>();
        DecisionEngine? engine = null;
        int decisions = 0;
        foreach (BlackboxRecord record in records)
        {
            switch (record)
            {
                case HeaderRecord header:
                    engine = new DecisionEngine(settings ?? header.Settings);
                    break;
                case SpawnRecord spawn:
                    minds[spawn.Bot] = new BotMind();
                    break;
                case LeaseRecord lease:
                    minds.GetValueOrDefault(lease.Bot)?.SetLease(null);
                    break;
                case BotEndRecord end:
                    minds.Remove(end.Bot);
                    break;
                case DecisionRecord decision when engine is not null && minds.TryGetValue(decision.In.BotId, out BotMind? mind):
                    decisions++;
                    ActivityRequest[] requests = decision.Requests?.ToArray() ?? [];
                    Evaluation result = engine.Evaluate(mind, decision.In, requests);
                    string recorded = Describe(decision.Tier, decision.Change, decision.Owner);
                    string replayed = Describe(result.Tier, result.Change, result.Lease?.Owner);
                    if (recorded != replayed)
                    {
                        differences.Add(new(decision.Time, decision.In.BotId, recorded, replayed));
                    }

                    break;
            }
        }

        return new(decisions, differences);
    }

    private static string Describe(BotTier tier, LeaseChange change, ModuleId? owner) =>
        $"{tier}, {change}, {owner?.ToString() ?? "native"}";
}
