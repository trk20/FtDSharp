namespace FtDSharp.Worker.Tests;

/// <summary>Project folder used for a test, deleted afterwards.</summary>
internal sealed class TempProject : IDisposable
{
    private TempProject(string path) => Path = path;

    public string Path { get; }

    public static TempProject With(string file, string text)
    {
        var project = new TempProject(Directory.CreateTempSubdirectory("ftdsharp-test-").FullName);
        project.Write(file, text);
        return project;
    }

    public void Write(string file, string text) => File.WriteAllText(System.IO.Path.Combine(Path, file), text);

    public void Dispose() => Directory.Delete(Path, recursive: true);

    /// <summary>Behaviour that logs <paramref name="word"/> every tick.</summary>
    public static string Beacon(string word) => $$"""
        namespace Demo;

        public sealed class Beacon(Construct ship) : Behaviour
        {
            protected override async Routine Run()
            {
                while (true)
                {
                    Log("{{word}}");
                    await Tick.Next;
                }
            }
        }
        """;
}
