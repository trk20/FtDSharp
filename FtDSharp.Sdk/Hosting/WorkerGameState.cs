using FtDSharp.Protocol;

namespace FtDSharp.Hosting;

/// <summary>
/// Worker's copy of game state: latest snapshot in, commands, writes and action calls out.
/// Constructs, forces and blocks missing from a snapshot keep their last values,
/// so anything with a handle to them reads frozen values instead of throwing a NRE.
/// </summary>
internal sealed class WorkerGameState
{
    private readonly Dictionary<EntityHandle<ConstructEntity>, List<Block>> _livingBlocksByConstruct = [];
    private readonly MemberTable _values = new();
    private readonly MemberTable _writes = new();
    private readonly List<ActionCall> _calls = [];
    private readonly HashSet<(EntityHandle<BlockEntity>, ushort)> _reportedDeadWrites = [];
    private readonly HashSet<(EntityHandle<BlockEntity>, ushort)> _reportedDeadCalls = [];
    private readonly List<LogCommand> _commands = [];

    public WorkerGameState()
    {
        Constructs = new(record => new FtDSharp.Construct(this, record.Handle));
        Forces = new(record => new FtDSharp.Force(this, record.Handle));
        Blocks = new(record => BlockFactory.Create(record.Kind, this, record.Handle));
    }

    internal EntityTable<ConstructEntity, ConstructRecord, FtDSharp.Construct> Constructs { get; }

    internal EntityTable<ForceEntity, ForceRecord, FtDSharp.Force> Forces { get; }

    internal EntityTable<BlockEntity, BlockRecord, Block> Blocks { get; }

    internal void Apply(GameSnapshot snapshot)
    {
        Constructs.Apply(snapshot.Constructs);
        Forces.Apply(snapshot.Forces);
        Blocks.Apply(snapshot.Blocks);

        // New lists for each snapshot, because a script might still be enumerating the previous snapshot's lists across an await.
        _livingBlocksByConstruct.Clear();
        foreach (var record in snapshot.Blocks)
        {
            if (!_livingBlocksByConstruct.TryGetValue(record.Construct, out var ofConstruct))
                _livingBlocksByConstruct[record.Construct] = ofConstruct = [];
            ofConstruct.Add(Blocks[record.Handle]);
        }

        foreach (var column in snapshot.Columns) _values.Apply(column);
    }

    /// <summary>Construct of a living force while it is in play. A deleted force has none.</summary>
    internal FtDSharp.Construct? ConstructOf(EntityHandle<ForceEntity> force) =>
        Forces.IsAlive(force) ? Constructs.Get(Forces.Record(force).Construct) : null;

    internal IReadOnlyList<Block> BlocksOf(EntityHandle<ConstructEntity> construct) =>
        _livingBlocksByConstruct.TryGetValue(construct, out var blocks) ? blocks : [];

    internal T Read<T>(EntityHandle<BlockEntity> block, MemberKey<T> member) => _values.Get(block, member);

    /// <summary>
    /// Updates the script's view for the rest of the tick and queues the value for the game.
    /// A write to a dead block is ignored and reported once per block and member to the behaviour that made it.
    /// </summary>
    internal void Write<T>(EntityHandle<BlockEntity> block, MemberKey<T> member, T value)
    {
        if (!Blocks.IsAlive(block))
        {
            ReportDead(_reportedDeadWrites, block, member.Id, $"Wrote {member} on block {block}, which is not alive. The write was ignored.");
            return;
        }
        _values.Set(block, member, value);
        _writes.Set(block, member, value);
    }

    /// <summary>
    /// Queues a call for the game, which runs the calls in the order they were made.
    /// A call to a dead block is ignored and reported once per block and action to the behaviour that made it.
    /// </summary>
    internal void Invoke<TArgument>(EntityHandle<BlockEntity> block, ActionKey<TArgument> action, TArgument argument) where TArgument : unmanaged
    {
        if (!Blocks.IsAlive(block))
        {
            ReportDead(_reportedDeadCalls, block, action.Id, $"Called {action} on block {block}, which is not alive. The call was ignored.");
            return;
        }
        _calls.Add(new ActionCall<TArgument>(action, block, argument));
    }

    private static void ReportDead(HashSet<(EntityHandle<BlockEntity>, ushort)> reported, EntityHandle<BlockEntity> block, ushort id, string message)
    {
        if (reported.Add((block, id)) && Routines.CurrentRoutine.Owner is { } owner) owner.Log(LogLevel.Error, message);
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

    internal ActionCall[] DrainCalls()
    {
        var calls = _calls.ToArray();
        _calls.Clear();
        return calls;
    }
}
