using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class SupplyTests
{
    [Fact]
    public void PmcsCarryOneGunAndSometimesAPistol()
    {
        var chances = new Dictionary<string, double> { ["FirstPrimaryWeapon"] = 95, ["SecondPrimaryWeapon"] = 20, ["Holster"] = 100, ["Backpack"] = 80 };
        SupplyRules.LimitGuns(chances, -1);
        Assert.Equal(100, chances["Holster"]);
        SupplyRules.LimitGuns(chances, 10);
        Assert.Equal((100, 0, 10, 80), (chances["FirstPrimaryWeapon"], chances["SecondPrimaryWeapon"], chances["Holster"], chances["Backpack"]));
    }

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
    public void Bots_carry_20_to_30_loose_rounds()
    {
        Assert.Equal(20, SupplyRules.LooseShare(60, 0) * 60, 3);
        Assert.Equal(30, SupplyRules.LooseShare(60, 0.999) * 60, 3);
        Assert.Equal(1, SupplyRules.LooseShare(20, 0.5));
        Assert.Equal(1, SupplyRules.LooseShare(0, 0.5));
    }
}
