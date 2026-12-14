// Client for driving the game through the mod's test control channel.
// Needs a Debug deploy of the mod: dotnet build FtDSharp.Mod -t:Deploy. 
// Create test scenarios as throwaway file-based apps:
// ```csharp
// #:include ~/Projects/FtDSharp/tools/InGame.cs
// using var game = InGame.LaunchIntoDesigner();
// var a = game.SpawnBlueprint("/path/a.blueprint", 0, 10, 0);
// game.DeployProject(a, "/path/project");
// Thread.Sleep(10_000);
// Console.WriteLine(string.Join('\n', game.ReadScriptConsole(a)));
// game.SaveScreenshot("/path/shot.png");
// ```
// Run via `dotnet run scenario.cs`

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;

/// <summary>Construct in play. Commands address constructs by <see cref="Id"/>.</summary>
public sealed record InGameConstruct(int Id, string Name, string Position)
{
    public static InGameConstruct Parse(string line) =>
        line.Split('\t') is [var id, var name, var position]
            ? new(int.Parse(id, CultureInfo.InvariantCulture), name, position)
            : throw new FormatException("not a construct line: " + line);
}

public sealed class InGameCommandFailed(string message) : Exception(message);

/// <summary>The running game, booted into the designer, with a connection to the test control channel.</summary>
public sealed class InGame : IDisposable
{
    public static readonly string GameDirectory = Environment.GetEnvironmentVariable("FTD_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local/share/Steam/steamapps/common/From The Depths");
    public static readonly string DataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "From The Depths");
    public static readonly string ModDirectory = Path.Combine(DataDirectory, "Mods", "FtDSharpV2");
    private const string SteamAppId = "268650";

    private readonly Process _process;
    private readonly TcpClient _client;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;

    private InGame(Process process, TcpClient client)
    {
        _process = process;
        _client = client;
        NetworkStream stream = client.GetStream();
        _reader = new StreamReader(stream, Encoding.UTF8);
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
    }

    /// <summary>
    /// Boot the game into the designer and wait until the designer has loaded. 
    /// The designer spawns with the default construct so need to call <see cref="RemoveAllConstructs"/> for an empty scene.
    /// </summary>
    public static InGame LaunchIntoDesigner(int startupSeconds = 180)
    {
        if (Process.GetProcessesByName("From_The_Depths").Length > 0) throw new InvalidOperationException("The game is already running, close it first.");
        if (Process.GetProcessesByName("steam").Length == 0)
        {
            // Game needs steam running to start properly
            Process.Start(new ProcessStartInfo("steam", "-silent") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
            Thread.Sleep(TimeSpan.FromSeconds(20));
        }
        int port = FreePort();
        // The "designer" argument currently stops at the launcher, but a boot script skips the launcher.
        var start = new ProcessStartInfo(Path.Combine(GameDirectory, "From_The_Depths.x86_64"), [BootScript()])
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["FTDSHARP_TEST_PORT"] = port.ToString(CultureInfo.InvariantCulture);
        start.Environment["SteamAppId"] = SteamAppId;
        start.Environment["SteamGameId"] = SteamAppId;
        Process process = Process.Start(start)!;
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var deadline = Stopwatch.StartNew();
        while (true)
        {
            if (process.HasExited) throw new InvalidOperationException($"The game exited during startup with code {process.ExitCode}.");
            try
            {
                var game = new InGame(process, new TcpClient(IPAddress.Loopback.ToString(), port));
                game.SendCommand("wait-for-designer");
                return game;
            }
            catch (SocketException) when (deadline.Elapsed.TotalSeconds < startupSeconds)
            {
                Thread.Sleep(1000);
            }
        }
    }

    private static string BootScript([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "designer.boot.json");

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    /// <summary>Run a command and return its data lines. Throws <see cref="InGameCommandFailed"/> if it gets an error reply.</summary>
    public IReadOnlyList<string> SendCommand(params object[] words)
    {
        _writer.WriteLine(string.Join('\t', words.Select(w => Convert.ToString(w, CultureInfo.InvariantCulture))));
        var data = new List<string>();
        while (_reader.ReadLine() is { } line)
        {
            if (line.StartsWith("| ", StringComparison.Ordinal)) data.Add(line[2..]);
            else if (line == "ok") return data;
            else if (line.StartsWith("error", StringComparison.Ordinal))
                throw new InGameCommandFailed(line[Math.Min(6, line.Length)..] + string.Concat(data.Select(d => "\n  " + d)));
        }
        throw new InGameCommandFailed("The game closed the connection.");
    }

    public IReadOnlyList<InGameConstruct> ListConstructs() => [.. SendCommand("list-constructs").Select(InGameConstruct.Parse)];

    /// <summary>Spawn a blueprint file at a position in the game's current frame.</summary>
    public InGameConstruct SpawnBlueprint(string blueprint, float x, float y, float z) =>
        InGameConstruct.Parse(SendCommand("spawn-blueprint", Path.GetFullPath(blueprint), x, y, z)[0]);

    public void RemoveConstruct(InGameConstruct construct) => SendCommand("remove-construct", construct.Id);

    public void RemoveAllConstructs()
    {
        foreach (InGameConstruct construct in ListConstructs()) RemoveConstruct(construct);
    }

    /// <summary>
    /// Lock the camera onto the construct and orbit it, following it as it moves. 
    /// Yaw is in degrees from the construct's heading so 0 looks along its bow from behind. 
    /// Pitch is how much the camera looks down at the construct.
    /// </summary>
    public void FocusCamera(InGameConstruct construct, float yawDegrees = 0, float pitchDegrees = 20, float distanceMeters = 50) =>
        SendCommand("focus-camera", construct.Id, yawDegrees, pitchDegrees, distanceMeters);

    /// <summary>Deploy a project folder and return the project hash.</summary>
    public string DeployProject(InGameConstruct construct, string projectFolder) =>
        SendCommand("deploy-project", construct.Id, Path.GetFullPath(projectFolder))[0];

    /// <summary>Status line, compiler diagnostics and recent log lines of the construct's scripts.</summary>
    public IReadOnlyList<string> ReadScriptConsole(InGameConstruct construct) => SendCommand("read-script-console", construct.Id);

    /// <summary>Save the game view (including the UI) as a PNG.</summary>
    public string SaveScreenshot(string path) => SendCommand("save-screenshot", Path.GetFullPath(path))[0];

    /// <summary>Worker startup or link failure if present.</summary>
    public string? ScriptLinkProblem() => SendCommand("script-link-problem").FirstOrDefault();

    /// <summary>Lines of the game's newest log that contain the text.</summary>
    public static IEnumerable<string> ReadGameLog(string containing = "FtDSharp") =>
        new DirectoryInfo(Path.Combine(DataDirectory, "Logs")).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc).First()
            .FullName is var log ? File.ReadLines(log).Where(l => l.Contains(containing, StringComparison.Ordinal)) : [];

    /// <summary>Quit the game and kill it if it doesn't exit within 30 s.</summary>
    public void Dispose()
    {
        if (!_process.HasExited)
        {
            try { SendCommand("quit-game"); }
            catch (Exception ex) when (ex is IOException or InGameCommandFailed) { }
            if (!_process.WaitForExit(TimeSpan.FromSeconds(30))) _process.Kill();
        }
        _client.Dispose();
        _process.Dispose();
    }
}
