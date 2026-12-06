namespace FtDSharp.CodeGen.SchemaBuilding;

/// <summary>C# spellings of game types for generated code.</summary>
internal static class TypeNames
{
    /// <summary>Fully qualified name, with nested types joined by dots, for code that references the game.</summary>
    public static string Global(Type type) => "global::" + Qualified(type);

    /// <summary>Name without namespace, outer types, or number of type arguments.</summary>
    public static string Simple(Type type)
    {
        var name = type.Name;
        int tick = name.IndexOf('`'); // note for later: maybe replace with <T>, <T1, T2> etc instead of removing
        return tick < 0 ? name : name[..tick];
    }

    private static string Qualified(Type type) =>
        type.DeclaringType is { } outer
            ? Qualified(outer) + "." + Simple(type)
            : (string.IsNullOrEmpty(type.Namespace) ? "" : type.Namespace + ".") + Simple(type);
}
