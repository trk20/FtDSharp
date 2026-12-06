using FtDSharp.Protocol;

namespace FtDSharp.Hosting;

/// <summary>
/// Worker's copy of game state: latest snapshot in, commands out. Constructs missing from a snapshot keep their
/// last record, so anything with a handle to them reads frozen values instead of throwing a NRE.
/// </summary>
internal sealed class WorkerGameState
{
    private readonly Dictionary<EntityHandle, ConstructRecord> _constructs = [];
    private readonly HashSet<EntityHandle> _alive = [];
    private readonly Dictionary<EntityHandle, FtDSharp.Construct> _handles = [];
    private readonly List<LogCommand> _commands = [];
    private readonly MemberValues _members = new();

    internal void Apply(ReadOnlySpan<ConstructRecord> constructs)
    {
        _alive.Clear();
        foreach (ref readonly var record in constructs)
        {
            _constructs[record.Handle] = record;
            _alive.Add(record.Handle);
        }
    }

    internal bool IsAlive(EntityHandle handle) => _alive.Contains(handle);

    internal ConstructRecord Construct(EntityHandle handle) => _constructs[handle];

    internal FtDSharp.Construct ConstructFor(EntityHandle handle)
    {
        if (!_constructs.ContainsKey(handle))
            throw new ArgumentException($"No construct {handle} has been in a snapshot.", nameof(handle));
        if (!_handles.TryGetValue(handle, out var construct))
            _handles[handle] = construct = new FtDSharp.Construct(this, handle);
        return construct;
    }

    // Members read as their defaults and writes stay in the worker until the frame carrying member columns is implemented.
    internal T Read<T>(EntityHandle entity, Member<T> member) where T : unmanaged => _members.Read(entity, member);

    internal void Write<T>(EntityHandle entity, Member<T> member, T value) where T : unmanaged => _members.Write(entity, member, value);

    internal string Read(EntityHandle entity, TextMember member) => _members.Read(entity, member);

    internal void Write(EntityHandle entity, TextMember member, string value) => _members.Write(entity, member, value);

    internal void Add(LogCommand command) => _commands.Add(command);

    internal LogCommand[] DrainCommands()
    {
        var commands = _commands.ToArray();
        _commands.Clear();
        return commands;
    }
}
