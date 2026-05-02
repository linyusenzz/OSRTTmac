namespace OSRTT.MacApp.Models;

public sealed class AppSettings
{
    public int Runs { get; set; } = 3;
    public int CaptureTime { get; set; } = 4;
    public int FpsLimitIndex { get; set; }
    public bool VSyncEnabled { get; set; } = true;
    public int InputLagClicks { get; set; } = 20;
    public double InputLagTimeBetweenSeconds { get; set; } = 0.3;
    public int MovingAverageSize { get; set; } = 20;
    public bool FlickerCulling { get; set; } = true;
    public string LastResultsFolder { get; set; } = string.Empty;
    public string LastImportedFolder { get; set; } = string.Empty;
    public string LastSelectedDisplayId { get; set; } = string.Empty;
    public string TestAppPath { get; set; } = string.Empty;
}
