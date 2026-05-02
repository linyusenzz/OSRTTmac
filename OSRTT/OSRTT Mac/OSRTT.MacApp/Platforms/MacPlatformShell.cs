using System.Diagnostics;
using OSRTT.Core.Platform;

namespace OSRTT.MacApp.Platforms;

public sealed class MacPlatformShell : IPlatformShell
{
    public string AppDataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OSRTT");

    public void OpenPath(string path)
    {
        Process.Start(new ProcessStartInfo("open", Quote(path)) { UseShellExecute = false });
    }

    public void OpenUrl(string url)
    {
        Process.Start(new ProcessStartInfo("open", Quote(url)) { UseShellExecute = false });
    }

    private static string Quote(string value) => $"\"{value}\"";
}
