namespace OSRTT.Core.Settings;

public sealed class ProcessingOptions
{
    public int MovingAverageSize { get; set; } = 20;
    public bool FlickerCulling { get; set; } = true;
}

public static class ProcessingContext
{
    public static ProcessingOptions Options { get; } = new();
}
