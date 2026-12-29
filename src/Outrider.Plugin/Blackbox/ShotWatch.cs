using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Il2CppInterop.Runtime;
using Outrider.Core.Recording;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>Records and passes on who shoots from where in which direction, bots and people alike. It listens to the sounds that bots hear.</summary>
internal sealed class ShotWatch(Func<float> clock, Action<BlackboxRecord> record, Action<Player, Vector3, Vector3, float>? tell, ManualLogSource log)
{
    /// <summary>A burst becomes a few records.</summary>
    private const float Again = 0.25f;
    private const float Farthest = 300;

    /// <summary>Clear of the gun and the body of the shooter.</summary>
    private const float Ahead = 0.5f;
    private readonly Dictionary<int, float> _last = [];
    private GlobalEventDispatcher? _sounds;
    private GlobalEventDispatcher.SoundDelegate? _listener;
    private bool _broken;
    private Action<Player, Vector3, Vector3, float>? _tell = tell;

    /// <summary>Once a second: the game makes a new source of events for each raid.</summary>
    public void EverySecond()
    {
        if (_broken || !Singleton<GlobalEventDispatcher>.Instantiated)
        {
            return;
        }

        GlobalEventDispatcher sounds = Singleton<GlobalEventDispatcher>.Instance;
        if (_sounds?.Pointer == sounds.Pointer)
        {
            return;
        }

        _listener ??= DelegateSupport.ConvertDelegate<GlobalEventDispatcher.SoundDelegate>(new Action<IPlayer, Vector3, float, AISoundType>(OnSound));
        sounds.add_OnSoundPlayed(_listener);
        _sounds = sounds;
    }

    public void StopTelling() => _tell = null;

    public void Close()
    {
        if (_listener is not null && _sounds is not null && Singleton<GlobalEventDispatcher>.Instantiated
            && Singleton<GlobalEventDispatcher>.Instance.Pointer == _sounds.Pointer)
        {
            _sounds.remove_OnSoundPlayed(_listener);
        }

        _listener = null;
        _sounds = null;
    }

    /// <summary>Called by the game, so no exception may leave it.</summary>
    private void OnSound(IPlayer source, Vector3 place, float power, AISoundType type)
    {
        if (_broken || type == AISoundType.step)
        {
            return;
        }

        try
        {
            if (source?.TryCast<Player>() is not { } shooter || shooter == null)
            {
                return;
            }

            int body = shooter.Id;
            float now = clock();
            if (_last.TryGetValue(body, out float last) && now - last < Again)
            {
                return;
            }

            _last[body] = now;

            // The sound of a shot comes from the feet of the shooter.
            Vector3 gun = shooter.PlayerBones is { } bones && bones.WeaponRoot is { } root ? root.position : place + (Vector3.up * 1.3f);
            Vector3 direction = shooter.LookDirection.normalized;
            float reach = Physics.Raycast(gun + direction * Ahead, direction, out RaycastHit wall, Farthest, LayersMaskController.HighPolyWithTerrainMask.value)
                ? wall.distance + Ahead : Farthest;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

            // Seen from above, a steep shot is shorter.
            _tell?.Invoke(shooter, gun, direction, reach);
            record(new ShotRecord(now, body, BotHandle.ToCore(gun), yaw, reach * new Vector2(direction.x, direction.z).magnitude));
        }
        catch (Exception error)
        {
            _broken = true;
            log.LogWarning($"[Blackbox] Shots are no longer noticed or recorded in this raid: {error.Message}");
        }
    }
}
