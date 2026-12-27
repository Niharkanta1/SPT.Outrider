using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class FaultBudgetTests
{
    [Fact]
    public void AModuleSurvivesAFewErrorsButNotMany()
    {
        var budget = new FaultBudget(2);
        Assert.False(budget.Spend(ModuleId.Errand));
        Assert.False(budget.Spend(ModuleId.Errand));
        Assert.False(budget.Spend(ModuleId.Magpie)); // Every module has its own.
        Assert.True(budget.Spend(ModuleId.Errand));
        Assert.Equal(3, budget.Faults[ModuleId.Errand]);
    }
}
