namespace OSRTT.MacApp.Models;

public sealed class ProcessedResultRow
{
    public string Transition { get; init; } = string.Empty;
    public string Complete { get; init; } = string.Empty;
    public string Initial { get; init; } = string.Empty;
    public string Perceived { get; init; } = string.Empty;
    public string Overshoot { get; init; } = string.Empty;
    public string Vrr { get; init; } = string.Empty;
    public string InputLag { get; init; } = string.Empty;
}
