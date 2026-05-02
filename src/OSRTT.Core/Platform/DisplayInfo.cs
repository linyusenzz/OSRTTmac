namespace OSRTT.Core.Platform;

public sealed class DisplayInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Resolution { get; init; }
    public required int RefreshRate { get; init; }
    public string Connection { get; init; } = string.Empty;
    public int X { get; init; }
    public int Y { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
}
