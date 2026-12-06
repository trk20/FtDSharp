using Microsoft.CodeAnalysis;

namespace FtDSharp.Projects;

/// <summary>
/// Factory for the compiler that scripts are built with: the SDK and its generator, with the default banned-API list.
/// </summary>
public static class SdkToolchain
{
    public static ScriptCompiler CreateCompiler() => new(
        [.. PlatformReferences.OfRunningRuntime(), MetadataReference.CreateFromFile(typeof(Behaviour).Assembly.Location)],
        [new Generators.BehaviourGenerator()],
        BannedApis.Default);
}
