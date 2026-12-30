using System.Text.Json;
using System.Text.Json.Nodes;
using Outrider.Core;
using Xunit;

namespace Outrider.Tests;

public class ConfigTextTests
{
    private const string File = """
        {
          // Käse, with "quotes": { and a brace
          "preset": "Fair", // stays
          "bands": [
            { "from": 1 } // old
          ],
          "maps": { "a": { "pmcs": [1, 2], "bosses": {} } },
          "last": true
        }
        """;

    private static string Change(string text, string values) => ConfigText.Change(text, JsonNode.Parse(values)!.AsObject());

    private static JsonNode Read(string text) => JsonNode.Parse(text, documentOptions: new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;

    [Fact]
    public void Only_the_named_values_change()
    {
        string changed = Change(File, """{"preset":"Hardcore","last":false}""");
        Assert.Equal(File.Replace("\"Fair\"", "\"Hardcore\"").Replace("true", "false"), changed);
    }

    [Fact]
    public void Equal_values_keep_their_layout() =>
        Assert.Equal(File, Change(File, """{"bands":[{"from":1}],"maps":{"a":{"pmcs":[1,2],"bosses":{}}},"preset":"Fair"}"""));

    [Fact]
    public void Tables_get_a_line_for_each_entry()
    {
        string changed = Change(File, """{"maps":{"a":{"pmcs":[3,4],"bosses":{"x":5}},"b":{"bosses":{}}}}""");
        Assert.Contains("    \"a\": { \"pmcs\": [3, 4], \"bosses\": { \"x\": 5 } },\n    \"b\": { \"bosses\": {} }\n  }", changed);
        Assert.Contains("Käse", changed);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{ \"a\": 1 }")]
    [InlineData("{ \"a\": 1, }")]
    [InlineData("{ \"a\": 1 // end, with a comma\n}")]
    [InlineData("{ \"a\": 1, // end\n}")]
    [InlineData("{ // only a comment\n}")]
    public void A_missing_value_is_added(string text)
    {
        JsonNode read = Read(Change(text, """{"new":7,"more":"x"}"""));
        Assert.Equal((7, "x"), ((int)read["new"]!, (string)read["more"]!));
        Assert.Equal(text.Contains("\"a\""), read["a"] is not null);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{ \"a\": ")]
    [InlineData("{ \"a\": 1 } x")]
    public void A_broken_file_is_not_touched(string text) => Assert.ThrowsAny<JsonException>(() => Change(text, """{"a":2}"""));
}
