using System.Globalization;
using System.Text.Json;
using OSRTT.Core.Processing;
using OSRTT.MacApp.Models;

namespace OSRTT.MacApp.Services;

public sealed class ResultsCsvParser
{
    public ImportedResultsSummary Parse(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        if (fileName.Contains("RAW-OSRTT", StringComparison.OrdinalIgnoreCase))
        {
            return ParseRaw(filePath);
        }

        if (fileName.Contains("FULL-OSRTT", StringComparison.OrdinalIgnoreCase) ||
            (!fileName.Contains("RAW", StringComparison.OrdinalIgnoreCase) &&
             !fileName.Contains("GAMMA", StringComparison.OrdinalIgnoreCase) &&
             !fileName.Contains("INPUT", StringComparison.OrdinalIgnoreCase)))
        {
            return ParseFull(filePath);
        }

        throw new InvalidOperationException("Unsupported OSRTT CSV format.");
    }

    private static ImportedResultsSummary ParseRaw(string filePath)
    {
        var rawResults = new List<ProcessData.rawResultData>();
        var gammaRawRows = new List<int[]>();
        var testLatencyCount = 0;
        ProcessData.runSettings? runSettings = null;

        foreach (var fullLine in File.ReadLines(filePath))
        {
            if (string.IsNullOrWhiteSpace(fullLine)) continue;

            if (fullLine.Contains("{"))
            {
                runSettings = JsonSerializer.Deserialize<ProcessData.runSettings>(fullLine);
                continue;
            }

            var values = fullLine.Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (values.Length < 2) continue;

            var intLine = values.Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            if (intLine.Length < 2) continue;

            if (intLine[0] == 1000)
            {
                testLatencyCount += intLine.Length;
            }
            else if (intLine[0] == intLine[1])
            {
                // Gamma calibration row: StartRGB == EndRGB, rest are sensor samples
                gammaRawRows.Add(intLine);
            }
            else if (intLine.Length >= 5)
            {
                rawResults.Add(new ProcessData.rawResultData
                {
                    StartingRGB = intLine[0],
                    EndRGB = intLine[1],
                    TimeTaken = intLine[2],
                    SampleCount = intLine[3],
                    SampleTime = (double)intLine[2] / intLine[3],
                    Samples = intLine.Skip(4).ToList()
                });
            }
        }

        return new ImportedResultsSummary
        {
            FilePath = filePath,
            FileType = "RAW",
            RawResultCount = rawResults.Count,
            ProcessedResultCount = 0,
            GammaRowCount = gammaRawRows.Count,
            TestLatencyCount = testLatencyCount,
            RunSettings = runSettings,
            RawResults = rawResults,
            GammaRawRows = gammaRawRows
        };
    }

    private static ImportedResultsSummary ParseFull(string filePath)
    {
        var processedResults = new List<ProcessData.processedResult>();
        ProcessData.runSettings? runSettings = null;

        foreach (var fullLine in File.ReadLines(filePath))
        {
            if (string.IsNullOrWhiteSpace(fullLine) || fullLine.Contains("RGB"))
            {
                continue;
            }

            if (fullLine.Contains("{"))
            {
                runSettings = JsonSerializer.Deserialize<ProcessData.runSettings>(fullLine);
                continue;
            }

            var values = fullLine.Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (values.Length < 7)
            {
                continue;
            }

            var nums = values.Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            processedResults.Add(new ProcessData.processedResult
            {
                StartingRGB = (int)nums[0],
                EndRGB = (int)nums[1],
                compTime = nums[2],
                initTime = nums[3],
                perTime = nums[4],
                Overshoot = nums[5],
                visualResponseRating = nums[6],
                inputLag = nums.Length > 7 ? nums[7] : 0
            });
        }

        return new ImportedResultsSummary
        {
            FilePath = filePath,
            FileType = "FULL",
            RawResultCount = 0,
            ProcessedResultCount = processedResults.Count,
            GammaRowCount = 0,
            TestLatencyCount = 0,
            RunSettings = runSettings,
            ProcessedResults = processedResults
        };
    }
}
