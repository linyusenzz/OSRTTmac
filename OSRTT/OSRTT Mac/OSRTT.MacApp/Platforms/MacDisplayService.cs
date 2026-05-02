using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using OSRTT.Core.Platform;

namespace OSRTT.MacApp.Platforms;

public sealed class MacDisplayService : IDisplayService
{
    public IReadOnlyList<DisplayInfo> GetDisplays()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return new[] { FallbackDisplay("default") };
        }

        try
        {
            var coreGraphicsDisplays = GetCoreGraphicsDisplays();
            if (coreGraphicsDisplays.Count > 0) return coreGraphicsDisplays;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"MacDisplayService.GetCoreGraphicsDisplays error: {ex.Message}");
        }

        try
        {
            var output = RunProfiler();
            var displays = ParseDisplays(output);
            if (displays.Count > 0) return displays;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"MacDisplayService.GetDisplays error: {ex.Message}");
        }

        return new[] { FallbackDisplay("main") };
    }

    private static DisplayInfo FallbackDisplay(string id) => new()
    {
        Id = id,
        Name = "Built-in Display",
        Resolution = "Auto",
        RefreshRate = 60,
        Connection = "Internal"
    };

    private static List<DisplayInfo> GetCoreGraphicsDisplays()
    {
        const uint maxDisplays = 16;
        var displayIds = new uint[maxDisplays];
        var result = CGGetActiveDisplayList(maxDisplays, displayIds, out var displayCount);
        if (result != 0 || displayCount == 0)
        {
            return new List<DisplayInfo>();
        }

        var mainDisplayId = CGMainDisplayID();
        var displays = new List<DisplayInfo>();
        for (var i = 0; i < displayCount; i++)
        {
            var displayId = displayIds[i];
            var bounds = CGDisplayBounds(displayId);
            var width = (int)Math.Round(bounds.Size.Width);
            var height = (int)Math.Round(bounds.Size.Height);
            var refreshRate = GetDisplayRefreshRate(displayId);
            var isBuiltIn = CGDisplayIsBuiltin(displayId) != 0;
            var isMain = displayId == mainDisplayId;
            var name = isBuiltIn ? "Built-in Display" : $"Display {displayId}";
            var connection = isBuiltIn ? "Internal" : "External";

            displays.Add(new DisplayInfo
            {
                Id = displayId.ToString(),
                Name = isMain ? $"{name} Main" : name,
                Resolution = width > 0 && height > 0 ? $"{width} x {height}" : "Auto",
                RefreshRate = refreshRate > 0 ? refreshRate : 60,
                Connection = connection,
                X = (int)Math.Round(bounds.Origin.X),
                Y = (int)Math.Round(bounds.Origin.Y),
                Width = width,
                Height = height
            });
        }

        return displays
            .OrderByDescending(display => display.Id == mainDisplayId.ToString())
            .ThenBy(display => display.X)
            .ToList();
    }

    private static int GetDisplayRefreshRate(uint displayId)
    {
        var mode = CGDisplayCopyDisplayMode(displayId);
        if (mode == IntPtr.Zero)
        {
            return 0;
        }

        try
        {
            return (int)Math.Round(CGDisplayModeGetRefreshRate(mode));
        }
        finally
        {
            CGDisplayModeRelease(mode);
        }
    }

    private static string RunProfiler()
    {
        var psi = new ProcessStartInfo
        {
            FileName = "system_profiler",
            Arguments = "SPDisplaysDataType",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        var process = Process.Start(psi) ?? throw new InvalidOperationException("Unable to start system_profiler.");
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output;
    }

    private static List<DisplayInfo> ParseDisplays(string output)
    {
        var displays = new List<DisplayInfo>();
        var lines = output.Split('\n');

        string? currentName = null;
        string resolution = "Auto";
        string connection = "Unknown";
        int refreshRate = 0;
        var index = 0;

        // Indentation markers for display name lines (8 spaces in system_profiler output)
        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;

            // A display entry starts with exactly 8-space indent and ends with ':'
            // but is NOT a known sub-key
            if (IsDisplayNameLine(line, trimmed))
            {
                if (currentName != null)
                {
                    displays.Add(MakeDisplay(index++, currentName, resolution, refreshRate, connection));
                }
                currentName = trimmed.TrimEnd(':');
                resolution = "Auto";
                connection = "Unknown";
                refreshRate = 0;
                continue;
            }

            if (trimmed.StartsWith("Resolution:", StringComparison.OrdinalIgnoreCase))
            {
                // e.g. "Resolution: 2560 x 1440 (2560 x 1440 Retina)"
                var val = trimmed["Resolution:".Length..].Trim();
                // Keep just the first part before any parenthesis
                var parenIdx = val.IndexOf('(');
                resolution = (parenIdx > 0 ? val[..parenIdx] : val).Trim();
            }
            else if (trimmed.StartsWith("Connection Type:", StringComparison.OrdinalIgnoreCase))
            {
                connection = trimmed["Connection Type:".Length..].Trim();
            }
            else if (trimmed.StartsWith("Display Type:", StringComparison.OrdinalIgnoreCase))
            {
                // e.g. "Display Type: Built-in Retina Display"
                // Use as connection hint if connection is still unknown
                if (connection == "Unknown")
                {
                    var dtype = trimmed["Display Type:".Length..].Trim();
                    if (dtype.Contains("Built-in", StringComparison.OrdinalIgnoreCase))
                        connection = "Internal";
                }
            }
            else if (trimmed.StartsWith("Framebuffer Depth:", StringComparison.OrdinalIgnoreCase) ||
                     trimmed.StartsWith("Pixel Depth:", StringComparison.OrdinalIgnoreCase))
            {
                // ignore
            }
            else
            {
                // Try to extract refresh rate from lines like "Resolution: 2560 x 1440 @ 60 Hz"
                var rateMatch = Regex.Match(trimmed, @"@\s*(\d+)\s*Hz", RegexOptions.IgnoreCase);
                if (rateMatch.Success && int.TryParse(rateMatch.Groups[1].Value, out var hz))
                {
                    if (hz > refreshRate) refreshRate = hz;
                }
            }
        }

        if (currentName != null)
        {
            displays.Add(MakeDisplay(index, currentName, resolution, refreshRate, connection));
        }

        return displays;
    }

    private static bool IsDisplayNameLine(string line, string trimmed)
    {
        if (!trimmed.EndsWith(':')) return false;
        // Must be at 8-space indent (display-level entries in system_profiler)
        if (line.Length < 8 || !line.StartsWith("        ")) return false;
        if (line.StartsWith("         ")) return false; // deeper indent = sub-key

        // Exclude known sub-keys
        string[] subKeys =
        {
            "Resolution:", "Display Type:", "Main Display:", "Mirror:", "Online:",
            "Automatically Adjust Brightness:", "Connection Type:", "Framebuffer Depth:",
            "Pixel Depth:", "Color LCD:", "EDID:", "Vendor ID:", "Product ID:"
        };
        return !subKeys.Any(k => trimmed.StartsWith(k, StringComparison.OrdinalIgnoreCase));
    }

    private static DisplayInfo MakeDisplay(int index, string name, string resolution, int refreshRate, string connection) =>
        new()
        {
            Id = $"display-{index}",
            Name = name,
            Resolution = resolution,
            RefreshRate = refreshRate,
            Connection = connection
        };

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern int CGGetActiveDisplayList(uint maxDisplays, [Out] uint[] activeDisplays, out uint displayCount);

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern uint CGMainDisplayID();

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern CGRect CGDisplayBounds(uint display);

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern int CGDisplayIsBuiltin(uint display);

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern IntPtr CGDisplayCopyDisplayMode(uint display);

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern double CGDisplayModeGetRefreshRate(IntPtr mode);

    [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
    private static extern void CGDisplayModeRelease(IntPtr mode);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct CGPoint
    {
        public readonly double X;
        public readonly double Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct CGSize
    {
        public readonly double Width;
        public readonly double Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct CGRect
    {
        public readonly CGPoint Origin;
        public readonly CGSize Size;
    }
}
