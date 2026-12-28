using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class BodyCostTests
{
    [Fact]
    public void EveryPartIsOffBetweenTwoAwakeSteps()
    {
        IReadOnlyList<BodyPart> order = BodyCost.Order(3);
        Assert.Equal(25, order.Count);
        for (int i = 0; i < order.Count; i++)
        {
            Assert.Equal(i % 2 == 0, order[i] == BodyPart.Awake);
        }

        Assert.All(order.Where(part => part != BodyPart.Awake).GroupBy(part => part), group => Assert.Equal(3, group.Count()));
    }

    [Fact]
    public void ASlowDriftDoesNotLookLikeASaving()
    {
        CostSaving saving = Assert.Single(BodyCost.Compare(
        [
            new(BodyPart.Awake, 10, 20), new(BodyPart.Everything, 7, 20), new(BodyPart.Awake, 12, 20),
        ]));
        Assert.Equal(4, saving.FrameMs, 6);
        Assert.Equal(0.2, saving.PerBot, 6);
    }

    [Fact]
    public void AStepWithoutANeighbourIsLeftOut() =>
        Assert.Empty(BodyCost.Compare([new(BodyPart.Awake, 10, 20), new(BodyPart.Drawing, 7, 20)]));
}
