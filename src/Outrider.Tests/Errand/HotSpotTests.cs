using System.Text.Json;
using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class HotSpotTests
{
    [Fact]
    public void What_was_written_can_be_read()
    {
        var file = new HotSpotFile();
        file.Add("bigmap", new Vec3(1.26f, 2, 3));
        HotSpot spot = Assert.Single(HotSpotFile.Parse(file.Write()).For("BigMap"));
        Assert.Equal(1.3f, spot.X, 0.01f);
        Assert.Equal("hot zone 1", spot.Name);
    }

    [Fact]
    public void Text_edited_by_hand_may_have_comments_and_missing_values()
    {
        HotSpotFile file = HotSpotFile.Parse("""{ "Woods": [ { "x": 1, "z": 2, }, { "name": "off", "weight": 0 }, { "weight": 99 } ], /* later */ "bigmap": null }""");
        Assert.Equal([1f, 10f], file.For("woods").Select(spot => spot.Weight));
        Assert.Empty(file.For("bigmap"));
        Assert.Empty(file.For("unknown"));
    }

    [Fact]
    public void Broken_text_is_refused() => Assert.Throws<JsonException>(() => HotSpotFile.Parse("{ nonsense"));
}
