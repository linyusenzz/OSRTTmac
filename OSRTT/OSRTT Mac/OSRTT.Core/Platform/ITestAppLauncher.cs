using System.Diagnostics;

namespace OSRTT.Core.Platform;

public interface ITestAppLauncher
{
    string ExecutablePath { get; }
    bool CanLaunch { get; }
    Process Launch(DisplayInfo display = null, bool vSyncEnabled = true);
    void Activate();
    void Quit(Process process = null);
}
