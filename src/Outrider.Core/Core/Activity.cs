namespace Outrider.Core;

/// <summary>What a module wants a bot for. A lower value wins.</summary>
public enum Activity
{
    Combat = 1,
    Extraction = 2,
    Looting = 3,
    Objective = 4,
}

/// <summary>One module asking to control one bot. It must be repeated at every evaluation to keep the bot.</summary>
/// <param name="Patient">Distant noises and the game's looting do not call the bot away.</param>
/// <param name="Duel">Also for bosses and their guards, which are otherwise left to the game.</param>
public readonly record struct ActivityRequest(ModuleId Owner, Activity Activity, string Reason, bool Patient = false, bool Duel = false);

/// <summary>Permission for one module to control one bot. While there is no lease, the native brain runs.</summary>
/// <param name="LayerBefore">Native behaviour that was active when the lease began.</param>
/// <param name="PriorityBefore">Priority of that behaviour.</param>
public sealed record Lease(
    ModuleId Owner,
    Activity Activity,
    string Reason,
    float StartTime,
    string? LayerBefore,
    int PriorityBefore);

public enum LeaseChange
{
    None,
    Grant,
    Release,

    /// <summary>One module takes the bot from another. The old one is cancelled first.</summary>
    Transfer,
}
