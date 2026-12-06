using System;
using System.IO;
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
            Debug.Log($"[FtDSharp] schema {Schema.Hash}: {registry.KindCount} kinds, {registry.MemberCount} members, {registry.ActionCount} actions");
            foreach (string failure in registry.PrivateGetterFailures) Debug.LogError("[FtDSharp] private getter failed, so the members behind it are off: " + failure);
            BlockStateEvents.Changed = blocks.OnStateChanged;
            BlockStateEvents.Install(new Harmony("ftdsharp.v2"));

            var link = HostLink.Start(worker, "host", line => Debug.Log("[FtDSharp worker] " + line), WorkerStartup);
            var session = new WorkerSession(link, registry, blocks, Path.Combine(modDirectory, "Projects", "Example"), message => Debug.Log("[FtDSharp] " + message));
            SessionLocator.Session = session;
            var hook = new PostPhysicsHook(() => TryExecute(() => session.PublishSnapshotIfDue(
                StaticConstructablesManager.Constructables, Time.fixedDeltaTime, Time.fixedTimeAsDouble, Time.realtimeSinceStartupAsDouble)));
            GameEvents.UpdateEvent.RegWithEvent(_ => TryExecute(hook.EnsureInstalled));
            GameEvents.PreFixedUpdateEvent.RegWithEvent(_ => TryExecute(session.Collect));
            GameEvents.GameQuit.RegWithEvent(session.Dispose);
            Debug.Log("[FtDSharp] worker started");
        }
        catch (Exception ex)
        {
            SessionLocator.Failure = $"The script worker did not start: {ex.Message}";
            Debug.LogError("[FtDSharp] " + SessionLocator.Failure + "\n" + ex);
        }
    }

    private static bool TryExecute(Action action)
    {
        try { action(); return true; }
        catch (Exception ex)
        {
            if (SessionLocator.Failure is null) Debug.LogError("[FtDSharp] " + ex);
            SessionLocator.Failure = $"The script link failed: {ex.Message}";
            return false;
        }
    }
}
