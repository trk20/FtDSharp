using System;
using BrilliantSkies.Common.Modules;
using BrilliantSkies.DataManagement.Attributes;
using BrilliantSkies.DataManagement.Packages;
using BrilliantSkies.DataManagement.Vars;
using BrilliantSkies.Modding;
using FtDSharp.Protocol;

namespace FtDSharp.Mod;

public interface IConstructScripts : IFullModuleInterface { }

public interface IConstructScriptsRestricted : IRestrictedModuleInterface { }

/// <summary>
/// Saved data of a construct's scripts. The variable indices identify fields on disk, so never reuse one.
/// </summary>
public class ConstructScriptsSave(uint uniqueId) : DataPackage(uniqueId)
{
    [Variable(0u, "Project archive", "")]
    public VarByteArray Archive { get; set; } = new(Array.Empty<byte>());

    [Variable(1u, "Project hash", "")]
    public VarString Hash { get; set; } = new("", 200);

    [Variable(2u, "Project folder", "")]
    public VarString ProjectFolder { get; set; } = new("", 1000);
}

/// <summary>
/// Store for a construct's deployed project and its console. The game creates one per construct and saves it in the blueprint.
/// </summary>
[ConstructModule(typeof(IConstructScripts), typeof(IConstructScriptsRestricted))]
public class ConstructScriptsModule(MainConstruct construct) : MainConstructModule(construct), IConstructScripts, IConstructScriptsRestricted
{
    // Identifies this module's data inside the construct's saved bytes. Must never change or collide with a game module.
    public override ulong UniqueSetId => 0x4674445368617032uL;

    public ConstructScriptsSave Library { get; set; } = new(1u);

    public ScriptConsole Console { get; } = new();

    public EntityHandle<ConstructEntity> Handle => ConstructHandles.Handle(_construct);

    /// <summary>Full set of what the running project reads, so snapshots can know to carry it. </summary>
    public ReadSet ReadSet { get; private set; } = ReadSet.Empty;

    public byte[] SavedArchive => Library.Archive.Us;

    /// <summary>Short content hash of <see cref="SavedArchive"/>, empty if nothing is saved.</summary>
    public string SavedHash => Library.Hash.Us;

    public string ProjectFolder(string fallback) => Library.ProjectFolder.Us is { Length: > 0 } folder ? folder : fallback;

    public void ChooseProjectFolder(string folder) => Library.ProjectFolder.Us = folder.Trim();

    public void Apply(DeployResult result)
    {
        if (result.Succeeded)
        {
            Library.Archive.Us = result.Archive;
            Library.Hash.Us = result.Hash;
            ReadSet = result.ReadSet;
        }
        Console.Apply(result);
    }

    protected override void CleanUp(CleanUpPhase phase) { }
}
