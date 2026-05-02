namespace OSRTT.Core.Platform;

public interface IDisplayService
{
    IReadOnlyList<DisplayInfo> GetDisplays();
}
