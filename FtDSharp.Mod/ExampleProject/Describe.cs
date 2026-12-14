public static class Describe
{
    public static string Position(Construct construct) =>
        $"at ({construct.Position.X:F0}, {construct.Position.Y:F0}, {construct.Position.Z:F0}), {construct.Velocity.Length():F0} m/s";
}
