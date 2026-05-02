namespace OSRTT.Core.Platform;

public static class BoardCommands
{
    public static string Stop() => "X";
    public static string SetRuns(int runsZeroBased) => $"M{runsZeroBased}";
    public static string SetVSync(bool enabled) => $"V{(enabled ? 1 : 0)}";
    public static string SetExtendedGamma(bool enabled) => $"Q{(enabled ? 1 : 0)}";
    public static string SetMode(int mode) => $"M{mode}";
    public static string TriggerTestHandshake() => "T";
    public static string UpdateVoltage() => "U";
    public static string StartInputLag() => "P";
    public static string QueryBoard() => "J";
    public static string OpenOsd() => "O";
    public static string SetCaptureTime(int captureTime) => $"S{captureTime}";
    public static string SetLatencyCapture(int captureTime) => $"N{captureTime}";
    public static string SetBrightness(int value) => $"B{value}";
    public static string SetHexValue(string hex) => hex;
    public static string SetRgbTransition(int start, int end) => $"{start}{end}";
    public static string SetLatencyPreset(string key) => $"L{key}";
}
