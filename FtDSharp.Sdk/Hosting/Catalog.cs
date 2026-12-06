using System.ComponentModel;

namespace FtDSharp.Hosting;

/// <summary>Behaviour that binds to a construct. Created by generated code; not used by scripts.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class ConstructBehaviourFactory(string name, Func<Construct, Behaviour> create)
{
    /// <summary>Full name of the behaviour type.</summary>
    public string Name => name;

    internal Func<Construct, Behaviour> Create => create;
}

/// <summary>Behaviours found in a compiled script project. Implemented by generated code; not used by scripts.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IBehaviourCatalog
{
    IReadOnlyList<ConstructBehaviourFactory> ConstructBehaviourFactories { get; }
}

/// <summary>Points the runtime at a script assembly's generated catalog. Applied by generated code.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class BehaviourCatalogAttribute(Type catalog) : Attribute
{
    /// <summary>Generated type implementing <see cref="IBehaviourCatalog"/>.</summary>
    public Type Catalog => catalog;
}
