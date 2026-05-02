using System.IO.Ports;
using System.Text;
using System.Threading;
using OSRTT.Core.Platform;

namespace OSRTT.MacApp.Platforms;

public sealed class SerialBoardService : IBoardService
{
    private static readonly string[] PreferredPortPrefixes =
    {
        "/dev/cu.usbmodem",
        "/dev/tty.usbmodem",
        "cu.usbmodem",
        "tty.usbmodem"
    };

    private static readonly string[] FallbackPortPrefixes =
    {
        "/dev/cu.",
        "/dev/tty.",
        "cu.",
        "tty."
    };

    private static readonly string[] BoardIdentityMarkers =
    {
        "FW:",
        "UniqueID",
        "USB V:",
        "Ready to test",
        "Handshake",
        "CSVersion",
        "Starting Pro Potentiometer Check"
    };

    private static readonly string[] BoardFailureMarkers =
    {
        "TEST CANCELLED",
        "Error"
    };

    private const int PassiveIdentityObservationTimeoutMs = 5000;
    private const int PreferredPortObservationTimeoutMs = 1500;
    private const int BoardInputFrameSize = 8;

    private SerialPort? _port;
    private readonly StringBuilder _lineBuffer = new();
    private readonly object _sendLock = new();
    private readonly object _validationLock = new();
    private ManualResetEventSlim? _pendingValidation;
    private string? _validationError;
    private string? _validationResponse;

    public event EventHandler<string>? MessageReceived;

    public bool IsConnected => _port?.IsOpen == true;

    public string PortName => _port?.PortName ?? string.Empty;

    public IReadOnlyList<string> GetAvailablePorts()
    {
        var ports = SerialPort.GetPortNames()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var preferred = ports.Where(IsPreferredBoardPort).ToArray();
        if (preferred.Length > 0)
        {
            return preferred;
        }

        var fallback = ports.Where(IsFallbackBoardPort).ToArray();
        return fallback.Length > 0 ? fallback : ports;
    }

    public void Connect(string portName)
    {
        Disconnect();

        _lineBuffer.Clear();

        _port = new SerialPort(portName)
        {
            BaudRate = 115200,
            DtrEnable = true,
            ReadTimeout = 5000,
            WriteTimeout = 5000,
            ReadBufferSize = 1024 * 1024,
            NewLine = "\n"
        };

        _port.DataReceived += OnDataReceived;

        try
        {
            _port.Open();
            ValidateConnectedBoard();
        }
        catch
        {
            Disconnect();
            throw;
        }
    }

    public void Disconnect()
    {
        lock (_validationLock)
        {
            _validationError = null;
            _validationResponse = null;
            _pendingValidation = null;
        }

        if (_port is null) return;

        try
        {
            _port.DataReceived -= OnDataReceived;
            if (_port.IsOpen) _port.Close();
        }
        finally
        {
            _port.Dispose();
            _port = null;
        }

        _lineBuffer.Clear();
    }

    public void Send(string message)
    {
        if (_port is null || !_port.IsOpen)
            throw new InvalidOperationException("Board is not connected.");

        lock (_sendLock)
        {
            _port.Write(FrameCommand(message));
        }
    }

    public void Dispose() => Disconnect();

    private void ValidateConnectedBoard()
    {
        if (_port is null || !_port.IsOpen)
        {
            throw new InvalidOperationException("Board is not connected.");
        }

        using var waitHandle = new ManualResetEventSlim(false);

        lock (_validationLock)
        {
            _validationError = null;
            _validationResponse = null;
            _pendingValidation = waitHandle;
        }

        try
        {
            var preferredPort = IsPreferredBoardPort(PortName);
            var observed = waitHandle.Wait(preferredPort
                ? PreferredPortObservationTimeoutMs
                : PassiveIdentityObservationTimeoutMs);

            lock (_validationLock)
            {
                if (!string.IsNullOrWhiteSpace(_validationError))
                {
                    throw new InvalidOperationException($"板卡识别失败: {_validationError}");
                }

                if (!observed)
                {
                    if (preferredPort)
                    {
                        return;
                    }

                    throw new InvalidOperationException($"连接后未收到 OSRTT 板卡识别响应: {PortName}");
                }

                if (string.IsNullOrWhiteSpace(_validationResponse))
                {
                    throw new InvalidOperationException($"连接后未收到 OSRTT 板卡识别响应: {PortName}");
                }
            }
        }
        finally
        {
            lock (_validationLock)
            {
                _validationError = null;
                _validationResponse = null;
                _pendingValidation = null;
            }
        }
    }

    private void OnDataReceived(object? sender, SerialDataReceivedEventArgs e)
    {
        if (_port is null || !_port.IsOpen) return;

        try
        {
            var chunk = _port.ReadExisting();
            if (string.IsNullOrEmpty(chunk)) return;

            _lineBuffer.Append(chunk);

            var buffered = _lineBuffer.ToString();
            var start = 0;
            int newline;

            while ((newline = buffered.IndexOf('\n', start)) >= 0)
            {
                var line = buffered[start..newline].Trim('\r', ' ');
                start = newline + 1;

                if (!string.IsNullOrWhiteSpace(line))
                {
                    HandleReceivedLine(line);
                }
            }

            _lineBuffer.Clear();
            if (start < buffered.Length)
            {
                _lineBuffer.Append(buffered[start..]);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SerialBoardService.OnDataReceived error: {ex.Message}");
        }
    }

    private void HandleReceivedLine(string line)
    {
        CompleteValidationIfNeeded(line);
        MessageReceived?.Invoke(this, line);
    }

    private void CompleteValidationIfNeeded(string line)
    {
        lock (_validationLock)
        {
            if (_pendingValidation is null)
            {
                return;
            }

            if (ContainsAny(line, BoardFailureMarkers))
            {
                _validationError = line;
                _pendingValidation.Set();
                return;
            }

            if (ContainsAny(line, BoardIdentityMarkers))
            {
                _validationResponse = line;
                _pendingValidation.Set();
            }
        }
    }

    private static bool IsPreferredBoardPort(string portName) => MatchesPrefix(portName, PreferredPortPrefixes);

    private static bool IsFallbackBoardPort(string portName) => MatchesPrefix(portName, FallbackPortPrefixes);

    private static bool MatchesPrefix(string value, IEnumerable<string> prefixes)
    {
        return prefixes.Any(prefix => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private static bool ContainsAny(string value, IEnumerable<string> markers)
    {
        return markers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static string FrameCommand(string message)
    {
        if (string.IsNullOrEmpty(message) ||
            message.Length >= BoardInputFrameSize ||
            message.Contains('\n') ||
            message.Contains('\r'))
        {
            return message;
        }

        return message.PadRight(BoardInputFrameSize, ' ');
    }
}
