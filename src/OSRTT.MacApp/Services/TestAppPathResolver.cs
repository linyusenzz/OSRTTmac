namespace OSRTT.MacApp.Services;

public static class TestAppPathResolver
{
    public static string ResolveDefaultPath()
    {
        return TestAppDiscovery.ResolveBestPath();
    }
}
