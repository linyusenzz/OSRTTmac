namespace OSRTT.MacApp.Models;

public sealed class BoardStatusSnapshot
{
    public string FirmwareVersion { get; set; } = "未知";
    public string UniqueId { get; set; } = "未知";
    public string UsbVoltage { get; set; } = "未知";
    public bool ReadyToTest { get; set; }
    public bool HandshakeSeen { get; set; }
    public bool TestStarted { get; set; }
    public int ResultMessages { get; set; }
    public int GammaMessages { get; set; }
    public string LastError { get; set; } = string.Empty;
}
