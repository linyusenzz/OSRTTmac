namespace OSRTT.MacApp.Services;

public static class TestAppDiscovery
{
    private const string TestAppRelativePath = "UE4 Project 5.7 - 5/Binaries/Mac/ResponseTimeTest.app";

    public static IReadOnlyList<string> GetCandidatePaths()
    {
        var candidates = new List<string>();
        var appSupportRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OSRTT-UE5");

        AddMacAppCandidates(candidates, Path.Combine(appSupportRoot, "Binaries", "Mac"));

        AddKnownRepoRelativeCandidates(candidates);

        var repoRoot = ResolveRepoRoot();
        if (Directory.Exists(repoRoot))
        {
            candidates.Add(Path.Combine(repoRoot, TestAppRelativePath));
            foreach (var projectRoot in EnumerateProjectRoots(repoRoot))
            {
                AddMacAppCandidates(candidates, Path.Combine(projectRoot, "Binaries", "Mac"));
                AddMacAppCandidates(candidates, Path.Combine(projectRoot, "MacNoEditor"));
                AddMacAppCandidates(candidates, Path.Combine(projectRoot, "Saved", "StagedBuilds", "MacNoEditor"));
                AddMacAppCandidates(candidates, Path.Combine(projectRoot, "Saved", "StagedBuilds", "MacNoEditor", "ResponseTimeTest", "Binaries", "Mac"));
                AddMacAppCandidates(candidates, Path.Combine(projectRoot, "Saved", "StagedBuilds", "MacNoEditor", "ResponseTimeTest"));
            }
        }

        return candidates
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static string ResolveBestPath()
    {
        return GetCandidatePaths().FirstOrDefault(PathExists) ?? GetCandidatePaths().FirstOrDefault() ?? string.Empty;
    }

    public static bool PathExists(string path)
    {
        return File.Exists(path) || Directory.Exists(path);
    }

    public static bool IsAppBundle(string path)
    {
        return path.EndsWith(".app", StringComparison.OrdinalIgnoreCase) && Directory.Exists(path);
    }

    public static string ResolveExecutablePath(string path)
    {
        if (!IsAppBundle(path))
        {
            return path;
        }

        var macOsFolder = Path.Combine(path, "Contents", "MacOS");
        if (!Directory.Exists(macOsFolder))
        {
            return path;
        }

        var bundleName = Path.GetFileNameWithoutExtension(path);
        var executables = Directory.GetFiles(macOsFolder)
            .Where(file => !Path.GetFileName(file).StartsWith(".", StringComparison.Ordinal))
            .ToArray();

        return executables.FirstOrDefault(file => string.Equals(Path.GetFileName(file), bundleName, StringComparison.OrdinalIgnoreCase)) ??
               executables.FirstOrDefault(file => Path.GetFileName(file).Contains("Shipping", StringComparison.OrdinalIgnoreCase)) ??
               executables.FirstOrDefault() ??
               path;
    }

    private static void AddMacAppCandidates(List<string> candidates, string root)
    {
        candidates.Add(Path.Combine(root, "ResponseTimeTest-Mac-Shipping.app"));
        candidates.Add(Path.Combine(root, "ResponseTimeTest-Mac-Shipping.app", "Contents", "MacOS", "ResponseTimeTest-Mac-Shipping"));
        candidates.Add(Path.Combine(root, "ResponseTimeTest.app"));
        candidates.Add(Path.Combine(root, "ResponseTimeTest.app", "Contents", "MacOS", "ResponseTimeTest"));
        candidates.Add(Path.Combine(root, "ResponseTimeTest"));
    }

    private static void AddKnownRepoRelativeCandidates(List<string> candidates)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            candidates.Add(Path.Combine(current.FullName, TestAppRelativePath));
            candidates.Add(Path.Combine(current.FullName, "OSRTT", TestAppRelativePath));
            current = current.Parent;
        }
    }

    private static IEnumerable<string> EnumerateProjectRoots(string repoRoot)
    {
        return Directory
            .GetDirectories(repoRoot)
            .Where(path =>
            {
                var name = Path.GetFileName(path);
                return name.StartsWith("UE4 Project", StringComparison.OrdinalIgnoreCase) ||
                       name.StartsWith("UE5 Project", StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
    }

    private static string ResolveRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var hasProjectRoots = Directory.GetDirectories(current.FullName)
                .Any(path =>
                {
                    var name = Path.GetFileName(path);
                    return name.StartsWith("UE4 Project", StringComparison.OrdinalIgnoreCase) ||
                           name.StartsWith("UE5 Project", StringComparison.OrdinalIgnoreCase);
                });

            if (hasProjectRoots)
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
    }
}
