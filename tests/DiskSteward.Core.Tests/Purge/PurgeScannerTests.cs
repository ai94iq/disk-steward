using DiskSteward.Core.Analyze;
using DiskSteward.Core.Purge;

namespace DiskSteward.Core.Tests.Purge;

public sealed class PurgeScannerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("disksteward-purge-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Folder(params string[] parts)
    {
        var path = Path.Combine([_root, .. parts]);
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Touch(string folder, string name, int bytes)
    {
        var file = Path.Combine(folder, name);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(file, new byte[bytes]);
    }

    private IReadOnlyList<PurgeArtifact> Scan() =>
        new PurgeScanner(new FolderScanner()).Scan(_root, new ScanProgress(), TestContext.Current.CancellationToken);

    [Fact]
    public void A_node_project_reports_its_node_modules()
    {
        var project = Folder("app");
        Touch(project, "package.json", 10);
        Touch(Path.Combine(project, "node_modules", "left-pad"), "index.js", 64);

        var artifact = Assert.Single(Scan());

        Assert.Equal("node_modules", artifact.Kind);
        Assert.Equal(64, artifact.Size);
        Assert.Equal(project, artifact.Project);
    }

    [Fact]
    public void A_dotnet_project_reports_bin_and_obj_by_size()
    {
        var project = Folder("api");
        Touch(project, "Api.csproj", 10);
        Touch(Path.Combine(project, "bin"), "Api.dll", 100);
        Touch(Path.Combine(project, "obj"), "Api.dll", 20);

        var found = Scan();

        Assert.Equal(["bin", "obj"], found.Select(a => a.Kind).Order());
        Assert.Equal(120, found.Sum(a => a.Size));
    }

    [Fact]
    public void Artifact_folders_outside_a_project_are_not_reported()
    {
        Touch(Folder("random", "node_modules"), "lib.js", 32);

        Assert.Empty(Scan());
    }

    [Fact]
    public void Nested_projects_are_found_under_a_solution()
    {
        var solution = Folder("repo");
        Touch(solution, "repo.slnx", 10);
        var nested = Folder("repo", "src", "web");
        Touch(nested, "package.json", 10);
        Touch(Path.Combine(nested, "dist"), "app.js", 48);

        var artifact = Assert.Single(Scan());

        Assert.Equal("dist", artifact.Kind);
        Assert.Equal(nested, artifact.Project);
    }

    [Fact]
    public void A_project_without_artifacts_reports_nothing()
    {
        var project = Folder("docs-only");
        Touch(project, "package.json", 10);

        Assert.Empty(Scan());
    }
}
