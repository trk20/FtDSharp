using System.ComponentModel;

namespace FtDSharp;

/// <summary>
/// Game members that an SDK property reads. 
/// The worker's compiler collects these from a script to decide what each snapshot carries. 
/// Applied by generated code, not intended for scripts.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Property)]
public sealed class ReadsAttribute(params ushort[] ids) : Attribute
{
    /// <summary>Member ids from <c>MemberIds</c>.</summary>
    public IReadOnlyList<ushort> Ids => ids;
}
