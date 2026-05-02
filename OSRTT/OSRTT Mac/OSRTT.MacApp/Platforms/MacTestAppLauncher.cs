using System.Diagnostics;
using System.Text;
using OSRTT.Core.Platform;
using OSRTT.MacApp.Services;

namespace OSRTT.MacApp.Platforms;

public sealed class MacTestAppLauncher : ITestAppLauncher
{
    public MacTestAppLauncher(string executablePath)
    {
        ExecutablePath = executablePath;
    }

    public string ExecutablePath { get; set; }

    public bool CanLaunch => TestAppDiscovery.PathExists(ExecutablePath);

    public Process Launch(DisplayInfo? display = null, bool vSyncEnabled = true)
    {
        if (!CanLaunch)
        {
            throw new FileNotFoundException("Test application not found.", ExecutablePath);
        }

        var arguments = new List<string>
        {
            "-nosplash",
            "-NoCrashDialog",
            "-unattended"
        };
        if (display is not null)
        {
            arguments.Add($"-OSRTTDisplay={QuoteIfNeeded(display.Id)}");
            if (display.Width > 0 && display.Height > 0)
            {
                arguments.Add("-windowed");
                arguments.Add("-ForceRes");
                arguments.Add($"-WinX={display.X}");
                arguments.Add($"-WinY={display.Y}");
                arguments.Add($"-ResX={display.Width}");
                arguments.Add($"-ResY={display.Height}");
            }
        }

        arguments.Add(vSyncEnabled ? "-OSRTTVSync=on" : "-OSRTTVSync=off");
        arguments.Add(vSyncEnabled ? "-VSync" : "-NoVSync");
        arguments.Add(vSyncEnabled ? "-r.VSync=1" : "-r.VSync=0");

        var launchPath = ExecutablePath;
        if (TestAppDiscovery.IsAppBundle(launchPath))
        {
            return Process.Start(new ProcessStartInfo
            {
                FileName = "open",
                Arguments = $"-W -n {QuoteIfNeeded(launchPath)} --args {string.Join(" ", arguments)}",
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(launchPath) ?? Environment.CurrentDirectory
            }) ?? throw new InvalidOperationException("The test application process could not be started.");
        }

        launchPath = TestAppDiscovery.ResolveExecutablePath(ExecutablePath);

        return Process.Start(new ProcessStartInfo
        {
            FileName = launchPath,
            Arguments = string.Join(" ", arguments),
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(launchPath) ?? Environment.CurrentDirectory
        }) ?? throw new InvalidOperationException("The test application process could not be started.");
    }

    public void Activate()
    {
        if (!CanLaunch)
        {
            return;
        }

        try
        {
            var launchPath = TestAppDiscovery.IsAppBundle(ExecutablePath)
                ? ExecutablePath
                : TestAppDiscovery.ResolveExecutablePath(ExecutablePath);

            if (TestAppDiscovery.IsAppBundle(launchPath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "open",
                    Arguments = QuoteIfNeeded(launchPath),
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(launchPath) ?? Environment.CurrentDirectory
                })?.Dispose();
                return;
            }

            var processName = Path.GetFileNameWithoutExtension(launchPath);
            var script = $"tell application \"System Events\" to set frontmost of process \"{EscapeAppleScript(processName)}\" to true";
            Process.Start(new ProcessStartInfo
            {
                FileName = "osascript",
                Arguments = $"-e {QuoteIfNeeded(script)}",
                UseShellExecute = false
            })?.Dispose();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to activate test app: {ex.Message}");
        }
    }

    public void Quit(Process? process = null)
    {
        try
        {
            if (process is { HasExited: false })
            {
                process.CloseMainWindow();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to close test app window: {ex.Message}");
        }

        if (TestAppDiscovery.IsAppBundle(ExecutablePath))
        {
            QuitAppBundle();
        }

        try
        {
            if (process is { HasExited: false } && !process.WaitForExit(3000))
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to stop test app process: {ex.Message}");
        }
    }

    private void QuitAppBundle()
    {
        var appName = Path.GetFileNameWithoutExtension(ExecutablePath);
        if (string.IsNullOrWhiteSpace(appName))
        {
            return;
        }

        try
        {
            var script = $"tell application \"{EscapeAppleScript(appName)}\" to quit";
            using var quitProcess = Process.Start(new ProcessStartInfo
            {
                FileName = "osascript",
                Arguments = $"-e {QuoteIfNeeded(script)}",
                UseShellExecute = false
            });
            quitProcess?.WaitForExit(3000);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to quit test app bundle: {ex.Message}");
        }

        try
        {
            using var killProcess = Process.Start(new ProcessStartInfo
            {
                FileName = "killall",
                Arguments = QuoteIfNeeded(appName),
                UseShellExecute = false
            });
            killProcess?.WaitForExit(3000);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to force quit test app bundle: {ex.Message}");
        }
    }

    private static string QuoteIfNeeded(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "\"\"";
        }

        return value.Contains(' ') || value.Contains('"')
            ? $"\"{value.Replace("\"", "\\\"")}\""
            : value;
    }

    private static string EscapeAppleScript(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
