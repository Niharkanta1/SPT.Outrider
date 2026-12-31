using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Small helps in a fight for bots that the game or Outrider controls: they look towards an enemy close by instead of away from it,
/// take an injector or a painkiller instead of beginning surgery, and get the health for which they went through a whole treatment.
/// </summary>
/// <param name="helps">The helps that a player would call cheating: looking the right way, painkillers without the item, lost treatments.</param>
internal sealed class FightHelp(bool helps, Action<BlackboxRecord> record)
{
    private const float LookEvery = 0.2f;
    private const float TurnsFor = 0.7f;
    private const float CareEvery = 1;
    private const float TrackEvery = 1;
    private readonly Dictionary<int, State> _states = [];
    private readonly List<BotHandle> _facing = [];
    private readonly Dictionary<IntPtr, float> _nextFeeling = [];
    private readonly HashSet<IntPtr> _kept = [];

    /// <summary>Times a bot had to turn to its enemy, and how often it looked there within a moment.</summary>
    public (int All, int Good) Turns { get; private set; }

    public int Injectors { get; private set; }

    /// <summary>Injectors that the game did not begin.</summary>
    public int Refused { get; private set; }

    public int Painkillers { get; private set; }

    /// <summary>Turned off by the scripted test, which shows what a bot does once the game has forgotten its enemy.</summary>
    public bool Tracks { get; set; } = true;

    /// <summary>Enemies, one for each group, that the game would have forgotten.</summary>
    public int Kept => _kept.Count;

    /// <summary>New rough places of lost enemies.</summary>
    public int Felt { get; private set; }

    /// <summary>Whole treatments that did nothing, by kind, made good by Outrider.</summary>
    public Dictionary<string, int> Credits { get; } = [];

    /// <summary>Of all whole treatments.</summary>
    public int Whole { get; private set; }

    /// <summary>About ten times a second.</summary>
    public void Update(IEnumerable<BotHandle> bots, float now)
    {
        _facing.Clear();
        foreach (BotHandle bot in bots)
        {
            if (!bot.IsAlive() || bot.Asleep || bot.Waits)
            {
                bot.Faces = null;
                continue;
            }

            if (!_states.TryGetValue(bot.Id, out State? state))
            {
                _states.Add(bot.Id, state = new State());
            }

            if (helps)
            {
                Credit(bot, state, now);
                Track(bot, state, now);
                Face(bot, state, now);
            }

            if (now >= state.NextCare)
            {
                state.NextCare = now + CareEvery;
                Care(bot, state, now);
            }

            if (bot.Faces is not null)
            {
                _facing.Add(bot);
            }
        }
    }

    /// <summary>After all brains of the game, because each of them sets the look of its bot anew.</summary>
    public void AfterBrains()
    {
        foreach (BotHandle bot in _facing)
        {
            if (bot.Faces is { } place && !bot.Held && bot.IsAlive())
            {
                bot.LookAt(place);
            }
        }
    }

    public void Remove(BotHandle bot)
    {
        _states.Remove(bot.Id);
        _facing.Remove(bot);
    }

    private void Track(BotHandle bot, State state, float now)
    {
        if (!Tracks || now < state.NextTrack)
        {
            return;
        }

        state.NextTrack = now + TrackEvery;

        // On its way out a bot leaves lost enemies behind.
        if (bot.GoesHome || !bot.HasEnemy() || (bot.Protected && !BotTypes.MayDuel(bot.BotType)))
        {
            return;
        }

        IntPtr enemy = bot.EnemyKey();
        (bool kept, bool felt) = bot.Track(now >= _nextFeeling.GetValueOrDefault(enemy));
        if (kept)
        {
            _kept.Add(enemy);
        }

        if (felt)
        {
            Felt++;
            _nextFeeling[enemy] = now + SixthSense.Every(bot.Rank);
        }
    }

