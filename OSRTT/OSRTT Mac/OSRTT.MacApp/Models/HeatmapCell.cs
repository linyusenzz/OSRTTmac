namespace OSRTT.MacApp.Models;

public sealed class HeatmapCell
{
    public string Label { get; init; } = string.Empty;
    public string Value { get; init; } = "-";
    public string BackgroundHex { get; init; } = "#2B2B2B";
}
