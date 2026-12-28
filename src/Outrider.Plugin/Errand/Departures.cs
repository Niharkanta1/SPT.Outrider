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
internal sealed class Departures(float raidLength, DangerMap dangers, bool on, IReadOnlyDictionary<int, BotHandle> bots, Action<BotHandle, string> release, Action<string> note)
{
    private const float SampleRadius = 6;

    /// <summary>The middle of an exit can lie in the air, inside a wall or next to a minefield, so the ground around it counts too.</summary>
    private static readonly float[] Rings = [0, 6, 12, 20, 30];
    private static readonly float[] Heights = [0, -6, 6];
    private const int Directions = 8;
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

    /// <summary>Exits that bots do not use, and why.</summary>
    public List<string> Refused { get; } = [];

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

        // The game may add a new bot to an old group.
        return now >= time && now >= arrived + Settings.LeastStay;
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
        // At the start already, so that every report shows whether bots can leave this map.
        ReadExits();
        if (!_leaving.TryDequeue(out var next) || !next.Bot.IsAlive() || Left.ContainsKey(next.Bot.Id))
        {
            return;
        }

        release(next.Bot, "leaves the raid");
        Left.Add(next.Bot.Id, next.Exit);
        try
        {
            next.Bot.Leave(bots.Values);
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
            if (exit == null || exit.Settings is not { } settings)
            {
                continue;
            }

            string name = settings.Name ?? "exit";
            if (exit.HasRequirements || settings.ExfiltrationType != EExfiltrationType.Individual)
            {
                Refused.Add($"{name}: only for players");
            }
            else if (FindGround(exit.transform.position) is not { } ground)
            {
                Refused.Add($"{name}: no safe ground around it");
            }
            else
            {
                // Numbers below zero never clash with those of the planner.
                _exits.Add((new ErrandPlace(-100 - i, name, BotHandle.ToCore(ground)) { Kind = PlaceKind.Exit }, exit));
            }
        }

        note($"Errand: {_exits.Count} of {all?.Length ?? 0} exits suit bots: {string.Join(", ", _exits.Select(entry => $"{entry.Place.Name} ({entry.Exit.Status})"))}; not: {string.Join(", ", Refused)}");
    }

    private Vector3? FindGround(Vector3 middle)
    {
        foreach (float ring in Rings)
        {
            for (int i = 0; i < (ring == 0 ? 1 : Directions); i++)
            {
                float angle = i * Mathf.PI * 2 / Directions;
                foreach (float height in Heights)
                {
                    Vector3 point = middle + new Vector3(Mathf.Cos(angle) * ring, height, Mathf.Sin(angle) * ring);
                    if (NavMesh.SamplePosition(point, out NavMeshHit ground, SampleRadius, NavMesh.AllAreas)
                        && !dangers.IsNear(BotHandle.ToCore(ground.position), DangerMap.WalkMargin))
                    {
                        return ground.position;
                    }
                }
            }
        }

        return null;
    }
}
