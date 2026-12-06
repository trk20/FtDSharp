using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Conversion between the block ids that game settings hold and block handles.
/// The game numbers some block types on their own (weapons, for one), so an id picks out a block only together with the type that the setting refers to,
/// on the construct of the block that holds the setting.
/// </summary>
internal sealed class BlockReferences(BlockIndexes indexes)
{
    /// <summary>
    /// Handle of the <typeparamref name="TTarget"/> with id <paramref name="id"/> on the owner's construct,
    /// or the default handle when <paramref name="id"/> is the setting's <paramref name="none"/> value or no such block exists.
    /// </summary>
    /// <typeparam name="TTarget">A block type with an SDK class of its own, so that every block of a kind is either a <typeparamref name="TTarget"/> or not.</typeparam>
    public EntityHandle<BlockEntity> Of<TTarget>(Block owner, int id, int none) where TTarget : Block
    {
        if (id == none || owner.MainConstruct is not MainConstruct construct) return default;
        foreach (var blocks in indexes.For(construct).ByKind.Values)
        {
            if (blocks.Count == 0 || blocks[0] is not TTarget) continue;
            foreach (Block block in blocks)
            {
                if (block.IdSet.Id.Us == id) return indexes.Handles.Of(block);
            }
        }
        return default;
    }

    /// <summary>
    /// Id of the block that <paramref name="handle"/> refers to.
    /// <paramref name="none"/> when the handle refers to no block, the block is gone or not a <typeparamref name="TTarget"/>, or it is on another construct than the owner.
    /// </summary>
    public int IdOf<TTarget>(Block owner, EntityHandle<BlockEntity> handle, int none) where TTarget : Block =>
        indexes.Handles.Resolve(handle) is TTarget target && ReferenceEquals(target.MainConstruct, owner.MainConstruct) ? target.IdSet.Id.Us : none;
}
