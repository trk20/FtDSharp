using FtDSharp.Protocol;

namespace FtDSharp.Hosting;

/// <summary>
/// Values of game members by entity, one column per member. A column's element type comes from its key, and there is
/// one key per id, so the cast in <see cref="Column{T}"/> can't fail.
/// </summary>
internal sealed class MemberValues
{
    private readonly Dictionary<ushort, object> _columns = [];
    private readonly Dictionary<ushort, Dictionary<EntityHandle, string>> _text = [];

    public T Read<T>(EntityHandle entity, Member<T> member) where T : unmanaged =>
        Column(member).GetValueOrDefault(entity);

    public void Write<T>(EntityHandle entity, Member<T> member, T value) where T : unmanaged => Column(member)[entity] = value;

    public string Read(EntityHandle entity, TextMember member) => Text(member).GetValueOrDefault(entity, "");

    public void Write(EntityHandle entity, TextMember member, string value) => Text(member)[entity] = value;

    private Dictionary<EntityHandle, T> Column<T>(Member<T> member) where T : unmanaged
    {
        if (!_columns.TryGetValue(member.Id, out var column)) _columns[member.Id] = column = new Dictionary<EntityHandle, T>();
        return (Dictionary<EntityHandle, T>)column;
    }

    private Dictionary<EntityHandle, string> Text(TextMember member)
    {
        if (!_text.TryGetValue(member.Id, out var column)) _text[member.Id] = column = [];
        return column;
    }
}
