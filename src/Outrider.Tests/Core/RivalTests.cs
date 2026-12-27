using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class RivalTests
{
    [Theory]
    [InlineData("me.sol.sain", ModuleId.Overwatch)]
    [InlineData("me.skwizzy.lootingbots", ModuleId.Magpie)]
    [InlineData("com.danw.questingbots", ModuleId.Errand)]
    [InlineData("ORBIT", ModuleId.Errand)]
    [InlineData("com.someone.phobos", ModuleId.Errand)]
    [InlineData("com.acidphantasm.botplacementsystem", ModuleId.Muster)]
    [InlineData("Looting Bots", ModuleId.Magpie)]
    public void Mods_with_the_same_work_are_known(string mod, ModuleId module) => Assert.Equal(module, Rivals.ModuleFor(mod));

    [Theory]
    [InlineData("com.fika.core")]
    [InlineData("com.someone.moarammo")]
    [InlineData("com.someone.orbitalstrike")]
    [InlineData(ModInfo.Guid)]
    public void Others_are_left_alone(string mod) => Assert.Null(Rivals.ModuleFor(mod));
}
