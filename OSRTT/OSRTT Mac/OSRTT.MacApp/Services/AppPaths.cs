using OSRTT.Core.Platform;

namespace OSRTT.MacApp.Services;

public sealed class AppPaths
{
    public AppPaths(IPlatformShell shell)
    {
        Root = shell.AppDataDirectory;
        ResultsRoot = Path.Combine(AppContext.BaseDirectory, "Results");
        ImportsRoot = Path.Combine(Root, "Imports");
        SettingsFile = Path.Combine(Root, "userSettings.json");
        ArduinoCliRoot = Path.Combine(Root, "arduinoCLI");
    }

    public string Root { get; }
    public string ResultsRoot { get; }
    public string ImportsRoot { get; }
    public string SettingsFile { get; }
    public string ArduinoCliRoot { get; }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(ResultsRoot);
        Directory.CreateDirectory(ImportsRoot);
        Directory.CreateDirectory(ArduinoCliRoot);
    }
}
