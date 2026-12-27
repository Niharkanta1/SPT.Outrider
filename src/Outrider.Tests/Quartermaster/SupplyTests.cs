using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class SupplyTests
{
    [Fact]
    public void Nobody_gets_fewer_magazines_than_the_least_number()
    {
        Dictionary<double, double> raised = SupplyRules.AtLeast(new Dictionary<double, double> { [0] = 5, [1] = 10, [3] = 20, [4] = 2 }, 3);
        Assert.Equal([3, 4], raised.Keys.Order());
        Assert.Equal(35, raised[3]);
        Assert.Equal(2, raised[4]);
    }

    [Fact]
    public void An_empty_list_still_gives_magazines() => Assert.Equal(3, Assert.Single(SupplyRules.AtLeast(new Dictionary<double, double>(), 3)).Key);

    [Fact]
    public void Only_the_main_weapon_of_a_pmc_gets_several_loose_stacks()
    {
        Assert.Equal(2, SupplyRules.LooseStacks(true, false, 0.2));
        Assert.Equal(3, SupplyRules.LooseStacks(true, false, 0.8));
        Assert.Equal(1, SupplyRules.LooseStacks(true, true, 0.8));
        Assert.Equal(1, SupplyRules.LooseStacks(false, false, 0.8));
    }
}
