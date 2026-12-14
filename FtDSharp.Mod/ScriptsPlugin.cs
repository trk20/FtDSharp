using System;
using System.IO;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Core.Timing;
using BrilliantSkies.Modding;
using FtDSharp.Protocol;
using HarmonyLib;
using UnityEngine;

namespace FtDSharp.Mod;

/// <summary>Entry point to the mod. Manages worker startup and disposal.</summary>
public sealed class ScriptsPlugin : GamePlugin
{
    private static readonly TimeSpan WorkerStartup = TimeSpan.FromSeconds(30);

    public string name => "FtDSharp v2";
    public Version version => new(0, 0, 1);

    public void OnSave() { }

    public void OnLoad()
    {
        string modDirectory = Path.GetDirectoryName(typeof(ScriptsPlugin).Assembly.Location) ?? ".";
        string worker = Path.Combine(modDirectory, "worker", Path.DirectorySeparatorChar == '\\' ? "FtDSharp.Worker.exe" : "FtDSharp.Worker");
        try
        {
            var registry = new BlockAccessRegistry();
            var blocks = new BlockIndexes(registry.KindOf);
            GeneratedBlockAccess.Register(registry, new BlockReferences(blocks)); // Bind generated readers and writers to detect schema mismatch early.
            HandWrittenBlockAccess.Register(registry);
            // Use AdvLogger to write to the game's log folder - game turns off default Unity logger.
            AdvLogger.LogInfo($"[FtDSharp] schema {Schema.Hash}: {registry.KindCount} kinds, {registry.MemberCount} members, {registry.ActionCount} actions");
            foreach (string failure in registry.PrivateGetterFailures) AdvLogger.LogError("[FtDSharp] private getter failed, so the members behind it are off: " + failure, LogOptions.None);
            BlockStateEvents.Changed = blocks.OnStateChanged;
            BlockStateEvents.Install(new Harmony("ftdsharp.v2"));

            var supervisor = new WorkerSupervisor(
                () => HostLink.Start(worker, "host", line => AdvLogger.LogInfo("[FtDSharp worker] " + line), WorkerStartup),
                message => AdvLogger.LogInfo("[FtDSharp] " + message));
            supervisor.Update();
            var session = new WorkerSession(supervisor, registry, blocks, Path.Combine(modDirectory, "Projects", "Example"), message => AdvLogger.LogInfo("[FtDSharp] " + message));
            SessionLocator.Session = session;
            var hook = new PostPhysicsHook(() => TryExecute(() => session.PublishSnapshotIfDue(
                StaticConstructablesManager.Constructables, Time.fixedDeltaTime, Time.fixedTimeAsDouble, Time.realtimeSinceStartupAsDouble)));
            GameEvents.UpdateEvent.RegWithEvent(_ => TryExecute(hook.EnsureInstalled));
            GameEvents.PreFixedUpdateEvent.RegWithEvent(_ => TryExecute(session.Collect));
            GameEvents.GameQuit.RegWithEvent(session.Dispose);
#if FTDSHARP_TEST_HARNESS
            if (Testing.TestControl.StartIfRequested(session) is { } control)
            {
                GameEvents.UpdateEvent.RegWithEvent(_ => TryExecute(() => control.Update(StaticConstructablesManager.Constructables)));
                GameEvents.GameQuit.RegWithEvent(control.Dispose);
                AdvLogger.LogInfo($"[FtDSharp] test control listening on port {control.Port}");
            }
#endif
            AdvLogger.LogInfo("[FtDSharp] worker starting");
        }
        catch (Exception ex)
        {
            SessionLocator.Failure = $"FtDSharp did not load: {ex.Message}";
            AdvLogger.LogException("[FtDSharp] " + SessionLocator.Failure, ex, LogOptions.None);
        }
    }

    private static bool TryExecute(Action action)
    {
        try { action(); return true; }
        catch (Exception ex)
        {
            if (SessionLocator.Failure is null) AdvLogger.LogException("[FtDSharp] script link failed", ex, LogOptions.None);
            SessionLocator.Failure = $"The script link failed: {ex.Message}";
            return false;
        }
    }
}
