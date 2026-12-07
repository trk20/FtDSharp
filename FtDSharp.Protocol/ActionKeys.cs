using System;
using System.Collections.Generic;

namespace FtDSharp.Protocol;

/// <summary>Argument of an action that takes none.</summary>
public readonly struct NoArgument;

/// <summary>
/// Key of an action that scripts call on a block.
/// Keys are generated for event triggers, and keys for hand-written actions are declared manually with ids below the generated range.
/// </summary>
public abstract class ActionKey
{
    private protected ActionKey(ushort id, EntityKind owner)
    {
        Id = id;
        Owner = owner;
    }

    public ushort Id { get; }

    /// <summary>Kind of block that has the action, along with the kinds derived from it.</summary>
    public EntityKind Owner { get; }

    internal abstract ActionCall ReadCall(ref MessageReader reader, EntityHandle<BlockEntity> block);
}

/// <summary>Key of an action that takes a <typeparamref name="TArgument"/>, so that the SDK and the game side agree on its type.</summary>
public sealed class ActionKey<TArgument>(ushort id, EntityKind owner) : ActionKey(id, owner) where TArgument : unmanaged
{
    internal override ActionCall ReadCall(ref MessageReader reader, EntityHandle<BlockEntity> block) =>
        new ActionCall<TArgument>(this, block, reader.Value<TArgument>());

    public override string ToString() => $"action {Id} of {Owner}";
}

/// <summary>Call that a script made to an action on a block.</summary>
public abstract class ActionCall
{
    private protected ActionCall(EntityHandle<BlockEntity> block) => Block = block;

    public abstract ActionKey Key { get; }

    public EntityHandle<BlockEntity> Block { get; }

    private protected abstract void WriteArgument(ref MessageWriter writer);

    internal static void WriteAll(ref MessageWriter writer, IReadOnlyList<ActionCall> calls)
    {
        writer.Int(calls.Count);
        foreach (var call in calls)
        {
            writer.Int(call.Key.Id);
            writer.Handle(call.Block);
            call.WriteArgument(ref writer);
        }
    }

    internal static ActionCall[] ReadAll(ref MessageReader reader)
    {
        var calls = new ActionCall[reader.Int()];
        for (int i = 0; i < calls.Length; i++)
        {
            var key = Actions.ById((ushort)reader.Int());
            calls[i] = key.ReadCall(ref reader, reader.Handle<BlockEntity>());
        }
        return calls;
    }
}

public sealed class ActionCall<TArgument>(ActionKey<TArgument> key, EntityHandle<BlockEntity> block, TArgument argument) : ActionCall(block)
    where TArgument : unmanaged
{
    public ActionKey<TArgument> TypedKey => key;

    public override ActionKey Key => key;

    public TArgument Argument => argument;

    private protected override void WriteArgument(ref MessageWriter writer) => writer.Value(argument);

    public override string ToString() => $"{key} on block {Block}: {argument}";
}

public static partial class Actions
{
    /// <summary>Key with the given id, so a call's argument is read as the right type.</summary>
    public static ActionKey ById(ushort id) =>
        GeneratedById(id) ?? HandWrittenById(id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "No action has this id.");

    private static partial ActionKey? GeneratedById(ushort id);

    private static partial ActionKey? HandWrittenById(ushort id);
}
