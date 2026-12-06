using BrilliantSkies.Ui.Consoles;
using BrilliantSkies.Ui.Consoles.Getters;
using BrilliantSkies.Ui.Consoles.Interpretters.Simple;
using BrilliantSkies.Ui.Consoles.Interpretters.Subjective;
using BrilliantSkies.Ui.Consoles.Interpretters.Subjective.Texts;
using BrilliantSkies.Ui.Consoles.Segments;
using BrilliantSkies.Ui.Tips;

namespace FtDSharp.Mod;
// temporary UI for the script block
internal sealed class ScriptBlockUi(FtDSharpScriptBlock focus) : ConsoleUi<FtDSharpScriptBlock>(focus)
{
    protected override ConsoleWindow BuildInterface(string suggestedName = "")
    {
        ConsoleWindow window = NewWindow(0, "FtDSharp scripts", WindowSizing.GetCentralLarge());
        window.DisplayTextPrompt = false;
        window.SetMultipleTabs(new ProjectTab(window, _focus));
        return window;
    }
}

internal sealed class ProjectTab(ConsoleWindow window, FtDSharpScriptBlock focus) : SuperScreen<FtDSharpScriptBlock>(window, focus)
{
    private const int MaxDiagnosticsShown = 20;

    public override Content Name => new("Project", new ToolTip("The C# project this construct runs"));

    public override void Build()
    {
        ScreenSegmentStandard project = CreateStandardSegment();
        project.AddInterpretter(TextInput<FtDSharpScriptBlock>.Quick(
            _focus,
            M.m((FtDSharpScriptBlock b) => b.Scripts is { } v ? v.ProjectFolder(SessionLocator.Session?.DefaultProjectFolder ?? "") : ""),
            "Project folder",
            new ToolTip("Folder holding the project's .cs files. Edit them in any editor, then deploy."),
            (b, folder) => b.Scripts?.ChooseProjectFolder(folder)));
        project.AddInterpretter(Button.Quick(
            "Deploy",
            new ToolTip("Compile the folder and run it on this construct. A project that does not compile is refused and the running one stays."),
            () =>
            {
                if (SessionLocator.Problem is null && _focus.Scripts is { } scripts) SessionLocator.Session?.Deploy(scripts);
            }));
        project.AddInterpretter(SubjectiveDisplay<FtDSharpScriptBlock>.Quick(_focus, M.m((FtDSharpScriptBlock b) =>
            SessionLocator.Problem ?? b.Scripts?.Console.Status ?? "This block is not on a construct.")));

        CreateHeader("Compiler messages", new ToolTip("Errors and warnings from the last deploy"));
        ScreenSegmentStandard diagnostics = CreateStandardSegment();
        for (int i = 0; i < MaxDiagnosticsShown; i++) AddLine(diagnostics, i, b => b.Scripts?.Console.Diagnostics);

        CreateHeader("Log", new ToolTip("Most recent lines logged by the construct's behaviours"));
        ScreenSegmentStandard log = CreateStandardSegment();
        for (int i = 0; i < ScriptConsole.MaxLines; i++) AddLine(log, i, b => b.Scripts?.Console.Lines);
    }

    private void AddLine(ScreenSegmentStandard segment, int index, System.Func<FtDSharpScriptBlock, System.Collections.Generic.IReadOnlyList<string>?> lines)
    {
        segment.AddInterpretter(SubjectiveDisplay<FtDSharpScriptBlock>.Quick(_focus, M.m((FtDSharpScriptBlock b) =>
                lines(b) is { } list && index < list.Count ? list[index] : "")))
            .SetConditionalDisplayFunction(() => lines(_focus) is { } list && index < list.Count);
    }
}
