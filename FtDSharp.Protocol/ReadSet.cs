using System.Collections.Generic;
using System.Linq;

namespace FtDSharp.Protocol;

/// <summary>
/// What a project reads from the game: the kinds of block that snapshots list for its construct, and the members whose values they carry. 
/// <see cref="EntityKind.Block"/> lists every block.
/// </summary>
public sealed class ReadSet
{
    private readonly HashSet<EntityKind> _kinds;
    private readonly HashSet<ushort> _members;

    public ReadSet(IEnumerable<EntityKind> kinds, IEnumerable<ushort> members)
    {
        _kinds = [.. kinds];
        _members = [.. members];
    }

    public static ReadSet Empty { get; } = new([], []);

    public IReadOnlyCollection<EntityKind> Kinds => _kinds;

    public IReadOnlyCollection<ushort> Members => _members;

    /// <summary>True when blocks of <paramref name="kind"/> are listed: the kind or one of its bases is in the set.</summary>
    public bool Lists(EntityKind kind)
    {
        for (EntityKind? k = kind; k is { } current; k = Schema.BaseOf(current))
        {
            if (_kinds.Contains(current)) return true;
        }
        return false;
    }

    public bool Reads(ushort member) => _members.Contains(member);

    internal void Write(ref MessageWriter writer)
    {
        writer.Int(_kinds.Count);
        foreach (var kind in _kinds) writer.Int((int)kind);
        writer.Int(_members.Count);
        foreach (var member in _members) writer.Int(member);
    }

    internal static ReadSet Read(ref MessageReader reader)
    {
        var kinds = new EntityKind[reader.Int()];
        for (int i = 0; i < kinds.Length; i++) kinds[i] = (EntityKind)reader.Int();
        var members = new ushort[reader.Int()];
        for (int i = 0; i < members.Length; i++) members[i] = (ushort)reader.Int();
        return new ReadSet(kinds, members);
    }

    public override string ToString() =>
        $"kinds [{string.Join(", ", _kinds.OrderBy(k => k))}], {_members.Count} members";
}
