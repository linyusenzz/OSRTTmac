using OSRTT.Core.Processing;

namespace OSRTT.MacApp.Models;

public sealed class ImportedResultsSummary
{
    public string FilePath { get; init; } = string.Empty;
    public string FileType { get; init; } = string.Empty;
    public int RawResultCount { get; init; }
    public int ProcessedResultCount { get; init; }
    public int GammaRowCount { get; init; }
    public int TestLatencyCount { get; init; }
    public ProcessData.runSettings? RunSettings { get; init; }
    public IReadOnlyList<ProcessData.rawResultData> RawResults { get; init; } = Array.Empty<ProcessData.rawResultData>();
    public IReadOnlyList<ProcessData.processedResult> ProcessedResults { get; init; } = Array.Empty<ProcessData.processedResult>();
    public IReadOnlyList<int[]> GammaRawRows { get; init; } = Array.Empty<int[]>();
}
