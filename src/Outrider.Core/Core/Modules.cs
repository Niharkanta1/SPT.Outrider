namespace Outrider.Core;

public enum ModuleId
{
    Trailhead,
    Overwatch,
    Magpie,
    Errand,
    Blackbox,

    /// <summary>Developer tests only. Not a player-facing module.</summary>
    Developer,

    /// <summary>Bot placement. Takes over no bots.</summary>
    Muster,
}

/// <summary>The modules that are on for one raid. Fixed when the raid starts.</summary>
public readonly record struct ModuleSet(int Bits)
{
    public bool Has(ModuleId module) => (Bits & (1 << (int)module)) != 0;

    /// <summary>True when any module that can take over a bot is on.</summary>
    public bool ControlsBots =>
        Has(ModuleId.Overwatch) || Has(ModuleId.Magpie) || Has(ModuleId.Errand) || Has(ModuleId.Developer);

    /// <summary>Trailhead takes over no bots, but must know whose brain asks for a path.</summary>
    public bool NeedsBrainHook => ControlsBots || Has(ModuleId.Trailhead);

    public ModuleSet With(ModuleId module, bool on = true) =>
        new(on ? Bits | (1 << (int)module) : Bits & ~(1 << (int)module));

    public override string ToString()
    {
        ModuleSet set = this;
        string names = string.Join("+", Enum.GetValues<ModuleId>().Where(module => set.Has(module)));
        return names.Length == 0 ? "Core only" : names;
    }
}
