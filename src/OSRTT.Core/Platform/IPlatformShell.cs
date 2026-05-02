namespace OSRTT.Core.Platform;

public interface IPlatformShell
{
    string AppDataDirectory { get; }
    void OpenPath(string path);
    void OpenUrl(string url);
}
