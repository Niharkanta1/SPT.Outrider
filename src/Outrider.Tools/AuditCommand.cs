using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Outrider.Core;

namespace Outrider.Tools;

/// <summary>Checks every patch target, plus any extra candidates given by name.</summary>
internal static class AuditCommand
{
    /// <returns>1 when a required target is unusable.</returns>
    public static int Run(string sptFolder, IEnumerable<string> candidates)
    {
        string assemblyPath = Path.Combine(sptFolder, "BepInEx", "interop", "Assembly-CSharp.dll");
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

        foreach (string candidate in candidates)
        {
            int split = candidate.LastIndexOf('.');
            if (split <= 0)
            {
                throw new ArgumentException($"Expected Type.Method, got '{candidate}'.");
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
    }

    private static void Print(AuditResult result, string name, string kind) =>
        Console.WriteLine($"{result.Verdict,-9} {kind,-9} {name}: {result.Reason}");
}
