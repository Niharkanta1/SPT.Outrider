using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>Measures what bots really take, whether the game or Outrider sends them. Changes nothing.</summary>
internal sealed class LootWatch(Action<BlackboxRecord> record)
{
    private readonly Dictionary<int, (string Kind, bool Held, float Start, BotHandle.Belongings Before)> _running = [];

    public List<LootRecord> Records { get; } = [];

    /// <summary>At every evaluation. Reads the inventory only when looting starts and ends.</summary>
    public void See(BotHandle bot, in BotSnapshot snapshot)
    {
        string? kind = snapshot.NativeDecision switch
        {
            "deadBody" => "body",
            "goToLootPointNode" => "loot point",
            _ => bot.Mind.Lease is { Owner: ModuleId.Magpie } lease ? lease.Reason == Magpie.OwnKill ? "own kill" : "body it saw" : null,
        };
        bool running = _running.TryGetValue(bot.Id, out var now);
        if (running && kind != now.Kind)
        {
            _running.Remove(bot.Id);
            BotHandle.Belongings after = bot.ReadBelongings();
            var loot = new LootRecord(snapshot.Time, bot.Id, now.Held, now.Kind, snapshot.Time - now.Start,
                now.Before.Items, after.Items, now.Before.Value, after.Value, now.Before.Weapon != after.Weapon);
            Records.Add(loot);
            record(loot);
            running = false;
        }

        if (!running && kind is not null)
        {
            _running.Add(bot.Id, (kind, bot.Held, snapshot.Time, bot.ReadBelongings()));
        }
    }

    public void Remove(int bot) => _running.Remove(bot);
}
