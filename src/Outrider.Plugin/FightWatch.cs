using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>Measures how bots shoot and heal, whether the game or Outrider controls them. Changes nothing.</summary>
internal sealed class FightWatch(Action<BlackboxRecord> record)
{
    private const float LongestFirstShot = 30;
    private readonly Dictionary<int, State> _states = [];

    public FightStats Stats { get; } = new();

    public List<TreatmentRecord> Treatments { get; } = [];

    /// <summary>About ten times a second for every bot.</summary>
    public void See(BotHandle bot, float now)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        WatchTreatment(state, bot, now);
        WatchAim(state, bot);
    }

    public void Remove(int bot) => _states.Remove(bot);

    private void WatchTreatment(State state, BotHandle bot, float now)
    {
        // The next treatment can start in the same moment, so the mark tells them apart.
        var mark = bot.IsHealing() ? bot.TreatmentMark() : default;
        if (state.Before is { } before && mark != state.Mark)
        {
            state.Before = null;
            BotHandle.Treatment after = bot.ReadTreatment(before);
            var treatment = new TreatmentRecord(now, bot.Id, state.Held, before.Kind, before.ItemName, before.PartName, now - state.Started,
                before.Health, after.Health, before.PartHealth, after.PartHealth, before.Bleeding, after.Bleeding,
                before.Resource, after.Resource, bot.SinceHit() <= now - state.Started);
            Treatments.Add(treatment);
            record(treatment);
        }

        if (mark != default && state.Before is null)
        {
            state.Before = bot.ReadTreatment();
            state.Mark = mark;
            state.Started = now;
            state.Held = bot.Held;
        }
    }

    private void WatchAim(State state, BotHandle bot)
    {
        float trigger = bot.LastTrigger();
        if (trigger <= state.LastTrigger)
        {
            return;
        }

        state.LastTrigger = trigger;
        if (bot.ReadAim() is { } aim)
        {
            Stats.AddBurst(bot.Group, aim.Distance, aim.Time, aim.Spread);
        }

        if (bot.ReadFirstSight() is { } sight && state.Enemies.Add(sight.Enemy) && trigger - sight.SeenAt is >= 0 and < LongestFirstShot and var delay)
        {
            Stats.AddFirstShot(bot.Group, delay);
        }
    }

    private sealed class State
    {
        public BotHandle.Treatment? Before;
        public (IntPtr Item, float LastEnd, bool Surgery) Mark;
        public float Started;
        public bool Held;
        public float LastTrigger;
        public HashSet<int> Enemies { get; } = [];
    }
}
