namespace FtDSharp.Mod;

/// <summary>
/// Static access to the session for blocks and modules. 
/// The game constructs those itself so the session can't be passed to them.
/// </summary>
internal static class SessionLocator
{
    public static WorkerSession? Session { get; set; }

    /// <summary>Message for a worker startup or link failure if one occurred.</summary>
    public static string? Failure { get; set; }

    public static string? Problem => Failure ?? Session?.Problem;
}
