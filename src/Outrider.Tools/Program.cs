using System.Text.Json;
using Outrider.Tools;

const string usage = """
    outrider audit <SPT folder> [Type.Method ...]     Check that the game methods we patch can be patched.
    outrider replay <recording.jsonl> [name=number]   Run a recording through the current code, with changed settings if given.
    outrider gaps <recording.jsonl> ...               List places that no path search reached, per map.
    """;

try
{
    switch (args)
    {
        case ["audit", var folder, .. var candidates]:
            return AuditCommand.Run(folder, candidates);
        case ["replay", var file, .. var overrides]:
            return ReplayCommand.Run(file, overrides);
        case ["gaps", _, ..]:
            return GapsCommand.Run(args[1..]);
        default:
            Console.Error.WriteLine(usage);
            return 2;
    }
}
catch (Exception error) when (error is IOException or InvalidDataException or JsonException or ArgumentException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}
