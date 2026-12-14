#if FTDSHARP_TEST_HARNESS
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Assets.Scripts;
using Assets.Scripts.Persistence;
using BrilliantSkies.Core.FilesAndFolders;
using BrilliantSkies.Core.Types;
using BrilliantSkies.Core.UniverseRepresentation;
using BrilliantSkies.Ftd.Avatar;
using BrilliantSkies.Ftd.Avatar.Movement;
using BrilliantSkies.Ftd.Persistence.Inits;
using BrilliantSkies.Ftd.Planets.Instances;
using BrilliantSkies.Ftd.Planets.Instances.Headers;
using UnityEngine;

namespace FtDSharp.Mod.Testing;

/// <summary>
/// Loopback command channel for allowing test scripts to drive the game. 
/// Command are lines of tab-separated words, replies are any number of "| " data lines then a line that starts with "ok" or "error". 
/// Commands specify construct's by unique id.
/// Only compiled into Debug builds, and only listens if the launcher sets <see cref="PortVariable"/>.
/// </summary>
internal sealed class TestControl : IDisposable
{
    public const string PortVariable = "FTDSHARP_TEST_PORT";

    private readonly TcpListener _listener;
    private readonly WorkerSession _session;
    private readonly ConcurrentQueue<(string Line, StreamWriter Reply)> _received = new();
    private (Func<IReadOnlyList<MainConstruct>, Reply?> Step, StreamWriter Reply)? _current;

    private TestControl(int port, WorkerSession session)
    {
        _session = session;
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        new Thread(AcceptClients) { IsBackground = true, Name = "FtDSharp test control" }.Start();
    }

    public static TestControl? StartIfRequested(WorkerSession session) =>
        int.TryParse(Environment.GetEnvironmentVariable(PortVariable), out int port) ? new TestControl(port, session) : null;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    private void AcceptClients()
    {
        try
        {
            while (true)
            {
                using TcpClient client = _listener.AcceptTcpClient();
                using NetworkStream stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                while (reader.ReadLine() is { } line) _received.Enqueue((line, writer));
            }
        }
        catch (SocketException) { } // The listener was stopped.
        catch (ObjectDisposedException) { }
    }

    /// <summary>Advance the in-progress command or start the next one. Commands run sequentially on the main thread.</summary>
    public void Update(IReadOnlyList<MainConstruct> constructs)
    {
        if (_current is null && _received.TryDequeue(out var next)) _current = (Parse(next.Line), next.Reply);
        if (_current is not { } current || current.Step(constructs) is not { } reply) return;
        _current = null;
        try
        {
            foreach (string line in reply.Data) current.Reply.WriteLine("| " + line);
            current.Reply.WriteLine(reply.Outcome);
        }
        catch (IOException) { } // The script disconnected.
    }

    private Func<IReadOnlyList<MainConstruct>, Reply?> Parse(string line)
    {
        string[] words = line.Split('\t');
        return words switch
        {
            ["wait-for-designer"] => _ => !ModeChanger.Instance.IsChanging && InstanceSpecification.i.Header.Type == InstanceType.Designer ? Reply.Ok() : null,
            ["list-constructs"] => constructs => Reply.Ok(constructs.Select(Describe)),
            ["spawn-blueprint", var path, var x, var y, var z] => _ => SpawnBlueprint(path, new Vector3(float.Parse(x), float.Parse(y), float.Parse(z))),
            ["remove-construct", var id] => constructs => WithConstruct(constructs, id, construct =>
            {
                construct.DestroyCompletely(DestroyReason.Wiped);
                return Reply.Ok();
            }),
            // Simulate "focus camera on this vehicle"
            ["focus-camera", var id, var yaw, var pitch, var distance] => FocusCamera(id, float.Parse(yaw), float.Parse(pitch), float.Parse(distance)),
            ["deploy-project", var id, var folder] => DeployProject(id, folder),
            ["read-script-console", var id] => constructs => WithConstruct(constructs, id, construct => construct.MainModuleDictionary.Get<ConstructScriptsModule>() is { } scripts
                ? Reply.Ok(new[] { "status: " + scripts.Console.Status }
                    .Concat(scripts.Console.Diagnostics.Select(d => "diagnostic: " + d))
                    .Concat(scripts.Console.Lines))
                : Reply.Error("construct missing scripts module")),
            ["save-screenshot", var path] => SaveScreenshot(path),
            ["script-link-problem"] => _ => Reply.Ok(SessionLocator.Problem is { } problem ? [problem] : Array.Empty<string>()),
            ["quit-game"] => _ =>
            {
                Application.Quit();
                return Reply.Ok();
            },
            _ => _ => Reply.Error("unknown command: " + line),
        };
    }

    private static string Describe(MainConstruct construct) => $"{construct.UniqueId}\t{construct.GetName()}\t{construct.myTransform.position}";

