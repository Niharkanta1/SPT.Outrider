using System.Reflection;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>Reads Fika's role flags by name, so Fika stays optional.</summary>
internal static class FikaRole
{
    private const string AssemblyName = "Fika.Core";
    private const string TypeName = "Fika.Core.Main.Utils.FikaBackendUtils";

    private static Assembly? _fika;
    private static Type? _flags;

    /// <summary>Finds Fika once per raid, after all plugins have loaded.</summary>
    public static void Find()
    {
        _fika = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == AssemblyName);
        _flags = _fika?.GetType(TypeName);
    }

    public static RaidRole Read()
    {
        Type? flags = _flags;
        return RaidRoleRules.Resolve(_fika is not null, Flag(flags, "IsClient"), Flag(flags, "IsServer"), Flag(flags, "IsHeadless"));
    }

    private static bool? Flag(Type? type, string name) =>
        type?.GetProperty(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as bool?;
}
