using System.Text.RegularExpressions;

namespace OSRTT.MacApp.Services;

public sealed class ResultsStore
{
    private readonly AppPaths _paths;

    public ResultsStore(AppPaths paths)
    {
        _paths = paths;
    }

    public string CreateRunFolder(string displayName, int refreshRate, string connection, string testType)
    {
        _paths.EnsureCreated();

        var safeDisplay = Sanitize(displayName);
        var safeConnection = Sanitize(connection);
        var monitorInfo = $"{testType}-{safeDisplay}-{refreshRate}-{safeConnection}";
        var nextNumber = 1;
        foreach (var folder in Directory.GetDirectories(_paths.ResultsRoot, $"*-{monitorInfo}*"))
        {
            var name = Path.GetFileName(folder);
            if (name.Length >= 3 && int.TryParse(name[..3], out var number) && number >= nextNumber)
            {
                nextNumber = number + 1;
            }
        }

        var folderName = $"{nextNumber:000}-{monitorInfo}";
        var fullPath = Path.Combine(_paths.ResultsRoot, folderName);
        Directory.CreateDirectory(fullPath);
        return fullPath;
    }

    public string CreateResultsFile(string folderPath, string fileName, string content)
    {
        Directory.CreateDirectory(folderPath);
        var fullPath = Path.Combine(folderPath, fileName);
        File.WriteAllText(fullPath, content);
        return fullPath;
    }

    private static string Sanitize(string value)
    {
        var sanitized = Regex.Replace(value, @"[^\w\d\s -]", string.Empty);
        sanitized = Regex.Replace(sanitized.Trim(), @"\s+", "-");
        return string.IsNullOrWhiteSpace(sanitized) ? "Unknown" : sanitized;
    }
}
