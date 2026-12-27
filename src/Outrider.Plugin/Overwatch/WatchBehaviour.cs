using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// The game forgets a lost enemy after about 50 s and sends the bot back on patrol, often straight after it hid and healed.
/// A careful or hurt bot stays where it is instead and watches the place where the enemy was. Bolder ones go there; see <see cref="SearchBehaviour"/>.
/// </summary>
internal sealed class WatchBehaviour : ICombatBehaviour
{
    private const float CheckInterval = 0.5f;
    private const float PauseAfter = 5;
    private const float GlanceTime = 3;
    private const float GlanceAngle = 25;
    private const float Crouches = 50;
    private readonly Dictionary<int, State> _states = [];

    public int Started { get; private set; }

    public Dictionary<string, int> Ends { get; } = [];

    public string? Wants(BotHandle bot, in BotSnapshot snapshot)
    {
        if (!_states.TryGetValue(bot.Id, out State? state))
        {
            _states.Add(bot.Id, state = new State());
        }

        if (snapshot.HasEnemy || snapshot.UnderFire || snapshot.Protected || !bot.Contact.IsOpen || snapshot.Time < state.NextTry || !NativeLayers.IsPatrol(snapshot.NativeLayer))
        {
            return null;
        }

        state.NextTry = snapshot.Time + CheckInterval;
        return bot.PlanForContact(snapshot.Time) == ContactPlan.Watch ? "watch for a remembered enemy" : null;
    }

    public void Start(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        state.Active = true;
        state.Until = now + bot.Personality.WatchTime;
        state.NextGlance = 0;
        Started++;
        bot.Halt();
        bot.SetHeight(bot.Personality.Courage < Crouches ? 0 : 1);
    }

    public string? Interruption(BotHandle bot, in BotSnapshot snapshot) =>
        snapshot.HasEnemy ? "met an enemy"
        : snapshot.UnderFire || bot.SinceHit() < 0.5f ? "hit"
        : !bot.Contact.IsOpen ? "target gone"
        : null;

    public string? Tick(BotHandle bot, float now)
    {
        State state = _states[bot.Id];
        if (now >= state.NextGlance)
        {
            state.NextGlance = now + GlanceTime;
            state.Side = state.Side == 1 ? -1 : state.Side + 1;
            Vector3 there = BotHandle.ToUnity(bot.Contact.Place) - bot.Position();
            bot.LookTo(Quaternion.Euler(0, state.Side * GlanceAngle, 0) * new Vector3(there.x, 0, there.z));
        }

        return now >= state.Until ? "kept watch" : null;
    }

    public void Stop(BotHandle bot, string reason, float now)
    {
        State state = _states[bot.Id];
        if (reason == "kept watch")
        {
            bot.Contact.Settle();
        }

        bot.StandUp();
        state.NextTry = now + PauseAfter;
        Close(state, reason);
    }

    public void Forget(BotHandle bot, string reason, float now)
    {
        if (_states.Remove(bot.Id, out State? state))
        {
            Close(state, reason);
        }
    }

    private void Close(State state, string reason)
    {
        if (state.Active)
        {
            state.Active = false;
            Ends[reason] = Ends.GetValueOrDefault(reason) + 1;
        }
    }

    private sealed class State
    {
        public bool Active;
        public float Until;
        public float NextGlance;
        public int Side;
        public float NextTry;
    }
}