    /// <summary>Spawn a blueprint file at a given position.</summary>
    private static Reply SpawnBlueprint(string path, Vector3 framePosition)
    {
        if (!File.Exists(path)) return Reply.Error("no blueprint at " + path);
        if (new BlueprintFile(new FilesystemFileSource(path)).Load() is not { } blueprint) return Reply.Error("game failed to read " + path);
        Vector3d position = PlanetList.MainFrame.FramePositionToUniversalPosition(framePosition);
        MainConstruct? construct = new BlueprintInitialisation().Run(
            new BlueprintPositioning(position, Quaternion.identity),
            new Blueprint2Construct(blueprint, SpawnInstructions.IgnoreDamage | SpawnInstructions.Creative | SpawnInstructions.KeepAiMode) { AssignNameToForce = true },
            GAME_STATE.MyTeam);
        return construct is null ? Reply.Error("game failed to spawn " + path) : Reply.Ok([Describe(construct)]);
    }

    /// <summary>
    /// Lock the camera onto the construct then set the orbit.
    /// Yaw is measured from the construct's heading and pitch is how far the camera looks down. 
    /// Angles are set once the camera is in orbit mode.
    /// </summary>
    private static Func<IReadOnlyList<MainConstruct>, Reply?> FocusCamera(string id, float yaw, float pitch, float distance)
    {
        bool focused = false;
        return constructs =>
        {
            if (Find(constructs, id) is not { } construct) return Reply.Error("no construct with id " + id);
            if (ClientInterface.GetInterface()?.Get_I_world_cCameraControl() is not cCameraControl camera) return Reply.Error("the game has no camera control to focus");
            if (!focused)
            {
                camera.FocusThisConstruct(construct);
                focused = true;
                return null;
            }
            if (!camera.IsConstructMode || camera.ConstructCamera is not { } orbit || orbit.ConstructToFocus != construct) return null;
            orbit.PivotDistance = distance;
            orbit.MouseLook.Match(new Vector3(pitch, yaw, 0));
            return Reply.Ok();
        };
    }

    private static Reply WithConstruct(IReadOnlyList<MainConstruct> constructs, string id, Func<MainConstruct, Reply> act) =>
        Find(constructs, id) is { } construct ? act(construct) : Reply.Error("no construct with id " + id);

    private static MainConstruct? Find(IReadOnlyList<MainConstruct> constructs, string id) =>
        int.TryParse(id, out int uniqueId) ? constructs.FirstOrDefault(c => c.UniqueId == uniqueId) : null;

    /// <summary>
    /// Deploy when the worker is up and the construct doesn't have a pending restore, then reply with the result. 
    /// </summary>
    private Func<IReadOnlyList<MainConstruct>, Reply?> DeployProject(string id, string folder)
    {
        ConstructScriptsModule? target = null;
        int request = 0;
        return constructs =>
        {
            if (target is null)
            {
                if (SessionLocator.Problem is { } problem) return Reply.Error(problem);
                if (Find(constructs, id) is not { } construct) return Reply.Error("no construct with id " + id);
                if (construct.MainModuleDictionary.Get<ConstructScriptsModule>() is not { } scripts) return Reply.Error("the construct has no scripts module");
                if (!_session.IsReady) return null;
                if (scripts.SavedArchive.Length > 0 && scripts.Console.LastResult is null) return null;
                target = scripts;
                scripts.ChooseProjectFolder(folder);
                request = _session.Deploy(scripts);
                return null;
            }
            if (target.Console.LastResult is not { } result || result.RequestId != request) return null;
            return result.Succeeded
                ? Reply.Ok(["hash " + result.Hash])
                : Reply.Error("refused", result.Diagnostics);
        };
    }

    /// <summary>Capture the game view and reply when the file is written (at the end of that frame). </summary>
    private static Func<IReadOnlyList<MainConstruct>, Reply?> SaveScreenshot(string path)
    {
        long lastSize = -1;
        File.Delete(path);
        ScreenCapture.CaptureScreenshot(path);
        return _ =>
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0) return null;
            if (file.Length != lastSize)
            {
                lastSize = file.Length;
                return null;
            }
            return Reply.Ok(new[] { path });
        };
    }

    public void Dispose() => _listener.Stop();

    private sealed class Reply(string outcome, IEnumerable<string> data)
    {
        public string Outcome => outcome;
        public IEnumerable<string> Data => data;

        public static Reply Ok() => new("ok", Array.Empty<string>());
        public static Reply Ok(IEnumerable<string> data) => new("ok", data);
        public static Reply Error(string message) => new("error " + message, Array.Empty<string>());
        public static Reply Error(string message, IEnumerable<string> data) => new("error " + message, data);
    }
}
#endif
