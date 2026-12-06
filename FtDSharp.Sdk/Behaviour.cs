namespace FtDSharp;

/// <summary>
/// Base class for script logic bound to an anchor, such as a construct. 
/// The constructor receives the anchor, <see cref="Run"/> is the body.
/// </summary>
public abstract class Behaviour
{
    /// <summary>
    /// Body of the behaviour. It starts when the behaviour is bound, and ends without resuming when its anchor is removed.
    /// </summary>
    protected internal abstract Routine Run();
}
