using System.Reflection;
using FtDSharp.CodeGen.Overrides;
using FtDSharp.CodeGen.Emitting;
using FtDSharp.CodeGen.Reporting;
using FtDSharp.CodeGen.SchemaBuilding;
using FtDSharp.CodeGen.Scanning;

const string Usage = "Usage: FtDSharp.CodeGen <protocol|sdk|mod|report> <output folder or report file> <game items folder>";
if (args is not [var target, var output, var itemsFolder])
{
    Console.Error.WriteLine(Usage);
    return 2;
}

var items = Directory.EnumerateFiles(itemsFolder, "*.item", SearchOption.AllDirectories)
    .Select(path => ItemReader.Read(File.ReadAllText(path)))
    .OfType<ScannedItem>();
var scanned = GameScanner.Scan(LoadableTypes(typeof(Block).Assembly), items);
var (schema, report) = SchemaBuilder.Build(scanned, FtdMappingOverrides.Build());
foreach (var problem in report.Errors)
{
    Console.Error.WriteLine(problem.Where is { } where
        ? $"{where.File}({where.Line}): error FTDGEN: {problem.Text}"
        : $"FtDSharp.CodeGen : error FTDGEN: {problem.Text}");
}
if (report.HasErrors) return 1;

if (target == "report")
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
    File.WriteAllText(output, ReportWriter.Write(schema, report));
    return 0;
}

IReadOnlyList<GeneratedFile>? files = target switch
{
    "protocol" => ProtocolKeysEmitter.Emit(schema),
    "sdk" => SdkEmitter.Emit(schema),
    "mod" => BlockAccessEmitter.Emit(schema),
    _ => null,
};
if (files is null)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

Directory.CreateDirectory(output);
foreach (var stale in Directory.EnumerateFiles(output, "*.g.cs", SearchOption.AllDirectories)) File.Delete(stale);
foreach (var file in files)
{
    var path = Path.Combine(output, file.Name);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, file.Content);
}
Console.WriteLine($"Generated {files.Count} {target} files for schema {schema.Hash}.");
return 0;

static Type[] LoadableTypes(Assembly assembly)
{
    try { return assembly.GetTypes(); }
    catch (ReflectionTypeLoadException e) { return [.. e.Types.OfType<Type>()]; }
}
