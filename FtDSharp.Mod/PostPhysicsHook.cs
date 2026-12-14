using System;
using System.Collections.Generic;
using UnityEngine.LowLevel;

namespace FtDSharp.Mod;

/// <summary>
/// Callback appended to Unity's FixedUpdate phase, which runs after the physics step. It is installed on the first
/// frame instead of when the plugin loads so that the game has already set up the normal player loop and things don't get messed up.
/// </summary>
internal sealed class PostPhysicsHook(Action afterPhysics)
{
    private bool _installed;

    public void EnsureInstalled()
    {
        if (_installed) return;
        _installed = true;
        PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();
        PlayerLoopSystem[] phases = root.subSystemList;
        for (int i = 0; i < phases.Length; i++)
        {
            if (phases[i].type != typeof(UnityEngine.PlayerLoop.FixedUpdate)) continue;
            var systems = new List<PlayerLoopSystem>(phases[i].subSystemList)
            {
                new() { type = typeof(PostPhysicsHook), updateDelegate = () => afterPhysics() },
            };
            phases[i].subSystemList = [.. systems];
            root.subSystemList = phases;
            PlayerLoop.SetPlayerLoop(root);
            return;
        }
        throw new InvalidOperationException("Unity's FixedUpdate phase was not found in the player loop.");
    }
}
