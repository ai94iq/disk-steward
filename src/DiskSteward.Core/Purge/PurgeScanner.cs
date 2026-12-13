using DiskSteward.Core.Analyze;
using DiskSteward.Core.Safety;

namespace DiskSteward.Core.Purge;

// Finds build output under one folder the user picked: a project is any folder holding a project
// marker, and its artifacts are the known build folders directly inside it. Nothing is removed
// here, and links are never followed.
public sealed class PurgeScanner(IFolderScanner folders)
{
    private const int MaxDepth = 6;

    private static readonly HashSet<string> ArtifactNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".venv", "venv", "__pycache__", ".pytest_cache", ".mypy_cache", ".ruff_cache",
        "target", "dist", "build", "out", ".next", ".nuxt", ".svelte-kit", ".angular", ".turbo",
        ".parcel-cache", ".gradle", ".vs", "bin", "obj", "coverage", "TestResults", ".dart_tool", "Pods",
    };

    private static readonly string[] MarkerNames =
        ["package.json", "Cargo.toml", "go.mod", "pyproject.toml", "composer.json", "pom.xml",
         "build.gradle", "build.gradle.kts", "pubspec.yaml", "Gemfile", "CMakeLists.txt"];

    private static readonly string[] MarkerExtensions = [".csproj", ".sln", ".slnx", ".xcodeproj"];

    public IReadOnlyList<PurgeArtifact> Scan(string root, ScanProgress progress, CancellationToken ct)
    {
        var found = new List<PurgeArtifact>();
        var pending = new Queue<(string Folder, int Depth)>();
        pending.Enqueue((root, 0));
        while (pending.TryDequeue(out var item))
        {
            ct.ThrowIfCancellationRequested();
            if (!Directory.Exists(item.Folder) || !LocalPath.IsOnLocalDrive(item.Folder) || LocalPath.CrossesLink(item.Folder)) continue;
            if (IsProject(item.Folder)) CollectArtifacts(item.Folder, found, progress, ct);
            if (item.Depth >= MaxDepth) continue;
            foreach (var child in Subfolders(item.Folder)) pending.Enqueue((child, item.Depth + 1));
        }
        return found;
    }

    private static IEnumerable<string> Subfolders(string folder)
    {
        try
        {
            return Directory.EnumerateDirectories(folder)
                .Where(child => !ArtifactNames.Contains(Path.GetFileName(child)))
                .Where(child => Path.GetFileName(child) is not ".git")
                .Where(child => !LocalPath.CrossesLink(child))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsProject(string folder)
    {
        try
        {
            if (MarkerNames.Any(name => File.Exists(Path.Combine(folder, name)))) return true;
            return Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly)
                .Any(file => MarkerExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void CollectArtifacts(string project, List<PurgeArtifact> found, ScanProgress progress, CancellationToken ct)
    {
        foreach (var name in Directory.EnumerateDirectories(project).Select(Path.GetFileName))
        {
            if (name is null || !ArtifactNames.Contains(name)) continue;
            var path = Path.Combine(project, name);
            if (LocalPath.CrossesLink(path)) continue;
            try
            {
                found.Add(new PurgeArtifact(path, name, project, folders.Measure(path, progress, ct)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }
        }
    }
}
