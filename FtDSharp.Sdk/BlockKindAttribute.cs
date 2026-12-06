using System.ComponentModel;

namespace FtDSharp;

/// <summary>
/// TThe kind of block that an SDK block class stands for. 
/// The worker's compiler reads it to decide which blocks snapshot list. 
/// Applied by generated code, not intended for scripts. 
/// The kind is an <c>EntityKind</c> as its underlying value because scripts don't reference the protocol assembly. 
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class BlockKindAttribute(ushort kind) : Attribute
{
    /// <summary>Underlying value of an <c>EntityKind</c>.</summary>
    public ushort Kind => kind;
}