    private void Face(BotHandle bot, State state, float now)
    {
        if (now < state.NextLook)
        {
            return;
        }

        state.NextLook = now + LookEvery;
        if (bot.Held || !bot.HasEnemy() || bot.SeesEnemy() || bot.Guess() is not { } guess
            || bot.IsRunning() || bot.IsHealing() || bot.IsReloading() || bot.IsThrowing() || bot.AtDoor())
        {
            Close(false);
            return;
        }

        Vector3 aim = guess.Place + Vector3.up;
        Vector3 way = aim - bot.HeadPoint();
        float off = Vector3.Angle(bot.LookDirection(), way);
        if (bot.Faces is null)
        {
            if (GuessRules.MustTurn(off, way.magnitude, guess.Since))
            {
                bot.Faces = aim;
                state.TurnsUntil = now + TurnsFor;
            }

            return;
        }

        bot.Faces = aim;
        if (now >= state.TurnsUntil)
        {
            Close(!GuessRules.MustTurn(off, 0, 0));
        }

        void Close(bool good)
        {
            if (bot.Faces is not null)
            {
                Turns = (Turns.All + 1, Turns.Good + (good ? 1 : 0));
                bot.Faces = null;
            }
        }
    }

    private void Care(BotHandle bot, State state, float now)
    {
        if (!(bot.Group == BotGroup.Pmc || bot.Wanders || bot.Rank == SkillLevel.Deadly) || !bot.IsFighting(now) || bot.IsHealing())
        {
            return;
        }

        bool destroyed = bot.HasDestroyedPart();
        if (helps && destroyed && now >= state.NextPainkiller)
        {
            state.NextPainkiller = now + WoundRules.PainkillerPause;
            bot.TakePainkiller();
            Painkillers++;
        }

        // Modules that hold a bot need its hands. A retreat asks for the injector itself.
        if (bot.Held || now < state.NextInjector || bot.SeesEnemy() || !WoundRules.WantsInjector(bot.Health(), destroyed, bot.SinceDanger(now)))
        {
            return;
        }

        Inject(bot, now);
    }

    /// <summary>For a bot behind cover that treats itself anyway.</summary>
    /// <returns>True when it began.</returns>
    public bool Inject(BotHandle bot, float now)
    {
        if (!_states.TryGetValue(bot.Id, out State? state) || now < state.NextInjector || !bot.HasInjector())
        {
            return false;
        }

        bool began = bot.TryInjector();
        state.NextInjector = now + (began ? WoundRules.InjectorPause : CareEvery * 3);
        Injectors += began ? 1 : 0;
        Refused += began ? 0 : 1;
        return began;
    }

    private void Credit(BotHandle bot, State state, float now)
    {
        bool surgery = bot.IsSurgeryRunning();
        bool runs = surgery || bot.IsFirstAidUsed();
        if (state.Running is { } running && (!runs || surgery != state.Surgery))
        {
            state.Running = null;
            if (CreditRules.IsSpent(state.Surgery, now - state.Since))
            {
                Whole++;
                state.Judged = running;
                state.JudgeAt = now + CreditRules.JudgeAfter;
            }
        }

        if (runs && state.Running is null)
        {
            state.Running = bot.ReadTreatment();
            state.Surgery = surgery;
            state.Since = now;
        }

        if (state.Judged is { } before && now >= state.JudgeAt)
        {
            state.Judged = null;
            BotHandle.Treatment after = bot.ReadTreatment(before);
            if (after.Health > before.Health + 0.005f || after.PartHealth > before.PartHealth + 0.01f || (before.Bleeding && !after.Bleeding))
            {
                return;
            }

            if (bot.GiveTreatment(before) is { } given)
            {
                Credits[before.Kind] = Credits.GetValueOrDefault(before.Kind) + 1;
                record(new NoteRecord(now, $"Bot {bot.Id}: a whole treatment did nothing; Outrider gave it {given}"));
            }
        }
    }

    private sealed class State
    {
        public float NextLook;
        public float NextTrack;
        public float TurnsUntil;
        public float NextCare;
        public float NextInjector;
        public float NextPainkiller;
        public BotHandle.Treatment? Running;
        public bool Surgery;
        public float Since;
        public BotHandle.Treatment? Judged;
        public float JudgeAt;
    }
}
