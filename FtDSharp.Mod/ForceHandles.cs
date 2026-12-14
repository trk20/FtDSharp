using BrilliantSkies.Core.Id;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Handles for forces, from the game's force ids. 
/// A force keeps its id while it goes in and out of play, and so keeps its handle.
/// The game picks ids from 1 upwards, so the default handle never matches one and stands for no force.
/// </summary>
internal static class ForceHandles
{
    public static EntityHandle<ForceEntity> Of(Force? force) => force is null ? default : Of(force.Id);

    public static EntityHandle<ForceEntity> Of(ObjectId id) => id.HasNoLinkage ? default : new EntityHandle<ForceEntity>(id.Id, 0);

    /// <summary>The force, or null when the handle refers to no force or to one that has been deleted.</summary>
    public static Force? Resolve(EntityHandle<ForceEntity> handle) =>
        handle == default ? null : ForceManager.Instance.GetForceByID(new ObjectId(handle.Index)) is { Deleted: false } force ? force : null;
}
