using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class FriendTests
{
    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(false, false, false, false)]
    public void Only_friends_are_spared(bool squad, bool sameKind, bool enemies, bool spared) =>
        Assert.Equal(spared, FriendRules.AreFriends(squad, sameKind, enemies));
}
