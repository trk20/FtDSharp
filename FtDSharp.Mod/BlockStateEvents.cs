using System;
using HarmonyLib;

namespace FtDSharp.Mod;

/// <summary>
/// Harmony postfix on the game's <c>Block.BlockStateChanged</c>, triggered by any block state change via <c>base.StateChanged</c>.
/// That method is patched instead of <c>StateChanged</c>, whose one-line body Mono might have inlined into overrides compiled before the patch.
/// </summary>
internal static class BlockStateEvents
{
    private const string Patched = "BlockStateChanged";

    /// <summary>Called after each block state change.</summary>
    public static Action<Block, IBlockStateChange>? Changed { get; set; }

    public static void Install(Harmony harmony)
    {
        var target = AccessTools.Method(typeof(Block), Patched)
            ?? throw new MissingMethodException(nameof(Block), Patched);
        harmony.Patch(target, postfix: new HarmonyMethod(typeof(BlockStateEvents), nameof(Postfix)));
    }

    private static void Postfix(Block __instance, IBlockStateChange change) => Changed?.Invoke(__instance, change);
}
