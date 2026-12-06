namespace FtDSharp.Projects;

public sealed record Deployment(ProjectSnapshot Source, CompileResult Build);

public enum DeployOutcome { Deployed, AlreadyDeployed, RejectedWithErrors, NoWorkingCopy }

public readonly record struct SessionStatus(bool HasWorkingCopy, bool HasErrors, bool HasUndeployedChanges);

/// <summary>
/// Edits to one project. Every edit is compiled, but only an explicit deploy that compiles replaces what's running.
/// </summary>
public sealed class EditingSession(ScriptCompiler compiler)
{
    private ProjectSnapshot? _working;

    public CompileResult? Check { get; private set; }
    public Deployment? Deployed { get; private set; }

    public SessionStatus Status => new(
        HasWorkingCopy: _working is not null,
        HasErrors: Check is { Succeeded: false },
        HasUndeployedChanges: _working is not null && _working.Hash != Deployed?.Source.Hash);

    public CompileResult UpdateWorkingCopy(ProjectSnapshot snapshot)
    {
        if (Check is null || snapshot.Hash != _working?.Hash)
            Check = compiler.Compile(snapshot);
        _working = snapshot;
        return Check;
    }

    public DeployOutcome Deploy()
    {
        if (_working is null || Check is null) return DeployOutcome.NoWorkingCopy;
        if (!Check.Succeeded) return DeployOutcome.RejectedWithErrors;
        if (_working.Hash == Deployed?.Source.Hash) return DeployOutcome.AlreadyDeployed;
        Deployed = new Deployment(_working, Check);
        return DeployOutcome.Deployed;
    }
}
