using System.Text;
using OSRTT.Core.Processing;

namespace OSRTT.MacApp.Services;

public sealed class ResultsImportExportService
{
    public IReadOnlyList<string> ListCsvFiles(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return Array.Empty<string>();
        }

        return Directory.GetFiles(folderPath, "*.csv")
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ThenByDescending(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .Select(file => file.FullName)
            .ToArray();
    }

    public string ExportProcessedResults(string folderPath, string fileName, IReadOnlyList<ProcessData.processedResult> results, ProcessData.runSettings? runSettings = null)
    {
        Directory.CreateDirectory(folderPath);

        var csv = new StringBuilder();
        csv.AppendLine("Starting RGB,End RGB,Complete Response Time (ms),Initial Response Time (ms),Perceived Response Time (ms),Overshoot,Visual Response Rating,Input Lag (ms)");

        foreach (var item in results)
        {
            csv.AppendLine(string.Join(",",
                item.StartingRGB,
                item.EndRGB,
                item.compTime,
                item.initTime,
                item.perTime,
                item.Overshoot,
                item.visualResponseRating,
                item.inputLag));
        }

        if (runSettings is not null)
        {
            csv.AppendLine(System.Text.Json.JsonSerializer.Serialize(runSettings));
        }

        var fullPath = Path.Combine(folderPath, fileName);
        File.WriteAllText(fullPath, csv.ToString());
        return fullPath;
    }
}
