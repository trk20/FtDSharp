using FtDSharp.Protocol;

namespace FtDSharp.Hosting;

/// <summary>
/// Worker's copy of game state: latest snapshot in, commands and writes out. 
/// Constructs, forces and blocks missing from a snapshot keep their last values, 
/// so anything with a handle to them reads frozen values instead of throwing a NRE.
/// </summary>
internal sealed class WorkerGameState
{
    private readonly Dictionary<EntityHandle, ConstructRecord> _constructs = [];
    private readonly HashSet<EntityHandle> _alive = [];
    private readonly Dictionary<EntityHandle, FtDSharp.Construct> _constructObjects = [];

    private readonly Dictionary<EntityHandle, ForceRecord> _forces = [];
    private readonly HashSet<EntityHandle> _livingForces = [];
    private readonly Dictionary<EntityHandle, FtDSharp.Force> _forceObjects = [];

    private readonly Dictionary<EntityHandle, Block> _blocks = [];
    private readonly Dictionary<EntityHandle, List<Block>> _livingBlocksByConstruct = [];
    private readonly HashSet<EntityHandle> _livingBlocks = [];

    private readonly MemberTable _values = new();
    private readonly MemberTable _writes = new();
    private readonly HashSet<(EntityHandle, ushort)> _reportedDeadWrites = [];
    private readonly List<LogCommand> _commands = [];

    internal void Apply(GameSnapshot snapshot)
    {
        _alive.Clear();
        foreach (var record in snapshot.Constructs)
        {
            _constructs[record.Handle] = record;
            _alive.Add(record.Handle);
        }

        _livingForces.Clear();
        foreach (var record in snapshot.Forces)
        {
            _forces[record.Handle] = record;
            _livingForces.Add(record.Handle);
        }

        _livingBlocks.Clear();
        // New lists for each snapshot, because a script might still be enumerating the previous snapshot's lists across an await.
        _livingBlocksByConstruct.Clear();
        foreach (var record in snapshot.Blocks)
        {
            if (!_blocks.TryGetValue(record.Handle, out var block))
                _blocks[record.Handle] = block = BlockFactory.Create(record.Kind, this, record.Handle);
            _livingBlocks.Add(record.Handle);
            if (!_livingBlocksByConstruct.TryGetValue(record.Construct, out var ofConstruct))
                _livingBlocksByConstruct[record.Construct] = ofConstruct = [];
            ofConstruct.Add(block);
        }

        foreach (var column in snapshot.Columns) _values.Apply(column);
    }

    internal bool IsAlive(EntityHandle construct) => _alive.Contains(construct);

    internal ConstructRecord Construct(EntityHandle handle) => _constructs[handle];

    internal FtDSharp.Construct ConstructFor(EntityHandle handle)
    {
        if (!_constructs.ContainsKey(handle))
            throw new ArgumentException($"No construct {handle} has been in a snapshot.", nameof(handle));
        if (!_constructObjects.TryGetValue(handle, out var construct))
            _constructObjects[handle] = construct = new FtDSharp.Construct(this, handle);
        return construct;
    }

    internal bool IsForceAlive(EntityHandle force) => _livingForces.Contains(force);

    /// <summary>Last record of the force, or an empty one for a force that no snapshot has listed.</summary>
    internal ForceRecord Force(EntityHandle handle) =>
        _forces.TryGetValue(handle, out var record) ? record : new ForceRecord(handle, default, "", default);

    internal FtDSharp.Force ForceFor(EntityHandle handle)
    {
        if (!_forceObjects.TryGetValue(handle, out var force)) _forceObjects[handle] = force = new FtDSharp.Force(this, handle);
        return force;
    }

    /// <summary>Force that a reference holds, or null for the default handle, which refers to no force.</summary>
    internal FtDSharp.Force? ForceOrNull(EntityHandle handle) => handle == default ? null : ForceFor(handle);

    /// <summary>Construct of a living force while it is in play. A deleted force has none.</summary>
    internal FtDSharp.Construct? ConstructOf(EntityHandle force)
    {
        if (!IsForceAlive(force)) return null;
        var construct = Force(force).Construct;
        return _constructs.ContainsKey(construct) ? ConstructFor(construct) : null;
    }

    internal bool IsBlockAlive(EntityHandle block) => _livingBlocks.Contains(block);

    internal IReadOnlyList<Block> BlocksOf(EntityHandle construct) =>
        _livingBlocksByConstruct.TryGetValue(construct, out var blocks) ? blocks : [];

    internal T Read<T>(EntityHandle entity, MemberKey<T> member) => _values.Get(entity, member);

    /// <summary>
    /// Updates the script's view for the rest of the tick and queues the value for the game. 
    /// A write to a dead block is ignored and reported once per block and member to the behaviour that made it.
    ///
    /// </summary>
    internal void Write<T>(EntityHandle entity, MemberKey<T> member, T value)
    {
        if (!_livingBlocks.Contains(entity))
        {
            if (_reportedDeadWrites.Add((entity, member.Id)) && Routines.CurrentRoutine.Owner is { } owner)
                owner.Log(LogLevel.Error, $"Wrote {member} on block {entity}, which is not alive. The write was ignored.");
            return;
        }
        _values.Set(entity, member, value);
        _writes.Set(entity, member, value);
    }

    internal void Add(LogCommand command) => _commands.Add(command);

    internal LogCommand[] DrainCommands()
    {
        var commands = _commands.ToArray();
        _commands.Clear();
        return commands;
    }

    internal MemberColumn[] DrainWrites()
    {
        var writes = _writes.ToColumns();
        _writes.Clear();
        return writes;
    }
}
