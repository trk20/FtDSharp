// Logs where the construct is once a second. Edit this file, then press Deploy on the block.
public sealed class PositionLog(Construct construct) : Behaviour
{
    protected override Routine Run() => Repeat(tick => Log($"{tick.Time:F0} s: {Describe.Position(construct)}"), 1.Seconds);
}
