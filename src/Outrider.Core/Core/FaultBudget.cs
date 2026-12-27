namespace Outrider.Core;

/// <summary>
/// How many errors a module may make in one raid before it is turned off. One odd bot or place on a map
/// must not cost the whole raid; an error that comes back every time must not go on for long.
/// </summary>
public sealed class FaultBudget(int allowed = FaultBudget.Allowed)
{
    public const int Allowed = 5;
    private readonly Dictionary<ModuleId, int> _faults = [];

    /// <summary>Errors per module.</summary>
    public IReadOnlyDictionary<ModuleId, int> Faults => _faults;

    /// <returns>True when the module has to be turned off.</returns>
    public bool Spend(ModuleId module)
    {
        int faults = _faults.GetValueOrDefault(module) + 1;
        _faults[module] = faults;
        return faults > allowed;
    }
}
