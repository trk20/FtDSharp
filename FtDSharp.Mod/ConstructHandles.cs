using FtDSharp.Protocol;

namespace FtDSharp.Mod;

/// <summary>
/// Handles for constructs. The game gives each construct it creates a fresh <c>UniqueId</c>, so a construct that leaves
/// play and comes back gets a new handle. The generation is always 0 for now; it is only needed once handles can
/// outlive constructs.
/// </summary>
internal static class ConstructHandles
{
    public static EntityHandle<ConstructEntity> Handle(MainConstruct construct) => new(construct.UniqueId, 0);
}
