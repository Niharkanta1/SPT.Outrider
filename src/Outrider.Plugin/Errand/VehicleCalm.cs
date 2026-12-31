using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>PMCs and scavs hide from the armoured car only when it is about to run them over.</summary>
internal sealed class VehicleCalm
{
    private const float MeasureEvery = 0.5f;
    private readonly HashSet<int> _calmed = [];
    private Vector3 _place;
    private float _measured = float.NegativeInfinity;
    private float _speed;

    /// <summary>Bots that would have hidden from the car, and those that still did.</summary>
    public int Calmed => _calmed.Count;

    public int Hid { get; private set; }

    /// <summary>The game wants the bot to run from the car.</summary>
    public bool ShouldFear(BotBewareBTR asking, IReadOnlyDictionary<IntPtr, BotHandle> bots, float now)
    {
        if (asking._owner is not { } owner || !bots.TryGetValue(owner.Pointer, out BotHandle? bot) || bot.Protected
            || bot.Group is not (BotGroup.Pmc or BotGroup.Scav) || asking.BTRVehicle is not { } car || car == null)
        {
            return true;
        }

        Vector3 place = car.transform.position;
        float since = now - _measured;
        if (since >= MeasureEvery)
        {
            // Nobody may have asked for a long time. Then the first answer counts the car as standing.
            _speed = since < MeasureEvery * 4 ? Vector3.Distance(place, _place) / since : 0;
            _place = place;
            _measured = now;
        }

        bool fears = VehicleRules.ShouldFear(Vector3.Distance(bot.Position(), place), _speed);
        Hid += fears ? 1 : 0;
        if (!fears)
        {
            _calmed.Add(bot.Id);
        }

        return fears;
    }
}
