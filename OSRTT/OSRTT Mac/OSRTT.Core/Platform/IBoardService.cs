namespace OSRTT.Core.Platform;

public interface IBoardService : IDisposable
{
    event EventHandler<string> MessageReceived;
    IReadOnlyList<string> GetAvailablePorts();
    bool IsConnected { get; }
    string PortName { get; }
    void Connect(string portName);
    void Disconnect();
    void Send(string message);
}
