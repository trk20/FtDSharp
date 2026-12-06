using FtDSharp.Mod;
using UnityEngine;

/// <summary>
/// Block that opens the construct's script window. It holds no state, because the project and console belong to the
/// construct. The game finds this class from the item definition by its simple name, so the name must not clash with
/// any other block class.
/// </summary>
public class FtDSharpScriptBlock : Block
{
    public ConstructScriptsModule? Scripts => (MainConstruct as MainConstruct)?.MainModuleDictionary.Get<ConstructScriptsModule>();

    public override void Secondary(Transform T) => new ScriptBlockUi(this).ActivateGui();

    public override InteractionReturn Secondary()
    {
        var hover = new InteractionReturn
        {
            SpecialNameField = "FtDSharp script block",
            SpecialBasicDescriptionField = "Runs the C# project deployed to this construct",
        };
        if (SessionLocator.Problem is { } problem) hover.AddExtraLine(problem);
        else if (Scripts is { } scripts)
        {
            hover.AddExtraLine(scripts.Console.Status);
            if (scripts.Console.Lines is { Count: > 0 } lines) hover.AddExtraLine(lines[lines.Count - 1]);
        }
        hover.AddExtraLine("Press <<Q>> to deploy and to see logs and errors");
        return hover;
    }
}
