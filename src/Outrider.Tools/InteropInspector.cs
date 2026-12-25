using System.Collections.Immutable;
using System.Reflection.Metadata;
using Outrider.Core;

namespace Outrider.Tools;

/// <summary>Reads method signatures and inlining attributes without loading the game assembly.</summary>
internal sealed class InteropInspector
{
    private readonly MetadataReader _reader;
    private readonly Dictionary<string, TypeDefinition> _types = [];
    private readonly NameProvider _names = new();

    public InteropInspector(MetadataReader reader)
    {
        _reader = reader;
        foreach (TypeDefinitionHandle handle in reader.TypeDefinitions)
        {
            TypeDefinition type = reader.GetTypeDefinition(handle);
            if (type.IsNested)
            {
                continue;
            }

            string space = reader.GetString(type.Namespace);
            string name = reader.GetString(type.Name);
            _types[space.Length == 0 ? name : $"{space}.{name}"] = type;
        }
    }

    public MethodFacts Inspect(PatchTarget target)
    {
        MethodFacts? changed = null;
        foreach (MethodDefinition method in Find(target.TypeName, target.MethodName))
        {
            MethodSignature<string> signature = method.DecodeSignature(_names, null);
            bool matches = signature.ReturnType == target.ReturnType
                && signature.ParameterTypes.SequenceEqual(target.ParameterTypes);
            if (matches)
            {
                return Read(method, true);
            }

            changed = Read(method, false);
        }

        return changed ?? default;
    }

    public List<MethodFacts> InspectAll(string typeName, string methodName) =>
        Find(typeName, methodName).Select(method => Read(method, true)).ToList();

    private IEnumerable<MethodDefinition> Find(string typeName, string methodName)
    {
        if (!_types.TryGetValue(typeName, out TypeDefinition type))
        {
            yield break;
        }

        foreach (MethodDefinitionHandle handle in type.GetMethods())
        {
            MethodDefinition method = _reader.GetMethodDefinition(handle);
            if (_reader.GetString(method.Name) == methodName)
            {
                yield return method;
            }
        }
    }

    private MethodFacts Read(MethodDefinition method, bool signatureMatches)
    {
        var facts = new MethodFacts(true, signatureMatches, 0, false, 0, 0, null);
        foreach (CustomAttributeHandle handle in method.GetCustomAttributes())
        {
            CustomAttribute attribute = _reader.GetCustomAttribute(handle);
            string name = AttributeName(attribute);
            if (name is not ("InlinedIntoAttribute" or "SharedBodyAttribute"))
            {
                continue;
            }

            ImmutableArray<CustomAttributeTypedArgument<string>> values = attribute.DecodeValue(_names).FixedArguments;
            facts = name == "SharedBodyAttribute"
                ? facts with { SharedBodyCount = (int)values[1].Value! }
                : facts with
                {
                    Inlined = true,
                    InlinedCallers = (int)values[1].Value!,
                    DirectCalls = (int)values[2].Value!,
                    ForwardsTo = (string?)values[3].Value,
                };
        }

        return facts;
    }

    private string AttributeName(CustomAttribute attribute)
    {
        if (attribute.Constructor.Kind != HandleKind.MemberReference)
        {
            return string.Empty;
        }

        EntityHandle parent = _reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
        return parent.Kind == HandleKind.TypeReference
            ? _reader.GetString(_reader.GetTypeReference((TypeReferenceHandle)parent).Name)
            : string.Empty;
    }

    /// <summary>Turns signature types into the simple names used by <see cref="PatchTarget"/>.</summary>
    private sealed class NameProvider : ISignatureTypeProvider<string, object?>, ICustomAttributeTypeProvider<string>
    {
        public string GetPrimitiveType(PrimitiveTypeCode code) => code.ToString();

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte kind) =>
            reader.GetString(reader.GetTypeDefinition(handle).Name);

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte kind) =>
            reader.GetString(reader.GetTypeReference(handle).Name);

        public string GetTypeFromSpecification(MetadataReader reader, object? context, TypeSpecificationHandle handle, byte kind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, context);

        public string GetGenericInstantiation(string definition, ImmutableArray<string> arguments) => definition;

        public string GetByReferenceType(string element) => element + "&";

        public string GetPointerType(string element) => element + "*";

        public string GetSZArrayType(string element) => element + "[]";

        public string GetArrayType(string element, ArrayShape shape) => element + "[,]";

        public string GetPinnedType(string element) => element;

        public string GetModifiedType(string modifier, string unmodified, bool required) => unmodified;

        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";

        public string GetGenericMethodParameter(object? context, int index) => "!!" + index;

        public string GetGenericTypeParameter(object? context, int index) => "!" + index;

        public string GetSystemType() => "Type";

        public bool IsSystemType(string type) => type == "Type";

        public string GetTypeFromSerializedName(string name) => name;

        public PrimitiveTypeCode GetUnderlyingEnumType(string type) => PrimitiveTypeCode.Int32;
    }
}
