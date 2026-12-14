using FtDSharp.Projects;
using Shouldly;

namespace FtDSharp.Projects.Tests;

public class EditingSessionTests
{
    private static readonly ScriptCompiler Compiler = SdkToolchain.CreateCompiler();

    private static readonly SourceFile Helper = new("Maths/Helper.cs", "namespace Demo; public static class Helper { public static int Twice(int x) => 2 * x; }");
    private static readonly SourceFile Entry = new("Entry.cs", "namespace Demo; public static class Entry { public static int Run() => Helper.Twice(21); }");
    private static readonly SourceFile HalfWritten = new("Entry.cs", "namespace Demo; public static class Entry { public static int Run() => Helper.Twi");

    private static ProjectSnapshot Project(params SourceFile[] files) => ProjectSnapshot.Create(files);

    [Test]
    public void An_edit_is_checked_but_does_not_change_what_is_deployed()
    {
        var session = new EditingSession(Compiler);
        session.UpdateWorkingCopy(Project(Helper, Entry));
        session.Deploy().ShouldBe(DeployOutcome.Deployed);
        var running = session.Deployed;

        var edited = Entry with { Text = Entry.Text.Replace("21", "50") };
        session.UpdateWorkingCopy(Project(Helper, edited)).Succeeded.ShouldBeTrue();

        session.Deployed.ShouldBeSameAs(running);
        session.Status.ShouldBe(new SessionStatus(HasWorkingCopy: true, HasErrors: false, HasUndeployedChanges: true));
    }

    [Test]
    public void Deploying_a_half_written_script_keeps_the_last_good_one_running()
    {
        var session = new EditingSession(Compiler);
        session.UpdateWorkingCopy(Project(Helper, Entry));
        session.Deploy();
        var running = session.Deployed;

        var check = session.UpdateWorkingCopy(Project(Helper, HalfWritten));

        check.Errors.ShouldContain(e => e.Path == "Entry.cs" && e.Line == 1);
        session.Deploy().ShouldBe(DeployOutcome.RejectedWithErrors);
        session.Deployed.ShouldBeSameAs(running);
        session.Status.HasErrors.ShouldBeTrue();
    }

    [Test]
    public void A_deployed_project_runs_code_spanning_several_files()
    {
        var session = new EditingSession(Compiler);
        session.UpdateWorkingCopy(Project(Helper, Entry));
        session.Deploy();

        var assembly = System.Reflection.Assembly.Load([.. session.Deployed!.Build.Assembly!.Value]);
        object? result = assembly.GetType("Demo.Entry")!.GetMethod("Run")!.Invoke(null, null);

        result.ShouldBe(42);
    }

    [Test]
    public void Deploying_twice_without_an_edit_reports_that_nothing_changed()
    {
        var session = new EditingSession(Compiler);
        session.Deploy().ShouldBe(DeployOutcome.NoWorkingCopy);
        session.UpdateWorkingCopy(Project(Helper, Entry));
        session.Deploy().ShouldBe(DeployOutcome.Deployed);
        session.Deploy().ShouldBe(DeployOutcome.AlreadyDeployed);
        session.Status.HasUndeployedChanges.ShouldBeFalse();
    }
}
