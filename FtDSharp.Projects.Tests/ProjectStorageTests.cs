using FtDSharp.Projects;
using Shouldly;

namespace FtDSharp.Projects.Tests;

public class ProjectStorageTests
{
    [Test]
    public void A_project_survives_being_packed_into_a_blueprint_and_back()
    {
        var original = ProjectSnapshot.Create(
        [
            new SourceFile("Entry.cs", "class Entry { /* ünïcödé */ }"),
            new SourceFile("Guidance/Missile.cs", string.Concat(Enumerable.Repeat("// padding\n", 5000))),
        ]);

        byte[] packed = ProjectArchive.Pack(original);

        ProjectArchive.TryUnpack(packed, out var restored).ShouldBeTrue();
        restored.Hash.ShouldBe(original.Hash);
        restored.Files.ShouldBe(original.Files);
        packed.Length.ShouldBeLessThan(2000);
    }

    [Test]
    public void Damaged_or_foreign_bytes_are_refused_rather_than_thrown_on()
    {
        byte[] packed = ProjectArchive.Pack(ProjectSnapshot.Create([new SourceFile("A.cs", "class A { }")]));

        ProjectArchive.TryUnpack([], out _).ShouldBeFalse();
        ProjectArchive.TryUnpack([99, 1, 2, 3], out _).ShouldBeFalse();
        ProjectArchive.TryUnpack(packed[..^4], out _).ShouldBeFalse();
        ProjectArchive.TryUnpack([packed[0], .. new byte[40]], out _).ShouldBeFalse();
    }

    [Test]
    public void The_same_files_have_the_same_identity_whatever_their_order_or_path_separator()
    {
        var a = ProjectSnapshot.Create([new SourceFile("B.cs", "b"), new SourceFile("Sub/A.cs", "a")]);
        var b = ProjectSnapshot.Create([new SourceFile("Sub\\A.cs", "a"), new SourceFile("B.cs", "b")]);
        var changed = ProjectSnapshot.Create([new SourceFile("Sub/A.cs", "a!"), new SourceFile("B.cs", "b")]);

        b.Hash.ShouldBe(a.Hash);
        changed.Hash.ShouldNotBe(a.Hash);
    }

    [Test]
    public void Reading_a_folder_takes_sources_and_skips_build_output_and_hidden_folders()
    {
        string root = Directory.CreateTempSubdirectory("ftdsharp-test").FullName;
        try
        {
            foreach (string path in (string[])["Entry.cs", "Sub/Helper.cs", "obj/Generated.cs", "bin/Debug/Old.cs", ".git/hook.cs", "notes.txt"])
            {
                string full = Path.Combine(root, path);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, "// " + path);
            }

            ProjectFolder.TryRead(root, out var snapshot).ShouldBeTrue();

            snapshot.Files.Select(f => f.Path).ShouldBe(["Entry.cs", "Sub/Helper.cs"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
