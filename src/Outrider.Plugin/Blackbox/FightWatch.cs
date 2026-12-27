using Outrider.Core;
using Outrider.Core.Recording;

namespace Outrider.Plugin;

/// <summary>Measures how bots shoot and heal, whether the game or Outrider controls them. Changes nothing.</summary>
internal sealed class FightWatch(Action<BlackboxRecord> record)
{
    private const float LongestFirstShot = 30;
    private const float ForgetSight = 5;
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
        WatchLineOfFire(state, bot, now);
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

    /// <summary>Splits the time to the first shot at each enemy into waiting for a clear line of fire and reacting to it.</summary>
    private void WatchLineOfFire(State state, BotHandle bot, float now)
    {
        if (bot.ReadLineOfFire() is not { } line || state.ShotAt.Contains(line.Enemy))
        {
            return;
        }

        if (state.Target != line.Enemy || (!line.Visible && now - state.LastVisible > ForgetSight))
        {
            (state.Target, state.VisibleAt, state.ClearAt) = (line.Enemy, null, null);
        }

        if (line.Visible)
        {
            state.VisibleAt ??= now;
            state.LastVisible = now;
        }

        if (line.Clear && state.ClearAt is null)
        {
            state.ClearAt = now;
            state.Doing = bot.Held ? null : bot.Decision();
            state.TriggerBefore = bot.LastTrigger();
        }

        if (state is { VisibleAt: { } visible, ClearAt: { } clear } && bot.LastTrigger() > state.TriggerBefore)
        {
            state.ShotAt.Add(line.Enemy);
            Stats.AddReaction(bot.Group, clear - visible, now - clear);
            record(new FirstShotRecord(now, bot.Id, line.Enemy, clear - visible, now - clear, state.Doing, bot.Held));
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
        public int Target;
        public float? VisibleAt;
        public float? ClearAt;
        public float LastVisible;
        public float TriggerBefore;
        public string? Doing;

        public HashSet<int> Enemies { get; } = [];

        public HashSet<int> ShotAt { get; } = [];
    }
}
