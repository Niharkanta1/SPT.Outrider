using Comfort.Common;
using EFT;
using EFT.Interactive;
using Outrider.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>
/// Knows the exits of the map and when each group goes home. A bot that waited at its exit is taken out of the raid in the
/// game's own way, without a body, and calm members of its group close by go with it.
/// </summary>
internal sealed class Departures(float raidLength, DangerMap dangers, bool on, Action<BotHandle, string> release, Action<string> note)
{
    private const float SampleRadius = 6;
    private static readonly ExitSettings Settings = new();
    private readonly List<(ErrandPlace Place, ExfiltrationPoint Exit)> _exits = [];
    private readonly Dictionary<IntPtr, float?> _times = [];
    private readonly Queue<(BotHandle Bot, string Exit)> _leaving = new();
    private bool _read;

    /// <summary>Bots that left the raid alive, and the exit they took.</summary>
    public Dictionary<int, string> Left { get; } = [];

    public int Began { get; set; }

    /// <summary>Exits that bots can use at all, whether open now or not.</summary>
    public int Count => _exits.Count;

    public int Failed { get; private set; }

    /// <summary>One time per group, so that it goes together.</summary>
    /// <param name="arrived">When this bot came into the raid.</param>
    public bool IsTime(BotHandle bot, float arrived, float now)
    {
        if (!on)
        {
            return false;
        }

        IntPtr group = bot.GroupPointer;
        if (!_times.TryGetValue(group, out float? time))
        {
            _times.Add(group, time = ExitRules.LeaveAt(raidLength, arrived, UnityEngine.Random.value, Settings));
        }

        return now >= time;
    }

    /// <param name="closed">Exits that this bot could not reach.</param>
    public ErrandPlace? Choose(Vec3 from, HashSet<int> closed)
    {
        ReadExits();
        int choice = ExitRules.Choose(_exits.Select(entry => entry.Place.Position).ToArray(), i => IsOpen(_exits[i].Exit) && !closed.Contains(_exits[i].Place.Id), from, () => UnityEngine.Random.value);
        return choice < 0 ? null : _exits[choice].Place;
    }

    public float Wait(ErrandPlace place) => ExitRules.Wait(Find(place)?.Settings?.ExfiltrationTime ?? 0, Settings);

    public bool IsOpen(ErrandPlace place) => Find(place) is { } exit && IsOpen(exit);

    public void Leave(BotHandle bot, ErrandPlace place) => _leaving.Enqueue((bot, place.Name));

    /// <summary>Outside of all loops over bots, because the game removes the bot at once. One per call: it costs milliseconds.</summary>
    public void Update()
    {
        if (!_leaving.TryDequeue(out var next) || !next.Bot.IsAlive() || Left.ContainsKey(next.Bot.Id))
        {
            return;
        }

        release(next.Bot, "leaves the raid");
        Left.Add(next.Bot.Id, next.Exit);
        try
        {
            next.Bot.Leave();
            note($"Errand: bot {next.Bot.Id} ({next.Bot.BotType}) left the raid through {next.Exit}");
        }
        catch (Exception error)
        {
            Failed++;
            note($"Errand: bot {next.Bot.Id} could not leave: {error.GetType().Name}: {error.Message}");
        }
    }

    private ExfiltrationPoint? Find(ErrandPlace place) => _exits.Find(entry => entry.Place == place).Exit;

    /// <summary>Open to everybody at this moment. Exits with a price, a switch or a car are for players.</summary>
    private static bool IsOpen(ExfiltrationPoint exit) => exit != null && exit.Status == EExfiltrationStatus.RegularMode;

    private void ReadExits()
    {
        if (_read)
        {
            return;
        }

        _read = true;
        var all = Singleton<GameWorld>.Instance.ExfiltrationController?.ExfiltrationPoints;
        for (int i = 0; i < (all?.Length ?? 0); i++)
        {
            ExfiltrationPoint exit = all![i];
            if (exit == null || exit.HasRequirements || exit.Settings is not { ExfiltrationType: EExfiltrationType.Individual } settings
                || !NavMesh.SamplePosition(exit.transform.position, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas)
                || dangers.IsNear(BotHandle.ToCore(ground.position), DangerMap.WalkMargin))
            {
                continue;
            }

            // Numbers below zero never clash with those of the planner.
            _exits.Add((new ErrandPlace(-100 - i, settings.Name ?? "exit", BotHandle.ToCore(ground.position)) { Kind = PlaceKind.Exit }, exit));
        }

        note($"Errand: {_exits.Count} of {all?.Length ?? 0} exits suit bots: {string.Join(", ", _exits.Select(entry => $"{entry.Place.Name} ({entry.Exit.Status})"))}");
    }
}
