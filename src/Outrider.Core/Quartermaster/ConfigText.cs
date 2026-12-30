using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Outrider.Core;

/// <summary>Changes values in the text of a settings file and leaves the comments, the order and everything else as they are.</summary>
public static class ConfigText
{
    private static readonly JsonReaderOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <param name="values">New values of the outermost properties. One that the file lacks is added at its end.</param>
    /// <exception cref="JsonException">The text is not a valid settings file.</exception>
    public static string Change(string text, IEnumerable<KeyValuePair<string, JsonNode?>> values)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        var places = new Dictionary<string, (int From, int To)>(StringComparer.OrdinalIgnoreCase);
        (int end, int last) = Find(bytes, places);
        var changes = new List<(int From, int To, string Text)>();
        var added = new List<string>();
        foreach ((string name, JsonNode? value) in values)
        {
            if (places.TryGetValue(name, out (int From, int To) place))
            {
                // What did not change keeps its own layout.
                if (!JsonNode.DeepEquals(JsonNode.Parse(bytes.AsSpan(place.From, place.To - place.From), documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }), value))
                {
                    changes.Add((place.From, place.To, Write(value)));
                }
            }
            else
            {
                added.Add($"  {JsonSerializer.Serialize(name)}: {Write(value)}");
            }
        }

        if (added.Count > 0)
        {
            // Right behind the last value, where a comment cannot swallow it. A comma may already stand there.
            string rest = Encoding.UTF8.GetString(bytes, last, end - last);
            bool comma = places.Count > 0 && !rest.TrimStart().StartsWith(',');
            int at = places.Count > 0 && !comma ? last + Encoding.UTF8.GetByteCount(rest[..(rest.IndexOf(',') + 1)]) : last;
            changes.Add((at, at, $"{(comma ? "," : "")}\n\n{string.Join(",\n\n", added)}{(comma || places.Count == 0 ? "" : ",")}\n"));
        }

        var result = new StringBuilder();
        int done = 0;
        foreach ((int from, int to, string part) in changes.OrderBy(change => change.From))
        {
            result.Append(Encoding.UTF8.GetString(bytes, done, from - done)).Append(part);
            done = to;
        }

        return result.Append(Encoding.UTF8.GetString(bytes, done, bytes.Length - done)).ToString();
    }

    /// <returns>Where the outermost object ends, and where its last value does.</returns>
    private static (int End, int Last) Find(byte[] bytes, Dictionary<string, (int From, int To)> places)
    {
        var reader = new Utf8JsonReader(bytes, Lenient);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("The file holds no settings.");
        }

        int last = (int)reader.BytesConsumed;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string name = reader.GetString()!;
            reader.Read();
            int from = (int)reader.TokenStartIndex;
            reader.Skip();
            places[name] = (from, last = (int)reader.BytesConsumed);
        }

        int end = (int)reader.TokenStartIndex;
        while (reader.Read())
        {
            // Only to find mistakes behind the end.
        }

        return (end, last);
    }

    /// <summary>Lists and tables get one line for each entry, as in the file that comes with the mod.</summary>
    private static string Write(JsonNode? value) => value switch
    {
        JsonArray { Count: > 0 } list when list.Any(entry => entry is JsonObject) => $"[\n{string.Join(",\n", list.Select(entry => "    " + Line(entry)))}\n  ]",
        JsonObject { Count: > 0 } table when table.Any(entry => entry.Value is JsonObject) => $"{{\n{string.Join(",\n", table.Select(entry => $"    {JsonSerializer.Serialize(entry.Key)}: {Line(entry.Value)}"))}\n  }}",
        _ => Line(value),
    };

    private static string Line(JsonNode? value) => value switch
    {
        JsonObject { Count: 0 } => "{}",
        JsonObject table => $"{{ {string.Join(", ", table.Select(entry => $"{JsonSerializer.Serialize(entry.Key)}: {Line(entry.Value)}"))} }}",
        JsonArray list => $"[{string.Join(", ", list.Select(Line))}]",
        null => "null",
        _ => value.ToJsonString(),
    };
}
