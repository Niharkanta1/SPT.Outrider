using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Outrider.Core;
using Outrider.Tools;

// Usage: outrider-audit <SPT folder> [Type.Method ...]
// Checks every patch target, plus any extra candidates given by name. Exit code 1 means a required target is unusable.
if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: outrider-audit <SPT folder> [Type.Method ...]");
    return 2;
}

string assemblyPath = Path.Combine(args[0], "BepInEx", "interop", "Assembly-CSharp.dll");
if (!File.Exists(assemblyPath))
{
    Console.Error.WriteLine($"Not found: {assemblyPath}");
    return 2;
}

using var stream = File.OpenRead(assemblyPath);
using var image = new PEReader(stream);
var inspector = new InteropInspector(image.GetMetadataReader());

bool failed = false;
Console.WriteLine($"Auditing {assemblyPath}");
foreach (PatchTarget target in PatchTargets.All)
{
    AuditResult result = PatchAudit.Judge(inspector.Inspect(target));
    failed |= target.Required && result.Verdict == AuditVerdict.Rejected;
    Print(result, $"{target.TypeName}.{target.MethodName}", target.Required ? "required" : "optional");
}

foreach (string candidate in args.Skip(1))
{
    int split = candidate.LastIndexOf('.');
    if (split <= 0)
    {
        Console.Error.WriteLine($"Expected Type.Method, got '{candidate}'");
        return 2;
    }

    List<MethodFacts> overloads = inspector.InspectAll(candidate[..split], candidate[(split + 1)..]);
    if (overloads.Count == 0)
    {
        Print(PatchAudit.Judge(default), candidate, "candidate");
    }

    foreach (MethodFacts facts in overloads)
    {
        Print(PatchAudit.Judge(facts), candidate, "candidate");
    }
}

return failed ? 1 : 0;

static void Print(AuditResult result, string name, string kind) =>
    Console.WriteLine($"{result.Verdict,-9} {kind,-9} {name}: {result.Reason}");
