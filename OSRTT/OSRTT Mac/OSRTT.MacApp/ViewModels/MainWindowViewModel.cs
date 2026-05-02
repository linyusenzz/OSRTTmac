using System.Diagnostics;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Runtime.CompilerServices;
using Avalonia;
using OSRTT.Core.Platform;
using OSRTT.Core.Processing;
using OSRTT.Core.Settings;
using OSRTT.MacApp.Models;
using OSRTT.MacApp.Platforms;
using OSRTT.MacApp.Services;

namespace OSRTT.MacApp.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private const int DefaultBoardMode = 1;

    private static readonly int[] DefaultRgbSteps = { 0, 51, 102, 153, 204, 255 };
    private static readonly string[] CaptureTimeOptions = { "50ms", "100ms", "150ms", "200ms", "250ms" };
    private static readonly string[] FpsLimitOptions =
    {
        "1000 fps",
        "540 fps",
        "500 fps",
        "480 fps",
        "360 fps",
        "240 fps",
        "170 fps",
        "165 fps",
        "144 fps",
        "120 fps",
        "100 fps",
        "75 fps",
        "60 fps"
    };

    private static readonly (int Fps, string Key)[] BoardLatencyPresets =
    {
        (1000, "049"),
        (540, "234"),
        (500, "225"),
        (480, "226"),
        (360, "050"),
        (240, "051"),
        (170, "052"),
        (165, "053"),
        (144, "054"),
        (120, "055"),
        (100, "056"),
        (75, "057"),
        (60, "048")
    };

    private readonly IBoardService _boardService;
    private readonly IPlatformShell _platformShell;
    private readonly IDisplayService _displayService;
    private readonly ITestAppLauncher _testAppLauncher;
    private readonly SettingsStore _settingsStore;
    private readonly ResultsStore _resultsStore;
    private readonly ResultsImportExportService _resultsImportExportService;
    private readonly ResultsCsvParser _resultsCsvParser;
    private readonly AppSettings _settings;

    private string _selectedPort = string.Empty;
    private string _selectedDisplayId = string.Empty;
    private string _status = "未连接设备";
    private string _resultsFolder = string.Empty;
    private string _testAppPath = string.Empty;
    private string _importFolder = string.Empty;
    private string _selectedImportedFile = string.Empty;
    private string _importSummary = "尚未解析导入文件";
    private string _manualCommand = string.Empty;
    private string _latestBoardMessage = "尚未收到设备消息";
    private int _movingAverageSize = 20;
    private bool _flickerCulling = true;
    private readonly BoardStatusSnapshot _boardStatus = new();
    private int _runCount = 3;
    private int _captureTime = 1;
    private int _fpsLimitIndex;
    private bool _vSyncEnabled = true;
    private int _inputLagClicks = 20;
    private double _inputLagTimeBetweenSeconds = 0.3;
    private bool _inputLagAwaitingStartCommand;
    private int _inputLagShotCount;
    private bool _testWorkflowActive;
    private CancellationTokenSource? _handshakeRetryCts;
    private CancellationTokenSource? _responseTransitionCts;
    private CancellationTokenSource? _testAppFocusCts;
    private CancellationTokenSource? _gammaTimeoutCts;
    private Process? _activeTestAppProcess;
    private Task? _responseTransitionTask;
    private readonly object _responseWorkflowLock = new();
    private readonly List<List<ProcessData.rawResultData>> _responseRunResults = new();
    private readonly List<int[]> _responseGammaRows = new();
    private readonly List<int[]> _responseTestLatencyRows = new();
    private int[] _responseRgbSteps = DefaultRgbSteps.ToArray();
    private int _lastResultStartRgb = -1;
    private int _lastResultEndRgb = -1;
    private bool _nextResultReady;
    private ProcessData.runSettings? _activeRunSettings;
    private bool _responseTestStarted;
    private bool _responseGammaActive;
    private int _responseRunIndex;
    private int _responseBaseIndex;
    private int _responseTargetIndex;
    private bool _responseReverseTransition;
    private bool _inputLagWorkflowActive;
    private string _workflowState = "空闲";
    private string _inputLagState = "未开始";
    private string _inputLagResult = string.Empty;
    private ImportedResultsSummary? _lastImportedSummary;
    private IReadOnlyList<ProcessData.rawResultData> _allRawResults = Array.Empty<ProcessData.rawResultData>();
    private string _selectedWaveformTransition = string.Empty;
    private string _lastSavedCsvPath = string.Empty;
    private DateTime _activeWorkflowStartedAtUtc = DateTime.MinValue;
    private string _activeResultsFolder = string.Empty;
    private string _activeRawFilePath = string.Empty;
    private string _lastAutoSavedRawFilePath = string.Empty;

    public MainWindowViewModel(
        IBoardService boardService,
        IPlatformShell platformShell,
        IDisplayService displayService,
        ITestAppLauncher testAppLauncher,
        SettingsStore settingsStore,
        ResultsStore resultsStore,
        ResultsImportExportService resultsImportExportService,
        ResultsCsvParser resultsCsvParser,
        AppPaths paths)
    {
        _boardService = boardService;
        _platformShell = platformShell;
        _displayService = displayService;
        _testAppLauncher = testAppLauncher;
        _settingsStore = settingsStore;
        _resultsStore = resultsStore;
        _resultsImportExportService = resultsImportExportService;
        _resultsCsvParser = resultsCsvParser;
        _settings = _settingsStore.Load();
        _boardService.MessageReceived += (s, msg) =>
            Avalonia.Threading.Dispatcher.UIThread.Post(() => OnBoardMessageReceived(s, msg));
        ProcessingContext.Options.MovingAverageSize = _settings.MovingAverageSize;
        ProcessingContext.Options.FlickerCulling = _settings.FlickerCulling;

        var lastResultsFolder = GetFolderInsideRoot(_settings.LastResultsFolder, paths.ResultsRoot);
        var lastImportedFolder = GetFolderInsideRoot(_settings.LastImportedFolder, paths.ResultsRoot);
        ResultsFolder = lastResultsFolder ?? "未创建结果目录";
        ImportFolder = lastImportedFolder ?? paths.ResultsRoot;
        var savedTestAppPath = _settings.TestAppPath;
        var discoveredTestAppPath = TestAppDiscovery.ResolveBestPath();
        var resolvedTestAppPath = TestAppDiscovery.PathExists(discoveredTestAppPath)
            ? discoveredTestAppPath
            : string.IsNullOrWhiteSpace(savedTestAppPath) || !TestAppDiscovery.PathExists(savedTestAppPath)
                ? _testAppLauncher.ExecutablePath
                : savedTestAppPath;
        TestAppPath = resolvedTestAppPath;
        _captureTime = Math.Clamp(_settings.CaptureTime, 0, CaptureTimeOptions.Length - 1);
        _fpsLimitIndex = Math.Clamp(_settings.FpsLimitIndex, 0, FpsLimitOptions.Length - 1);
        _vSyncEnabled = _settings.VSyncEnabled;
        _inputLagClicks = Math.Max(10, _settings.InputLagClicks);
        _inputLagTimeBetweenSeconds = Math.Max(0.1, _settings.InputLagTimeBetweenSeconds);
        _movingAverageSize = _settings.MovingAverageSize;
        _flickerCulling = _settings.FlickerCulling;

        CoreBoardCommands.Add(new BoardCommandButton { Label = "停止", Command = BoardCommands.Stop() });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "查询板卡", Command = BoardCommands.QueryBoard() });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "刷新电压", Command = BoardCommands.UpdateVoltage() });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "握手测试", Command = BoardCommands.TriggerTestHandshake() });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "开启 OSD", Command = BoardCommands.OpenOsd() });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "1 号模式", Command = BoardCommands.SetMode(1) });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "VSync 开", Command = BoardCommands.SetVSync(true) });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "VSync 关", Command = BoardCommands.SetVSync(false) });
        CoreBoardCommands.Add(new BoardCommandButton { Label = "标准 Gamma", Command = BoardCommands.SetExtendedGamma(false) });

        RefreshPorts();
        RefreshDisplays();
        RefreshImportedFiles();
        BuildHeatmap(Array.Empty<ProcessData.processedResult>());
        BuildWaveform(Array.Empty<ProcessData.rawResultData>());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<string> Ports { get; } = new();
    public ObservableCollection<DisplayInfo> Displays { get; } = new();
    public ObservableCollection<string> ImportedFiles { get; } = new();
    public ObservableCollection<ProcessedResultRow> ProcessedRows { get; } = new();
    public ObservableCollection<HeatmapCell> HeatmapCells { get; } = new();
    public ObservableCollection<HeatmapAxisLabel> HeatmapColumns { get; } = new();
    public ObservableCollection<HeatmapAxisLabel> HeatmapRows { get; } = new();
    public ObservableCollection<RawWaveformPoint> RawWaveformPoints { get; } = new();
    public ObservableCollection<Point> WaveformPlotPoints { get; } = new();
    public ObservableCollection<BoardCommandButton> CoreBoardCommands { get; } = new();
    public ObservableCollection<string> BoardMessages { get; } = new();
    public ObservableCollection<string> WaveformTransitions { get; } = new();
    public ObservableCollection<string> CaptureTimeChoices { get; } = new(CaptureTimeOptions);
    public ObservableCollection<string> FpsLimitChoices { get; } = new(FpsLimitOptions);

    public string HeatmapLegend => "绿色更快，红色更慢；显示 Complete Response Time";

    public string SelectedPort
    {
        get => _selectedPort;
        set
        {
            if (SetField(ref _selectedPort, value))
            {
                OnPropertyChanged(nameof(CanConnect));
            }
        }
    }

    public string SelectedDisplayId
    {
        get => _selectedDisplayId;
        set
        {
            if (SetField(ref _selectedDisplayId, value))
            {
                _settings.LastSelectedDisplayId = value;
                _settingsStore.Save(_settings);
                OnPropertyChanged(nameof(SelectedDisplaySummary));
            }
        }
    }

    public string TestAppPath
    {
        get => _testAppPath;
        set
        {
            if (SetField(ref _testAppPath, value))
            {
                if (_testAppLauncher is MacTestAppLauncher mutable)
                    mutable.ExecutablePath = value;

                _settings.TestAppPath = value;
                _settingsStore.Save(_settings);

                OnPropertyChanged(nameof(CanLaunchTestApp));
                OnPropertyChanged(nameof(CanRunPrimaryWorkflow));
                OnPropertyChanged(nameof(CanRunHandshake));
                OnPropertyChanged(nameof(CanShowLaunchTestProgram));
                OnPropertyChanged(nameof(TestAppAvailability));
                OnPropertyChanged(nameof(DashboardPrimaryAction));
                OnPropertyChanged(nameof(QuickStatus));
            }
        }
    }

    public string ImportFolder
    {
        get => _importFolder;
        private set
        {
            if (SetField(ref _importFolder, value))
            {
                OnPropertyChanged(nameof(CanOpenImportFolder));
            }
        }
    }

    public string SelectedImportedFile
    {
        get => _selectedImportedFile;
        set => SetField(ref _selectedImportedFile, value);
    }

    public string SelectedWaveformTransition
    {
        get => _selectedWaveformTransition;
        set
        {
            if (SetField(ref _selectedWaveformTransition, value))
            {
                var match = _allRawResults.FirstOrDefault(r => $"{r.StartingRGB} → {r.EndRGB}" == value);
                if (match is not null) RebuildWaveformPoints(match);
            }
        }
    }

    public string LastSavedCsvPath
    {
        get => _lastSavedCsvPath;
        private set
        {
            if (SetField(ref _lastSavedCsvPath, value))
                OnPropertyChanged(nameof(HasLastSavedCsv));
        }
    }

    public bool HasLastSavedCsv => !string.IsNullOrWhiteSpace(_lastSavedCsvPath) && File.Exists(_lastSavedCsvPath);

    public string ImportSummary
    {
        get => _importSummary;
        private set => SetField(ref _importSummary, value);
    }

    public string LatestBoardMessage
    {
        get => _latestBoardMessage;
        private set => SetField(ref _latestBoardMessage, value);
    }

    public string ManualCommand
    {
        get => _manualCommand;
        set => SetField(ref _manualCommand, value);
    }

    public int RunCount
    {
        get => _runCount;
        set => SetField(ref _runCount, Math.Max(1, value));
    }

    public int CaptureTime
    {
        get => _captureTime;
        set
        {
            if (SetField(ref _captureTime, Math.Clamp(value, 0, CaptureTimeOptions.Length - 1)))
            {
                OnPropertyChanged(nameof(CaptureTimeLabel));
                OnPropertyChanged(nameof(ProgramSettingsSummary));
            }
        }
    }

    public string CaptureTimeLabel => CaptureTimeOptions[Math.Clamp(CaptureTime, 0, CaptureTimeOptions.Length - 1)];

    private static int NormalizeCaptureTimeIndex(int value) =>
        Math.Clamp(value, 0, CaptureTimeOptions.Length - 1);

    public int FpsLimitIndex
    {
        get => _fpsLimitIndex;
        set
        {
            if (SetField(ref _fpsLimitIndex, Math.Clamp(value, 0, FpsLimitOptions.Length - 1)))
            {
                OnPropertyChanged(nameof(FpsLimitLabel));
                OnPropertyChanged(nameof(ProgramSettingsSummary));
            }
        }
    }

    public string FpsLimitLabel => FpsLimitOptions[Math.Clamp(FpsLimitIndex, 0, FpsLimitOptions.Length - 1)];

    public bool VSyncEnabled
    {
        get => _vSyncEnabled;
        set
        {
            if (SetField(ref _vSyncEnabled, value))
            {
                OnPropertyChanged(nameof(ProgramSettingsSummary));
            }
        }
    }

    public int InputLagClicks
    {
        get => _inputLagClicks;
        set
        {
            if (SetField(ref _inputLagClicks, Math.Max(10, value)))
            {
                _settings.InputLagClicks = _inputLagClicks;
                _settingsStore.Save(_settings);
            }
        }
    }

    public double InputLagTimeBetweenSeconds
    {
        get => _inputLagTimeBetweenSeconds;
        set
        {
            var normalized = Math.Max(0.1, Math.Round(value, 1));
            if (SetField(ref _inputLagTimeBetweenSeconds, normalized))
            {
                _settings.InputLagTimeBetweenSeconds = _inputLagTimeBetweenSeconds;
                _settingsStore.Save(_settings);
            }
        }
    }

    public int InputLagBoardClickCount => Math.Max(10, (InputLagClicks / 10) * 10);

    public string InputLagSettingsSummary => $"点击次数: {InputLagBoardClickCount} | 间隔: {InputLagTimeBetweenSeconds:0.0}s";

    public int MovingAverageSize
    {
        get => _movingAverageSize;
        set
        {
            if (SetField(ref _movingAverageSize, Math.Max(1, value)))
            {
                ProcessingContext.Options.MovingAverageSize = _movingAverageSize;
                _settings.MovingAverageSize = _movingAverageSize;
                _settingsStore.Save(_settings);
            }
        }
    }

    public bool FlickerCulling
    {
        get => _flickerCulling;
        set
        {
            if (SetField(ref _flickerCulling, value))
            {
                ProcessingContext.Options.FlickerCulling = _flickerCulling;
                _settings.FlickerCulling = _flickerCulling;
                _settingsStore.Save(_settings);
            }
        }
    }

    public string WorkflowState
    {
        get => _workflowState;
        private set => SetField(ref _workflowState, value);
    }

    public string InputLagState
    {
        get => _inputLagState;
        private set => SetField(ref _inputLagState, value);
    }

    public string InputLagResult
    {
        get => _inputLagResult;
        private set
        {
            if (SetField(ref _inputLagResult, value))
            {
                OnPropertyChanged(nameof(HasInputLagResult));
            }
        }
    }

    public string Status
    {
        get => _status;
        private set => SetField(ref _status, value);
    }

    public string ResultsFolder
    {
        get => _resultsFolder;
        private set
        {
            if (SetField(ref _resultsFolder, value))
            {
                OnPropertyChanged(nameof(CanOpenResultsFolder));
            }
        }
    }

    public bool CanConnect => !_boardService.IsConnected && !string.IsNullOrWhiteSpace(SelectedPort);
    public bool CanDisconnect => _boardService.IsConnected;
    public bool CanOpenResultsFolder => !string.IsNullOrWhiteSpace(ResultsFolder) && Directory.Exists(ResultsFolder);
    public bool CanOpenImportFolder => !string.IsNullOrWhiteSpace(ImportFolder) && Directory.Exists(ImportFolder);
    public bool CanLaunchTestApp => TestAppDiscovery.PathExists(TestAppPath);
    public bool CanSendBoardCommand => _boardService.IsConnected;

    public string ConnectButtonBackground => CanConnect ? "#69B44C" : "#D9DEE3";
    public string ConnectButtonForeground => CanConnect ? "#FFFFFF" : "#888888";
    public string DisconnectButtonBackground => CanDisconnect ? "#D94040" : "#D9DEE3";
    public string DisconnectButtonForeground => CanDisconnect ? "#FFFFFF" : "#888888";
    public string DeviceStatusBorderColor => CanDisconnect ? "#69B44C" : "#C7CED6";
    public string DeviceStatusHeaderColor => CanDisconnect ? "#4A8C38" : "#6B7583";

    public string SelectedDisplaySummary
    {
        get
        {
            var display = Displays.FirstOrDefault(x => x.Id == SelectedDisplayId);
            if (display is null)
            {
                return "未选择显示器";
            }

            var refreshText = display.RefreshRate > 0 ? $" · {display.RefreshRate}Hz" : string.Empty;
            return $"{display.Name} · {display.Resolution}{refreshText} · {display.Connection}";
        }
    }

    public string TestAppAvailability
    {
        get
        {
            if (TestAppDiscovery.PathExists(TestAppPath))
            {
                var displayPath = TestAppPath;
                return $"测试程序已找到：{displayPath}";
            }

            return "未找到 macOS 测试程序。当前 launcher 已支持查找 MacNoEditor / Binaries/Mac 产物，但你还需要先在 UE4 中打出 macOS 构建。";
        }
    }

    public string WaveformSummary => RawWaveformPoints.Count == 0 ? "当前没有 RAW 波形预览" : $"RAW 预览点数: {RawWaveformPoints.Count}";
    public string BoardSummary => $"固件: {_boardStatus.FirmwareVersion} | 序列号: {_boardStatus.UniqueId} | USB 电压: {_boardStatus.UsbVoltage} | 就绪: {(_boardStatus.ReadyToTest ? "是" : "否")} | 握手: {(_boardStatus.HandshakeSeen ? "已收到" : "未收到")} | 已开始: {(_boardStatus.TestStarted ? "是" : "否")} | 结果消息: {_boardStatus.ResultMessages} | Gamma 消息: {_boardStatus.GammaMessages}";
    public string BoardLastError => string.IsNullOrWhiteSpace(_boardStatus.LastError) ? "无" : _boardStatus.LastError;
    public string DeviceStatusTitle => CanDisconnect ? "已连接" : "等待连接";
    public string DashboardPrimaryAction => CanLaunchTestApp ? "开始响应时间测试" : "缺少 macOS 测试程序";
    public string QuickStatus => !CanDisconnect
        ? "请先连接设备并检查串口状态。"
        : CanLaunchTestApp
            ? "设备已连接，可以开始测试。"
            : "设备已连接，但缺少 macOS 测试程序，主测试暂时无法完整运行。";
    public string ResultsSummary => ProcessedRows.Count == 0 ? "暂无解析结果" : $"已载入 {ProcessedRows.Count} 条结果";
    public string DiagnosticsSummary => BoardMessages.Count == 0 ? "暂无设备日志" : $"最近设备日志 {BoardMessages.Count} 条";
    public string AppVersionSummary => $"OSRTT macOS v{System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.0"}";
    public string FirmwareSummary => $"Firmware: {_boardStatus.FirmwareVersion}";
    public string SerialSummary => $"Board Serial: {_boardStatus.UniqueId}";
    public string HelpSummary => "Use the Overview tab for testing, Results for analysis, and Diagnostics for device commands/logs.";
    public string ProgramSettingsSummary => $"Runs: {RunCount} | Capture: {CaptureTimeLabel} | FPS: {FpsLimitLabel} | VSync: {(VSyncEnabled ? "On" : "Off")}";
    public string HeaderHeatmapsLabel => "Heatmaps & Graphs";
    public string HeaderSettingsLabel => "Test Settings";
    public string HeaderProgramLabel => "Program Settings";
    public string HeaderBrightnessLabel => "Calibrate Brightness";
    public string HeaderDebugLabel => "Debugging Tools";
    public string QuickActionResultsLabel => "Heatmaps & Graphs";
    public string QuickActionFolderLabel => "Results Folder";
    public string QuickActionImportLabel => "Import Results";
    public string QuickActionLiveLabel => "Live View Mode";
    public string OverviewSecondaryHint => "Advanced analysis and diagnostics are available in the Results and Diagnostics tabs.";
    public string InputLagHint => "系统延迟流程不依赖 UE4 mac 测试程序，但需要继续按板卡协议补齐参数交互。";
    public string AboutSummary => "Open Source Response Time Tool for macOS, ported from the original Windows launcher structure.";
    public string ProgramLinksSummary => "Use local packaging scripts for app/zip/dmg generation under OSRTT Mac/scripts/.";
    public bool HasInputLagResult => !string.IsNullOrWhiteSpace(InputLagResult);
    public bool HasProcessedRows => ProcessedRows.Count > 0;
    public bool HasBoardMessages => BoardMessages.Count > 0;
    public bool HasImportedFiles => ImportedFiles.Count > 0;
    public bool HasHeatmapCells => HeatmapCells.Count > 0;
    public bool HasRawWaveform => RawWaveformPoints.Count > 0;
    public bool HasResultsFolder => CanOpenResultsFolder;
    public bool CanStartMainTest => CanSendBoardCommand && CanLaunchTestApp;
    public bool CanStartInputLag => CanSendBoardCommand;
    public bool CanOpenResultsTab => HasProcessedRows || HasHeatmapCells || HasRawWaveform || HasImportedFiles;
    public bool CanOpenDiagnosticsTab => true;
    public bool CanLaunchGraphs => CanOpenResultsTab;
    public bool CanImportResults => true;
    public bool CanOpenResultsDirectory => CanOpenResultsFolder;
    public bool CanRunPrimaryWorkflow => CanSendBoardCommand && CanLaunchTestApp;
    public bool CanRunHandshake => CanSendBoardCommand && CanLaunchTestApp;
    public bool CanApplySettings => CanSendBoardCommand;
    public bool CanShowDiagnostics => true;
    public bool CanShowResults => true;
    public bool CanShowDashboard => true;
    public bool CanRefreshMonitor => true;
    public bool CanChooseMonitor => Displays.Count > 0;
    public bool CanChoosePort => Ports.Count > 0;
    public bool CanUseImportSource => CanOpenResultsFolder;
    public bool CanParseImportedFile => !string.IsNullOrWhiteSpace(SelectedImportedFile);
    public bool CanOpenSelectedImported => !string.IsNullOrWhiteSpace(SelectedImportedFile);
    public bool CanExportSample => CanOpenResultsFolder;
    public bool CanShowWaveform => HasRawWaveform;
    public bool CanShowHeatmap => HasHeatmapCells;
    public bool CanShowProcessedTable => HasProcessedRows;
    public bool CanShowMessageLog => HasBoardMessages;
    public bool CanShowLatestBoardMessage => !string.IsNullOrWhiteSpace(LatestBoardMessage);
    public bool CanShowBoardError => !string.IsNullOrWhiteSpace(BoardLastError) && BoardLastError != "无";
    public bool CanShowBoardSummary => true;
    public bool CanShowWorkflowState => true;
    public bool CanShowQuickActions => true;
    public bool CanShowMonitorPanel => true;
    public bool CanShowDevicePanel => true;
    public bool CanShowMainControls => true;
    public bool CanShowSecondaryActions => true;
    public bool CanShowImportSummary => true;
    public bool CanShowResultsSummary => true;
    public bool CanShowDiagnosticsSummary => true;
    public bool CanShowWaveformSummary => true;
    public bool CanShowHeatmapLegend => true;
    public bool CanShowTestAppInfo => true;
    public bool CanShowWorkflowControls => true;
    public bool CanShowCommandPanel => true;
    public bool CanShowTabs => true;
    public bool CanShowFooterHint => true;
    public bool CanShowLaunchTestProgram => CanLaunchTestApp;
    public bool CanShowResultsActions => true;
    public bool CanShowImportActions => true;
    public bool CanShowGraphActions => true;
    public bool CanShowLatencyActions => true;
    public bool CanShowMenuLikeHeader => true;
    public bool CanShowAppHeader => true;
    public bool CanShowStatusLine => true;
    public bool CanShowRightColumn => true;
    public bool CanShowLeftColumn => true;
    public bool CanShowOverviewTab => true;
    public bool CanShowResultsTab => true;
    public bool CanShowDiagnosticsTabHeader => true;
    public bool CanShowResultsTabHeader => true;
    public bool CanShowOverviewTabHeader => true;
    public bool CanShowMainDashboard => true;
    public bool CanShowPrimaryButton => CanSendBoardCommand;
    public bool CanShowInputLagButton => CanSendBoardCommand;
    public bool CanShowResultsFolderButton => CanOpenResultsFolder;
    public bool CanShowImportButton => true;
    public bool CanShowHeatmapsButton => CanOpenResultsTab;
    public bool CanShowQuickMonitorActions => true;
    public bool CanShowBoardControls => true;
    public bool CanShowLogPanel => true;
    public bool CanShowResultsPanel => true;
    public bool CanShowImportPanel => true;
    public bool CanShowHeatmapPanel => true;
    public bool CanShowWaveformPanel => true;
    public bool CanShowProcessedPanel => true;
    public bool CanShowTestProgramButton => CanLaunchTestApp;
    public bool CanShowCreateResultsButton => true;
    public bool CanShowOpenImportButton => CanOpenImportFolder;
    public bool CanShowParseButton => CanParseImportedFile;
    public bool CanShowOpenImportedButton => CanOpenSelectedImported;
    public bool CanShowExportButton => CanExportSample;
    public bool CanShowConnectButton => CanConnect;
    public bool CanShowDisconnectButton => CanDisconnect;
    public bool CanShowRefreshPortsButton => true;
    public bool NoPorts => Ports.Count == 0;

    public void NavigateToResults()
    {
        if (!string.IsNullOrWhiteSpace(ResultsFolder) && Directory.Exists(ResultsFolder))
        {
            _platformShell.OpenPath(ResultsFolder);
        }
    }

    public void RefreshPorts()
    {
        Ports.Clear();
        foreach (var port in _boardService.GetAvailablePorts())
        {
            Ports.Add(port);
        }

        if (Ports.Count > 0)
        {
            SelectedPort = Ports[0];
            Status = $"发现 {Ports.Count} 个串口";
        }
        else
        {
            SelectedPort = string.Empty;
            Status = "未发现串口设备";
        }

        OnPropertyChanged(nameof(CanConnect));
        OnPropertyChanged(nameof(CanDisconnect));
        OnPropertyChanged(nameof(CanSendBoardCommand));
        OnPropertyChanged(nameof(NoPorts));
        NotifyConnectionVisuals();
    }

    private void NotifyConnectionVisuals()
    {
        OnPropertyChanged(nameof(ConnectButtonBackground));
        OnPropertyChanged(nameof(ConnectButtonForeground));
        OnPropertyChanged(nameof(DisconnectButtonBackground));
        OnPropertyChanged(nameof(DisconnectButtonForeground));
        OnPropertyChanged(nameof(DeviceStatusBorderColor));
        OnPropertyChanged(nameof(DeviceStatusHeaderColor));
        OnPropertyChanged(nameof(DeviceStatusTitle));
        OnPropertyChanged(nameof(QuickStatus));
        OnPropertyChanged(nameof(CanStartMainTest));
        OnPropertyChanged(nameof(CanStartInputLag));
        OnPropertyChanged(nameof(CanRunPrimaryWorkflow));
        OnPropertyChanged(nameof(CanRunHandshake));
        OnPropertyChanged(nameof(CanApplySettings));
        OnPropertyChanged(nameof(CanShowPrimaryButton));
        OnPropertyChanged(nameof(CanShowInputLagButton));
        OnPropertyChanged(nameof(DashboardPrimaryAction));
        OnPropertyChanged(nameof(QuickStatus));
    }

    public void RefreshDisplays()
    {
        Displays.Clear();
        foreach (var display in _displayService.GetDisplays())
        {
            Displays.Add(display);
        }

        var selected = Displays.FirstOrDefault(x => x.Id == _settings.LastSelectedDisplayId) ?? Displays.FirstOrDefault();
        SelectedDisplayId = selected?.Id ?? string.Empty;
        OnPropertyChanged(nameof(SelectedDisplaySummary));
    }

    public void RefreshImportedFiles()
    {
        ImportedFiles.Clear();
        foreach (var file in _resultsImportExportService.ListCsvFiles(ImportFolder))
        {
            ImportedFiles.Add(file);
        }

        SelectedImportedFile = ImportedFiles.FirstOrDefault() ?? string.Empty;
        ImportSummary = ImportedFiles.Count == 0 ? "当前目录没有可解析的 CSV 文件" : "请选择一个 CSV 文件进行解析";
    }

    public void ParseSelectedImportedFile()
    {
        if (string.IsNullOrWhiteSpace(SelectedImportedFile) || !File.Exists(SelectedImportedFile))
        {
            ImportSummary = "没有选中的导入文件";
            return;
        }

        try
        {
            _lastImportedSummary = _resultsCsvParser.Parse(SelectedImportedFile);
            var run = _lastImportedSummary.RunSettings?.RunName ?? "N/A";
            ImportSummary = $"类型: {_lastImportedSummary.FileType} | Raw: {_lastImportedSummary.RawResultCount} | Full: {_lastImportedSummary.ProcessedResultCount} | Gamma: {_lastImportedSummary.GammaRowCount} | Latency: {_lastImportedSummary.TestLatencyCount} | Run: {run}";

            var processedResults = _lastImportedSummary.ProcessedResults;
            if (processedResults.Count == 0 && _lastImportedSummary.RawResults.Count > 0)
            {
                processedResults = ProcessData.ProcessAll(
                    _lastImportedSummary.RawResults,
                    Array.Empty<ProcessData.gammaResult>(),
                    _lastImportedSummary.RunSettings,
                    _lastImportedSummary.GammaRawRows);
                ImportSummary += $" | 已自动处理 {processedResults.Count} 条 transitions";
            }

            BuildProcessedRows(processedResults);
            BuildHeatmap(processedResults);
            BuildWaveform(_lastImportedSummary.RawResults);
            OnPropertyChanged(nameof(WaveformSummary));
            Status = $"已解析 {Path.GetFileName(SelectedImportedFile)}";
        }
        catch (Exception ex)
        {
            _lastImportedSummary = null;
            BuildProcessedRows(Array.Empty<ProcessData.processedResult>());
            BuildHeatmap(Array.Empty<ProcessData.processedResult>());
            BuildWaveform(Array.Empty<ProcessData.rawResultData>());
            OnPropertyChanged(nameof(WaveformSummary));
            ImportSummary = $"解析失败: {ex.Message}";
            Status = "导入解析失败";
        }
    }

    public void ParseAllRawFiles()
    {
        if (string.IsNullOrWhiteSpace(ImportFolder) || !Directory.Exists(ImportFolder))
        {
            ImportSummary = "请先设置导入目录";
            return;
        }

        var rawFiles = _resultsImportExportService.ListCsvFiles(ImportFolder)
            .Where(f => Path.GetFileName(f).Contains("RAW-OSRTT", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (rawFiles.Count == 0)
        {
            ImportSummary = "导入目录中没有 RAW-OSRTT 文件";
            return;
        }

        var allRaw = new List<ProcessData.rawResultData>();
        var allGamma = new List<int[]>();
        ProcessData.runSettings? runSettings = null;

        foreach (var file in rawFiles)
        {
            try
            {
                var summary = _resultsCsvParser.Parse(file);
                allRaw.AddRange(summary.RawResults);
                if (summary.GammaRawRows.Count > 0) allGamma = summary.GammaRawRows.ToList();
                runSettings ??= summary.RunSettings;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ParseAllRawFiles error parsing {file}: {ex.Message}");
            }
        }

        if (allRaw.Count == 0)
        {
            ImportSummary = $"在 {rawFiles.Count} 个文件中未找到 RAW 数据";
            return;
        }

        var processed = ProcessData.ProcessAll(allRaw, Array.Empty<ProcessData.gammaResult>(), runSettings, allGamma);
        BuildProcessedRows(processed);
        BuildHeatmap(processed);
        BuildWaveform(allRaw);
        OnPropertyChanged(nameof(WaveformSummary));
        ImportSummary = $"已合并 {rawFiles.Count} 个 RAW 文件：{allRaw.Count} 条原始数据，{processed.Count} 条 transitions";
        Status = $"已批量处理 {rawFiles.Count} 个 RAW 文件";
    }

    public void RevealLastSavedCsv()
    {
        if (HasLastSavedCsv)
            _platformShell.OpenPath(Path.GetDirectoryName(_lastSavedCsvPath)!);
    }

    public void ConnectSelectedPort()
    {
        if (string.IsNullOrWhiteSpace(SelectedPort))
        {
            Status = "请选择串口";
            return;
        }

        ResetActiveTestWorkflow();
        _inputLagWorkflowActive = false;
        InputLagState = "未开始";
        ResetBoardStatus();

        try
        {
            _boardService.Connect(SelectedPort);
            Status = $"已连接并验证 OSRTT 设备: {SelectedPort}";
        }
        catch (Exception ex)
        {
            Status = $"连接失败: {ex.Message}";
        }

        OnPropertyChanged(nameof(CanConnect));
        OnPropertyChanged(nameof(CanDisconnect));
        OnPropertyChanged(nameof(CanSendBoardCommand));
        NotifyConnectionVisuals();
        OnPropertyChanged(nameof(BoardSummary));
        OnPropertyChanged(nameof(BoardLastError));
    }

    public void DisconnectPort()
    {
        _boardService.Disconnect();
        ResetActiveTestWorkflow();
        ResetInputLagState();
        WorkflowState = "空闲";
        ResetBoardStatus();
        Status = "设备已断开";
        OnPropertyChanged(nameof(CanConnect));
        OnPropertyChanged(nameof(CanDisconnect));
        OnPropertyChanged(nameof(CanSendBoardCommand));
        NotifyConnectionVisuals();
        OnPropertyChanged(nameof(BoardSummary));
        OnPropertyChanged(nameof(BoardLastError));
    }

    public void SendBoardCommand(string command)
    {
        if (!_boardService.IsConnected)
        {
            Status = "请先连接设备";
            return;
        }

        try
        {
            _boardService.Send(command);
            Status = $"已发送命令: {command}";
        }
        catch (Exception ex)
        {
            Status = $"发送命令失败: {ex.Message}";
        }
    }

    public void SendManualBoardCommand()
    {
        if (string.IsNullOrWhiteSpace(ManualCommand))
        {
            Status = "请输入串口命令";
            return;
        }

        SendBoardCommand(ManualCommand.Trim());
    }

    public void ApplyWorkflowSettings()
    {
        var captureTime = NormalizeCaptureTimeIndex(CaptureTime);
        CaptureTime = captureTime;
        _settings.CaptureTime = captureTime;
        _settings.FpsLimitIndex = FpsLimitIndex;
        _settings.VSyncEnabled = VSyncEnabled;
        _settingsStore.Save(_settings);

        SendBoardCommand(BoardCommands.SetRuns(Math.Max(0, RunCount - 1)));
        SendBoardCommand(BoardCommands.SetLatencyCapture(captureTime));
        SendBoardCommand(BoardCommands.SetCaptureTime(captureTime));
        SendBoardCommand(BoardCommands.SetLatencyPreset(GetBoardLatencyPresetKey()));
        SendBoardCommand(BoardCommands.SetVSync(VSyncEnabled));
        SendBoardCommand(BoardCommands.SetExtendedGamma(true));
        WorkflowState = "设置已下发";
        Status = "已下发测试流程设置";
    }

    public void StartTestWorkflow()
    {
        if (!_boardService.IsConnected)
        {
            Status = "请先连接设备";
            return;
        }

        EnsureResultsFolder(forceNew: true);
        ApplyWorkflowSettings();
        Process? launchedProcess = null;
        if (TestAppDiscovery.PathExists(TestAppPath))
        {
            launchedProcess = LaunchTestApp();
        }
        StartActiveTestWorkflowContext();
        StartTestAppFocusLoop();
        if (launchedProcess is not null)
        {
            WatchTestAppExit(launchedProcess);
        }
        StartHandshakeRetryLoop();
        WorkflowState = "等待测试程序启动并进入板卡握手";
        Status = "测试程序已启动，正在等待板卡进入测试模式";
        ImportFolder = ResultsFolder;
        _settings.LastImportedFolder = ResultsFolder;
        _settingsStore.Save(_settings);
        RefreshImportedFiles();
    }

    public void CreateResultsFolder()
    {
        EnsureResultsFolder(forceNew: true);
        Status = "已创建结果目录";
    }

    private void EnsureResultsFolder(bool forceNew = false)
    {
        if (!forceNew && CanOpenResultsFolder)
        {
            return;
        }

        var display = Displays.FirstOrDefault(x => x.Id == SelectedDisplayId);
        var refreshRate = GetSafeRefreshRate(display?.RefreshRate ?? 0);
        var folder = _resultsStore.CreateRunFolder(
            display?.Name ?? "macOS-Display",
            refreshRate,
            display?.Connection ?? "Unknown",
            "RT");

        ResultsFolder = folder;
        _settings.LastResultsFolder = folder;
        _settingsStore.Save(_settings);
    }

    private ProcessData.runSettings CreateRunSettings()
    {
        var display = Displays.FirstOrDefault(x => x.Id == SelectedDisplayId);
        var refreshRate = GetSafeRefreshRate(display?.RefreshRate ?? 0);
        var fpsLimit = GetSelectedFpsLimit();

        return new ProcessData.runSettings
        {
            RunName = string.IsNullOrWhiteSpace(ResultsFolder) ? "OSRTT-macOS" : Path.GetFileName(ResultsFolder),
            DateAndTime = DateTime.Now.ToString(),
            MonitorName = display?.Name ?? "macOS Display",
            EDIDProductcode = display?.Id ?? string.Empty,
            RefreshRate = refreshRate,
            Resolution = display?.Resolution ?? string.Empty,
            FPSLimit = fpsLimit,
            Vsync = VSyncEnabled,
            OverdriveMode = string.Empty,
            Mode = DefaultBoardMode,
            rtMethod = new ProcessData.rtMethods
            {
                Name = "RGB 10 Tolerance",
                Tolerance = 10,
                gammaCorrected = true,
                percentage = false
            },
            osMethod = new ProcessData.osMethods
            {
                Name = "RGB Values",
                gammaCorrected = true,
                endPercent = false,
                rangePercent = false
            },
            ExtraInfo = "Captured by OSRTT Mac",
            MovingAverageSize = MovingAverageSize,
            AddedDelay = false
        };
    }

    private static int GetSafeRefreshRate(int refreshRate)
    {
        return refreshRate > 0 ? refreshRate : 60;
    }

    private static string? GetFolderInsideRoot(string? folder, string root)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return null;
        }

        var fullFolder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return fullFolder.StartsWith(fullRoot, StringComparison.Ordinal) ? folder : null;
    }

    private int GetSelectedFpsLimit()
    {
        var preset = BoardLatencyPresets[Math.Clamp(FpsLimitIndex, 0, BoardLatencyPresets.Length - 1)];
        return preset.Fps;
    }

    public void OpenResultsFolder()
    {
        if (CanOpenResultsFolder)
        {
            _platformShell.OpenPath(ResultsFolder);
        }
    }

    public void OpenImportFolder()
    {
        if (CanOpenImportFolder)
        {
            _platformShell.OpenPath(ImportFolder);
        }
    }

    public void UseResultsFolderAsImportSource()
    {
        if (!CanOpenResultsFolder)
        {
            Status = "当前没有可用结果目录";
            return;
        }

        ImportFolder = ResultsFolder;
        _settings.LastImportedFolder = ResultsFolder;
        _settingsStore.Save(_settings);
        RefreshImportedFiles();
        Status = "已切换导入目录";
    }

    public void StartInputLagWorkflow()
    {
        if (!_boardService.IsConnected)
        {
            Status = "请先连接设备";
            return;
        }

        EnsureResultsFolder();
        _activeResultsFolder = ResultsFolder;
        _inputLagShotCount = 0;
        _inputLagWorkflowActive = true;
        _inputLagAwaitingStartCommand = true;
        var captureTime = NormalizeCaptureTimeIndex(CaptureTime);
        CaptureTime = captureTime;
        SendBoardCommand(BoardCommands.SetLatencyCapture(captureTime));
        SendBoardCommand(BoardCommands.SetCaptureTime(captureTime));
        InputLagState = "等待板卡确认采样时长…";
        InputLagResult = string.Empty;
        Status = "已发送 Input Lag 采样时长设置";
    }

    private void TryAutoSaveFullCsv(string rawFilePath)
    {
        try
        {
            var summary = _resultsCsvParser.Parse(rawFilePath);
            if (summary.RawResults.Count == 0) return;

            var processed = ProcessData.ProcessAll(
                summary.RawResults,
                Array.Empty<ProcessData.gammaResult>(),
                summary.RunSettings,
                summary.GammaRawRows);

            if (processed.Count == 0) return;

            var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var fileName = $"{timestamp}-FULL-OSRTT.csv";
            var targetFolder = string.IsNullOrWhiteSpace(_activeResultsFolder) ? ResultsFolder : _activeResultsFolder;
            var savedPath = _resultsImportExportService.ExportProcessedResults(targetFolder, fileName, processed, summary.RunSettings);
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                LastSavedCsvPath = savedPath;
                _lastAutoSavedRawFilePath = rawFilePath;
                _activeRawFilePath = rawFilePath;

                WorkflowState = $"已自动保存 FULL CSV ({processed.Count} 条)";
                RefreshImportedFiles();
                SelectedImportedFile = savedPath;
                ParseSelectedImportedFile();
                Status = $"已自动保存并载入 {Path.GetFileName(savedPath)}";
            });
        }
        catch (Exception ex)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                WorkflowState = "FULL CSV 自动导出失败";
                Status = $"自动导出 FULL CSV 失败: {ex.Message}";
            });
        }
    }

    private string SaveRunRawCsv(int runIndex)
    {
        List<ProcessData.rawResultData> runRows;
        List<int[]> gammaRows;
        List<int[]> testLatencyRows;
        ProcessData.runSettings? runSettings;

        lock (_responseWorkflowLock)
        {
            EnsureResponseRunBucket(runIndex);
            runRows = _responseRunResults[runIndex].ToList();
            gammaRows = _responseGammaRows.Select(row => row.ToArray()).ToList();
            testLatencyRows = _responseTestLatencyRows.Select(row => row.ToArray()).ToList();
            runSettings = _activeRunSettings ?? CreateRunSettings();
        }

        var folder = string.IsNullOrWhiteSpace(_activeResultsFolder) ? ResultsFolder : _activeResultsFolder;
        Directory.CreateDirectory(folder);

        var filePath = GetNextNumberedCsvPath(folder, "RAW-OSRTT");
        var csv = new StringBuilder();
        const string separator = ",";

        foreach (var row in testLatencyRows)
        {
            csv.AppendLine(string.Join(separator, row));
        }

        foreach (var row in gammaRows)
        {
            csv.AppendLine(string.Join(separator, row));
        }

        foreach (var row in runRows)
        {
            var samples = row.Samples ?? new List<int>();
            csv.AppendLine(string.Join(separator,
                row.StartingRGB,
                row.EndRGB,
                row.TimeTaken,
                row.SampleCount,
                string.Join(separator, samples)));
        }

        if (runSettings is not null)
        {
            csv.AppendLine(JsonSerializer.Serialize(runSettings));
        }

        File.WriteAllText(filePath, csv.ToString());
        return filePath;
    }

    private bool TryAutoSaveCapturedResults()
    {
        List<ProcessData.rawResultData> rawRows;
        List<int[]> gammaRows;
        ProcessData.runSettings? runSettings;

        lock (_responseWorkflowLock)
        {
            rawRows = _responseRunResults.SelectMany(run => run).ToList();
            gammaRows = _responseGammaRows.Select(row => row.ToArray()).ToList();
            runSettings = _activeRunSettings ?? CreateRunSettings();
        }

        if (rawRows.Count == 0)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                WorkflowState = "未收到 RAW 数据";
                Status = "测试结束，但没有收到可保存的 RAW 数据";
            });
            return false;
        }

        // If gamma rows are empty, extract them from raw data (rows where StartingRGB == EndRGB)
        if (gammaRows.Count == 0)
        {
            var extractedGamma = rawRows
                .Where(r => r.StartingRGB == r.EndRGB && r.StartingRGB >= 0 && r.StartingRGB <= 255)
                .Select(r =>
                {
                    // Build full format: [StartingRGB, EndRGB, TimeTaken, SampleCount, samples...]
                    var row = new List<int> { r.StartingRGB, r.EndRGB, r.TimeTaken, r.SampleCount };
                    row.AddRange(r.Samples);
                    return row.ToArray();
                })
                .ToList();
            if (extractedGamma.Count > 0)
            {
                gammaRows = extractedGamma;
                Debug.WriteLine($"Extracted {gammaRows.Count} gamma rows from RAW data");
            }
        }

        try
        {
            Debug.WriteLine($"Processing {rawRows.Count} raw rows, {gammaRows.Count} gamma rows");
            var processed = ProcessData.ProcessAll(rawRows, Array.Empty<ProcessData.gammaResult>(), runSettings, gammaRows);
            Debug.WriteLine($"ProcessAll returned {processed.Count} results");
            if (processed.Count == 0)
            {
                Debug.WriteLine($"ProcessAll error: {ProcessData.LastProcessingError}");
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    WorkflowState = "RAW 已保存，FULL CSV 处理为空";
                    Status = $"RAW 数据已保存，但处理结果为空: {ProcessData.LastProcessingError}";
                });
                return false;
            }

            var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var targetFolder = string.IsNullOrWhiteSpace(_activeResultsFolder) ? ResultsFolder : _activeResultsFolder;
            var savedPath = _resultsImportExportService.ExportProcessedResults(targetFolder, $"{timestamp}-FULL-OSRTT.csv", processed, runSettings);

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                LastSavedCsvPath = savedPath;
                BuildProcessedRows(processed);
                BuildHeatmap(processed);
                BuildWaveform(rawRows);
                OnPropertyChanged(nameof(WaveformSummary));
                RefreshImportedFiles();
                SelectedImportedFile = savedPath;
                ImportSummary = $"已自动处理 {rawRows.Count} 条 RAW 数据，生成 {processed.Count} 条 transitions";
                Status = $"已自动保存并载入 {Path.GetFileName(savedPath)}";
            });
            return true;
        }
        catch (Exception ex)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                WorkflowState = "FULL CSV 自动导出失败";
                Status = $"自动导出 FULL CSV 失败: {ex.Message}";
            });
            return false;
        }
    }

    private static string GetNextNumberedCsvPath(string folder, string suffix)
    {
        var nextNumber = 1;
        foreach (var file in Directory.GetFiles(folder, $"*-{suffix}.csv"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (name.Length >= 3 && int.TryParse(name[..3], out var number) && number >= nextNumber)
            {
                nextNumber = number + 1;
            }
        }

        return Path.Combine(folder, $"{nextNumber:000}-{suffix}.csv");
    }

    public void ExportSampleProcessedResults()
    {
        if (!CanOpenResultsFolder)
        {
            Status = "请先创建结果目录";
            return;
        }

        var sample = new List<ProcessData.processedResult>
        {
            new() { StartingRGB = 0, EndRGB = 255, compTime = 6.1, initTime = 2.2, perTime = 4.4, Overshoot = 3.5, visualResponseRating = 82.1, inputLag = 1.8 },
            new() { StartingRGB = 255, EndRGB = 0, compTime = 5.8, initTime = 2.0, perTime = 4.1, Overshoot = 2.9, visualResponseRating = 84.3, inputLag = 1.7 }
        };

        var path = _resultsImportExportService.ExportProcessedResults(ResultsFolder, "SAMPLE-FULL-OSRTT.csv", sample);
        LastSavedCsvPath = path;
        Status = $"已导出示例结果: {Path.GetFileName(path)}";
        RefreshImportedFiles();
    }

    public void OpenSelectedImportedFile()
    {
        if (!string.IsNullOrWhiteSpace(SelectedImportedFile) && File.Exists(SelectedImportedFile))
        {
            _platformShell.OpenPath(SelectedImportedFile);
        }
    }

    public void SaveTestAppPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        _settings.TestAppPath = path;
        _settingsStore.Save(_settings);
    }

    public Process? LaunchTestApp()
    {
        var display = Displays.FirstOrDefault(x => x.Id == SelectedDisplayId);

        if (!TestAppDiscovery.PathExists(TestAppPath))
        {
            Status = $"未找到 macOS 测试程序可执行文件: {TestAppPath}";
            return null;
        }

        try
        {
            var process = _testAppLauncher.Launch(display, VSyncEnabled);
            _activeTestAppProcess = process;
            WorkflowState = "测试程序已启动";
            Status = $"已启动测试程序: {TestAppPath}";
            return process;
        }
        catch (Exception ex)
        {
            Status = $"启动测试程序失败 ({TestAppPath}): {ex.Message}";
            return null;
        }
    }

    private void WatchTestAppExit(Process process)
    {
        _ = Task.Run(() =>
        {
            try
            {
                process.WaitForExit();
                if (_testWorkflowActive)
                {
                    TrySendBoardCommandFromWorker(BoardCommands.Stop());
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        if (_testWorkflowActive)
                        {
                            WorkflowState = "测试程序已退出，已停止板卡";
                            Status = "测试程序已退出，已发送停止命令 X";
                            ResetActiveTestWorkflow();
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"WatchTestAppExit error: {ex.Message}");
            }
            finally
            {
                if (ReferenceEquals(_activeTestAppProcess, process))
                {
                    _activeTestAppProcess = null;
                }

                process.Dispose();
            }
        });
    }

    private void BuildProcessedRows(IReadOnlyList<ProcessData.processedResult> results)
    {
        ProcessedRows.Clear();
        foreach (var item in results)
        {
            ProcessedRows.Add(new ProcessedResultRow
            {
                Transition = $"{item.StartingRGB} → {item.EndRGB}",
                Complete = item.compTime.ToString("0.0"),
                Initial = item.initTime.ToString("0.0"),
                Perceived = item.perTime.ToString("0.0"),
                Overshoot = item.Overshoot.ToString("0.0"),
                Vrr = item.visualResponseRating.ToString("0.0"),
                InputLag = item.inputLag.ToString("0.0")
            });
        }
    }

    private void BuildHeatmap(IReadOnlyList<ProcessData.processedResult> results)
    {
        HeatmapCells.Clear();
        HeatmapColumns.Clear();
        HeatmapRows.Clear();

        var lookup = results.ToDictionary(x => (x.StartingRGB, x.EndRGB), x => x.compTime);
        var max = results.Count == 0 ? 0 : results.Max(x => x.compTime);
        var min = results.Count == 0 ? 0 : results.Min(x => x.compTime);

        foreach (var end in DefaultRgbSteps)
        {
            HeatmapColumns.Add(new HeatmapAxisLabel { Text = end.ToString() });
        }

        foreach (var start in DefaultRgbSteps)
        {
            HeatmapRows.Add(new HeatmapAxisLabel { Text = start.ToString() });
            foreach (var end in DefaultRgbSteps)
            {
                var hasValue = lookup.TryGetValue((start, end), out var time);
                HeatmapCells.Add(new HeatmapCell
                {
                    Label = $"{start}→{end}",
                    Value = hasValue ? time.ToString("0.0") : "-",
                    BackgroundHex = hasValue ? GetHeatColor(time, min, max) : "#303030"
                });
            }
        }
    }

    private void BuildWaveform(IReadOnlyList<ProcessData.rawResultData> results)
    {
        _allRawResults = results;

        WaveformTransitions.Clear();
        foreach (var r in results)
        {
            var label = $"{r.StartingRGB} → {r.EndRGB}";
            if (!WaveformTransitions.Contains(label))
                WaveformTransitions.Add(label);
        }

        var first = results.FirstOrDefault();
        if (first is null)
        {
            RawWaveformPoints.Clear();
            WaveformPlotPoints.Clear();
            _selectedWaveformTransition = string.Empty;
            OnPropertyChanged(nameof(SelectedWaveformTransition));
            OnPropertyChanged(nameof(WaveformSummary));
            OnPropertyChanged(nameof(HasWaveformPlot));
            return;
        }

        _selectedWaveformTransition = $"{first.StartingRGB} → {first.EndRGB}";
        OnPropertyChanged(nameof(SelectedWaveformTransition));
        RebuildWaveformPoints(first);
    }

    private void RebuildWaveformPoints(ProcessData.rawResultData result)
    {
        RawWaveformPoints.Clear();
        WaveformPlotPoints.Clear();

        var samples = result.Samples;
        if (samples.Count == 0)
        {
            OnPropertyChanged(nameof(WaveformSummary));
            OnPropertyChanged(nameof(HasWaveformPlot));
            return;
        }

        double width = 600;
        double height = 240;
        double max = samples.Max();
        double min = samples.Min();
        double range = Math.Max(1, max - min);

        for (var i = 0; i < samples.Count; i++)
        {
            var value = samples[i];
            RawWaveformPoints.Add(new RawWaveformPoint { Index = i, Value = value });
            var x = samples.Count == 1 ? 0 : (i / (double)(samples.Count - 1)) * width;
            var y = height - (((value - min) / range) * height);
            WaveformPlotPoints.Add(new Point(x, y));
        }

        OnPropertyChanged(nameof(WaveformSummary));
        OnPropertyChanged(nameof(HasWaveformPlot));
    }

    public bool HasWaveformPlot => WaveformPlotPoints.Count > 1;

    private static string GetHeatColor(double value, double min, double max)
    {
        if (max <= min)
        {
            return "#3B82F6";
        }

        var t = (value - min) / (max - min);
        var r = (int)Math.Round(30 + (220 * t));
        var g = (int)Math.Round(160 - (120 * t));
        var b = (int)Math.Round(70 + (40 * (1 - t)));
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    private void ResetActiveTestWorkflow()
    {
        StopHandshakeRetryLoop();
        StopResponseTransitionLoop();
        StopTestAppFocusLoop();
        StopGammaTimeoutWatchdog();
        _testWorkflowActive = false;
        _responseTestStarted = false;
        _responseGammaActive = false;
        _responseRunIndex = 0;
        _responseBaseIndex = 0;
        _responseTargetIndex = 1;
        _responseReverseTransition = false;
        _activeWorkflowStartedAtUtc = DateTime.MinValue;
        _activeResultsFolder = string.Empty;
        _activeRawFilePath = string.Empty;
        _lastAutoSavedRawFilePath = string.Empty;
        _activeRunSettings = null;

        lock (_responseWorkflowLock)
        {
            _responseRunResults.Clear();
            _responseGammaRows.Clear();
            _responseTestLatencyRows.Clear();
            _lastResultStartRgb = -1;
            _lastResultEndRgb = -1;
            _nextResultReady = false;
            Monitor.PulseAll(_responseWorkflowLock);
        }
    }

    private void StartActiveTestWorkflowContext()
    {
        StopHandshakeRetryLoop();
        StopResponseTransitionLoop();
        StopTestAppFocusLoop();
        StopGammaTimeoutWatchdog();
        _testWorkflowActive = true;
        _responseTestStarted = false;
        _responseGammaActive = false;
        _responseRunIndex = 0;
        _responseBaseIndex = 0;
        _responseTargetIndex = 1;
        _responseReverseTransition = false;
        _activeWorkflowStartedAtUtc = DateTime.UtcNow;
        _activeResultsFolder = ResultsFolder;
        _activeRawFilePath = string.Empty;
        _activeRunSettings = CreateRunSettings();

        lock (_responseWorkflowLock)
        {
            _responseRunResults.Clear();
            _responseGammaRows.Clear();
            _responseTestLatencyRows.Clear();
            _lastResultStartRgb = -1;
            _lastResultEndRgb = -1;
            _nextResultReady = false;
            Monitor.PulseAll(_responseWorkflowLock);
        }
    }

    private void StartHandshakeRetryLoop()
    {
        StopHandshakeRetryLoop();
        _handshakeRetryCts = new CancellationTokenSource();
        var token = _handshakeRetryCts.Token;

        _ = Task.Run(async () =>
        {
            await Task.Delay(1500, token).ConfigureAwait(false);
            while (!token.IsCancellationRequested && _testWorkflowActive && !_boardStatus.ReadyToTest)
            {
                try
                {
                    _boardService.Send(BoardCommands.TriggerTestHandshake());
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        WorkflowState = "等待板卡 Ready to test（持续发送握手）";
                        Status = "已发送测试握手命令 T";
                    });
                }
                catch (Exception ex)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => Status = $"发送测试握手失败: {ex.Message}");
                }

                await Task.Delay(500, token).ConfigureAwait(false);
            }
        }, token);
    }

    private void StopHandshakeRetryLoop()
    {
        if (_handshakeRetryCts is null)
        {
            return;
        }

        _handshakeRetryCts.Cancel();
        _handshakeRetryCts.Dispose();
        _handshakeRetryCts = null;
    }

    private void StopResponseTransitionLoop()
    {
        if (_responseTransitionCts is null)
        {
            return;
        }

        _responseTransitionCts.Cancel();
        _responseTransitionCts.Dispose();
        _responseTransitionCts = null;

        lock (_responseWorkflowLock)
        {
            Monitor.PulseAll(_responseWorkflowLock);
        }
    }

    private void StartGammaTimeoutWatchdog()
    {
        StopGammaTimeoutWatchdog();
        _gammaTimeoutCts = new CancellationTokenSource();
        var token = _gammaTimeoutCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
                if (!token.IsCancellationRequested && _responseGammaActive && _testWorkflowActive)
                {
                    Debug.WriteLine("Gamma timeout - forcing transition loop start");
                    _responseGammaActive = false;
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        WorkflowState = "Gamma 超时，强制开始 transition";
                    });
                    StartResponseTransitionLoop();
                }
            }
            catch (OperationCanceledException)
            {
                // Expected when gamma completes normally
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Gamma timeout watchdog error: {ex.Message}");
            }
        }, token);
    }

    private void StopGammaTimeoutWatchdog()
    {
        if (_gammaTimeoutCts is null)
        {
            return;
        }

        _gammaTimeoutCts.Cancel();
        _gammaTimeoutCts.Dispose();
        _gammaTimeoutCts = null;
    }

    private void StartTestAppFocusLoop()
    {
        StopTestAppFocusLoop();
        _testAppFocusCts = new CancellationTokenSource();
        var token = _testAppFocusCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                while (!token.IsCancellationRequested && _testWorkflowActive)
                {
                    try
                    {
                        _testAppLauncher.Activate();
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Test app activation failed: {ex.Message}");
                    }

                    await Task.Delay(300, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown.
            }
        }, token);
    }

    private void StopTestAppFocusLoop()
    {
        if (_testAppFocusCts is null)
        {
            return;
        }

        _testAppFocusCts.Cancel();
        _testAppFocusCts.Dispose();
        _testAppFocusCts = null;
    }

    private void StartResponseTransitionLoop()
    {
        if (!_testWorkflowActive || !_responseTestStarted || _responseGammaActive)
        {
            return;
        }

        if (_responseTransitionTask is { IsCompleted: false })
        {
            return;
        }

        StopResponseTransitionLoop();
        _responseTransitionCts = new CancellationTokenSource();
        var token = _responseTransitionCts.Token;
        _responseTransitionTask = Task.Run(() => RunResponseTransitionLoop(token), token);
    }

    private void RunResponseTransitionLoop(CancellationToken token)
    {
        var rgbSteps = GetActiveRgbSteps();
        var runCount = Math.Max(1, RunCount);
        var transitionTimeout = TimeSpan.FromSeconds(10);

        try
        {
            for (var runIndex = 0; runIndex < runCount; runIndex++)
            {
                lock (_responseWorkflowLock)
                {
                    _responseRunIndex = runIndex;
                    EnsureResponseRunBucket(runIndex);
                }

                PostWorkflowStatus($"Run {runIndex + 1}/{runCount}: 开始 transition 循环");

                for (var baseIndex = 0; baseIndex < rgbSteps.Length; baseIndex++)
                {
                    for (var targetIndex = baseIndex + 1; targetIndex < rgbSteps.Length; targetIndex++)
                    {
                        token.ThrowIfCancellationRequested();

                        if (!SendAndWaitForTransition(runIndex, runCount, baseIndex, targetIndex, rgbSteps[baseIndex], rgbSteps[targetIndex], transitionTimeout, token))
                        {
                            return;
                        }

                        token.ThrowIfCancellationRequested();

                        if (!SendAndWaitForTransition(runIndex, runCount, targetIndex, baseIndex, rgbSteps[targetIndex], rgbSteps[baseIndex], transitionTimeout, token))
                        {
                            return;
                        }
                    }
                }

                var rawFilePath = SaveRunRawCsv(runIndex);
                _activeRawFilePath = rawFilePath;
                _lastAutoSavedRawFilePath = rawFilePath;
                PostWorkflowStatus($"Run {runIndex + 1}/{runCount}: RAW 已保存 {Path.GetFileName(rawFilePath)}");
            }

            TrySendBoardCommandFromWorker(BoardCommands.Stop());
            var savedFullResults = TryAutoSaveCapturedResults();
            StopTestAppFocusLoop();
            _testWorkflowActive = false;
            QuitActiveTestApp();

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                WorkflowState = "响应时间测试完成";
                Status = savedFullResults
                    ? "响应时间测试已完成，已保存 RAW/FULL CSV"
                    : "响应时间测试已完成，RAW 已保存，但没有生成可用 FULL/热力图";
                RefreshImportedFiles();
            });
        }
        catch (OperationCanceledException)
        {
            // Workflow was reset or the device was disconnected.
        }
        catch (Exception ex)
        {
            StopTestAppFocusLoop();
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                WorkflowState = "响应时间测试失败";
                Status = $"响应时间测试失败: {ex.Message}";
            });
        }
    }

    private void QuitActiveTestApp()
    {
        try
        {
            _testAppLauncher.Quit(_activeTestAppProcess);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"QuitActiveTestApp error: {ex.Message}");
        }
        finally
        {
            _activeTestAppProcess = null;
        }
    }

    private bool SendAndWaitForTransition(
        int runIndex,
        int runCount,
        int fromIndex,
        int toIndex,
        int expectedStartRgb,
        int expectedEndRgb,
        TimeSpan timeout,
        CancellationToken token)
    {
        lock (_responseWorkflowLock)
        {
            _responseRunIndex = runIndex;
            _responseBaseIndex = fromIndex;
            _responseTargetIndex = toIndex;
            _responseReverseTransition = fromIndex > toIndex;
            _lastResultStartRgb = -1;
            _lastResultEndRgb = -1;
            _nextResultReady = false;
            Monitor.PulseAll(_responseWorkflowLock);
        }

        Thread.Sleep(TimeSpan.FromMilliseconds(10));
        _testAppLauncher.Activate();

        var command = BoardCommands.SetRgbTransition(fromIndex, toIndex);
        if (!TrySendBoardCommandFromWorker(command))
        {
            return false;
        }

        PostWorkflowStatus($"Run {runIndex + 1}/{runCount}: transition {fromIndex}->{toIndex} ({expectedStartRgb}->{expectedEndRgb})");

        if (WaitForTransitionCompletion(expectedStartRgb, expectedEndRgb, timeout, token))
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(100));
            return true;
        }

        TrySendBoardCommandFromWorker(BoardCommands.Stop());
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _testWorkflowActive = false;
            WorkflowState = "transition 超时";
            Status = $"transition {fromIndex}->{toIndex} 超时，已发送停止命令";
        });
        return false;
    }

    private bool WaitForTransitionCompletion(int expectedStartRgb, int expectedEndRgb, TimeSpan timeout, CancellationToken token)
    {
        var deadline = DateTime.UtcNow + timeout;

        lock (_responseWorkflowLock)
        {
            while (!token.IsCancellationRequested)
            {
                if (_nextResultReady &&
                    _lastResultStartRgb == expectedStartRgb &&
                    _lastResultEndRgb == expectedEndRgb)
                {
                    _nextResultReady = false;
                    Monitor.PulseAll(_responseWorkflowLock);
                    return true;
                }

                var remaining = deadline - DateTime.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    return false;
                }

                Monitor.Wait(_responseWorkflowLock, remaining > TimeSpan.FromMilliseconds(100)
                    ? TimeSpan.FromMilliseconds(100)
                    : remaining);
            }
        }

        return false;
    }

    private int[] GetActiveRgbSteps()
    {
        lock (_responseWorkflowLock)
        {
            return _responseRgbSteps.Length >= 2
                ? _responseRgbSteps.ToArray()
                : DefaultRgbSteps.ToArray();
        }
    }

    private void EnsureResponseRunBucket(int runIndex)
    {
        while (_responseRunResults.Count <= runIndex)
        {
            _responseRunResults.Add(new List<ProcessData.rawResultData>());
        }
    }

    private bool TrySendBoardCommandFromWorker(string command)
    {
        try
        {
            if (!_boardService.IsConnected)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Status = "设备已断开，无法发送命令");
                return false;
            }

            _boardService.Send(command);
            return true;
        }
        catch (Exception ex)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Status = $"发送命令失败: {ex.Message}");
            return false;
        }
    }

    private void PostWorkflowStatus(string message)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            WorkflowState = message;
            Status = message;
        });
    }

    private string GetBoardLatencyPresetKey()
    {
        var preset = BoardLatencyPresets[Math.Clamp(FpsLimitIndex, 0, BoardLatencyPresets.Length - 1)];
        return string.IsNullOrWhiteSpace(preset.Key) ? "049" : preset.Key;
    }

    private void SendPostHandshakeCommands()
    {
        var captureTime = NormalizeCaptureTimeIndex(CaptureTime);
        CaptureTime = captureTime;
        SendBoardCommand(BoardCommands.SetExtendedGamma(true));
        SendBoardCommand(BoardCommands.SetLatencyCapture(captureTime));
        SendBoardCommand(BoardCommands.SetCaptureTime(captureTime));
        SendBoardCommand(BoardCommands.SetLatencyPreset(GetBoardLatencyPresetKey()));
        SendBoardCommand(BoardCommands.SetVSync(VSyncEnabled));
    }

    private string? FindActiveRawFile()
    {
        var folder = string.IsNullOrWhiteSpace(_activeResultsFolder) ? ResultsFolder : _activeResultsFolder;
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return null;
        }

        var activeSince = _activeWorkflowStartedAtUtc == DateTime.MinValue
            ? DateTime.UtcNow.AddMinutes(-10)
            : _activeWorkflowStartedAtUtc.AddSeconds(-2);

        return Directory.GetFiles(folder, "*.csv")
            .Where(file => Path.GetFileName(file).Contains("RAW-OSRTT", StringComparison.OrdinalIgnoreCase))
            .Select(file => new FileInfo(file))
            .Where(file => file.Exists && file.LastWriteTimeUtc >= activeSince)
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ThenByDescending(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .Select(file => file.FullName)
            .FirstOrDefault();
    }

    private void ResetBoardStatus()
    {
        _boardStatus.FirmwareVersion = "未知";
        _boardStatus.UniqueId = "未知";
        _boardStatus.UsbVoltage = "未知";
        _boardStatus.ReadyToTest = false;
        _boardStatus.HandshakeSeen = false;
        _boardStatus.TestStarted = false;
        _boardStatus.ResultMessages = 0;
        _boardStatus.GammaMessages = 0;
        _boardStatus.LastError = string.Empty;
        LatestBoardMessage = "尚未收到设备消息";
        BoardMessages.Clear();
    }

    private string GetInputLagClicksCommand()
    {
        return Math.Clamp(InputLagBoardClickCount / 10, 1, 99).ToString("00");
    }

    private string GetInputLagTimeCommand()
    {
        var boardUnits = Math.Clamp((int)Math.Round(InputLagTimeBetweenSeconds * 10, MidpointRounding.AwayFromZero), 1, 99);
        return boardUnits.ToString("00");
    }

    private string SummarizeInputLagRawMessage(string message)
    {
        try
        {
            var payload = message.StartsWith("IL:", StringComparison.OrdinalIgnoreCase)
                ? message[3..]
                : message;

            var values = payload
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(int.Parse)
                .ToList();

            if (values.Count < 4)
            {
                return "已收到 Input Lag 原始数据";
            }

            var raw = new ProcessData.rawInputLagResult
            {
                ClickTime = values[0],
                TimeTaken = values[1],
                SampleCount = values[2],
                SampleTime = values[2] == 0 ? 0 : (double)values[1] / values[2],
                Samples = values.Skip(4).ToList(),
                FrameTime = 0
            };

            var processed = ProcessData.processInputLagData(new List<ProcessData.rawInputLagResult> { raw });
            var summary = processed.FirstOrDefault();
            _inputLagShotCount++;
            if (summary is null)
            {
                return $"Shot {_inputLagShotCount} | 已收到 Input Lag 原始数据 ({raw.SampleCount} samples)";
            }

            return $"Shot {_inputLagShotCount} | Click {summary.clickTimeMs:0.###} ms | Display {summary.onDisplayLatency:0.###} ms | Total {summary.totalInputLag:0.###} ms";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"FormatSingleShotSummary error: {ex.Message}");
            _inputLagShotCount++;
            return $"Shot {_inputLagShotCount} | 已收到 Input Lag 原始数据";
        }
    }

    private string BuildInputLagResultSummary(IReadOnlyList<string> shotSummaries)
    {
        if (shotSummaries.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, shotSummaries);
    }

    private void AppendInputLagShotResult(string shotSummary)
    {
        if (string.IsNullOrWhiteSpace(shotSummary))
        {
            return;
        }

        var entries = string.IsNullOrWhiteSpace(InputLagResult)
            ? new List<string>()
            : InputLagResult.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).ToList();

        entries.Add(shotSummary);
        InputLagResult = BuildInputLagResultSummary(entries.TakeLast(5).ToList());
    }

    private void ResetInputLagState()
    {
        _inputLagWorkflowActive = false;
        _inputLagAwaitingStartCommand = false;
        _inputLagShotCount = 0;
        InputLagState = "未开始";
        InputLagResult = string.Empty;
    }

    private bool IsMeaningfulInputLagSummary(string summary)
    {
        return !(summary.Contains("Click 0 ms", StringComparison.OrdinalIgnoreCase) &&
                 summary.Contains("Display 0 ms", StringComparison.OrdinalIgnoreCase) &&
                 summary.Contains("Total 0 ms", StringComparison.OrdinalIgnoreCase));
    }

    private bool IsInputLagConsoleNoise(string message)
    {
        return message.StartsWith("C:", StringComparison.OrdinalIgnoreCase) ||
               message.StartsWith("Time between saved:", StringComparison.OrdinalIgnoreCase);
    }

    private static int[] ParseIntegerPayload(string message, string marker)
    {
        var markerIndex = message.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return Array.Empty<int>();
        }

        var payload = message[(markerIndex + marker.Length)..].Trim(' ', ',', ':');
        if (string.IsNullOrWhiteSpace(payload))
        {
            return Array.Empty<int>();
        }

        var values = new List<int>();
        foreach (var token in payload.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(token, out var value))
            {
                values.Add(value);
            }
            else
            {
                Debug.WriteLine($"Unable to parse board integer token '{token}' from '{marker}' payload.");
            }
        }

        return values.ToArray();
    }

    private static ProcessData.rawResultData? TryParseResponseResult(string message)
    {
        var values = ParseIntegerPayload(message, "Results");
        if (values.Length < 5)
        {
            return null;
        }

        var sampleCount = values[3];
        return new ProcessData.rawResultData
        {
            StartingRGB = values[0],
            EndRGB = values[1],
            TimeTaken = values[2],
            SampleCount = sampleCount,
            SampleTime = sampleCount == 0 ? 0 : (double)values[2] / sampleCount,
            Samples = values.Skip(4).ToList()
        };
    }

    private void RecordResponseResult(ProcessData.rawResultData raw)
    {
        lock (_responseWorkflowLock)
        {
            var runIndex = Math.Max(0, _responseRunIndex);
            EnsureResponseRunBucket(runIndex);
            _responseRunResults[runIndex].Add(raw);
            _lastResultStartRgb = raw.StartingRGB;
            _lastResultEndRgb = raw.EndRGB;
            Monitor.PulseAll(_responseWorkflowLock);
        }
    }

    private void RecordNextResultReady()
    {
        lock (_responseWorkflowLock)
        {
            _nextResultReady = true;
            Monitor.PulseAll(_responseWorkflowLock);
        }
    }

    private void RecordGammaRow(string message)
    {
        var values = ParseIntegerPayload(message, "Gamma");
        if (values.Length == 0)
        {
            return;
        }

        lock (_responseWorkflowLock)
        {
            _responseGammaRows.Add(values);
        }
    }

    private void RecordTestLatencyRow(string message)
    {
        var values = ParseIntegerPayload(message, "TL");
        if (values.Length == 0)
        {
            return;
        }

        lock (_responseWorkflowLock)
        {
            _responseTestLatencyRows.Add(values);
        }
    }

    private void RecordRgbArray(string message)
    {
        var values = ParseIntegerPayload(message, "RGB Array");
        if (values.Length < 2)
        {
            return;
        }

        lock (_responseWorkflowLock)
        {
            _responseRgbSteps = values;
        }

        WorkflowState = $"已读取 RGB 阶梯: {string.Join(",", values)}";
    }

    private static string FormatBoardMessageForDisplay(string message)
    {
        if (message.Length <= 500)
        {
            return message;
        }

        var marker = message.Split(':', 2)[0];
        var values = ParseIntegerPayload(message, marker);
        if (values.Length >= 4)
        {
            return $"{marker}: {values[0]},{values[1]} | Time {values[2]} | Samples {values[3]} | Raw line {message.Length:n0} chars";
        }

        return $"{marker}: raw line {message.Length:n0} chars";
    }

    private void OnBoardMessageReceived(object? sender, string message)
    {
        var displayMessage = FormatBoardMessageForDisplay(message);
        LatestBoardMessage = displayMessage;
        BoardMessages.Insert(0, displayMessage);
        while (BoardMessages.Count > 30)
        {
            BoardMessages.RemoveAt(BoardMessages.Count - 1);
        }

        if (message.Contains("FW:", StringComparison.OrdinalIgnoreCase))
        {
            var split = message.Split(':', 2);
            if (split.Length == 2)
            {
                _boardStatus.FirmwareVersion = split[1].Trim();
            }
        }
        else if (message.Contains("UniqueID", StringComparison.OrdinalIgnoreCase))
        {
            _boardStatus.UniqueId = message.Replace("UniqueID", string.Empty).Replace(":", string.Empty).Trim();
        }
        else if (message.Contains("USB V:", StringComparison.OrdinalIgnoreCase))
        {
            var colonIdx = message.IndexOf("USB V:", StringComparison.OrdinalIgnoreCase) + 6;
            var raw = message[colonIdx..].Trim().Split(' ')[0];
            _boardStatus.UsbVoltage = raw.Length > 0 ? $"{raw}V" : "已收到";
        }
        else if (message.Contains("RGB Array", StringComparison.OrdinalIgnoreCase))
        {
            RecordRgbArray(message);
        }
        else if (message.Contains("Ready to test", StringComparison.OrdinalIgnoreCase))
        {
            _boardStatus.ReadyToTest = true;
            StopHandshakeRetryLoop();
            if (_testWorkflowActive)
            {
                SendPostHandshakeCommands();
                WorkflowState = "设备已进入测试模式，等待板卡按钮触发";
            }
        }
        else if (message.Contains("Handshake", StringComparison.OrdinalIgnoreCase))
        {
            _boardStatus.HandshakeSeen = true;
            if (_testWorkflowActive)
            {
                WorkflowState = "已收到 Handshake，等待 Ready to test";
            }
        }
        else if (message.Contains("Test Started", StringComparison.OrdinalIgnoreCase))
        {
            _boardStatus.TestStarted = true;
            if (_testWorkflowActive)
            {
                _responseTestStarted = true;
                _responseGammaActive = true;
                WorkflowState = "测试开始，等待 gamma 校准完成";
                StartGammaTimeoutWatchdog();
            }
        }
        else if (message.Contains("G Test", StringComparison.OrdinalIgnoreCase))
        {
            if (message.Contains("Starting", StringComparison.OrdinalIgnoreCase))
            {
                _responseGammaActive = true;
                lock (_responseWorkflowLock)
                {
                    _responseGammaRows.Clear();
                }
                WorkflowState = "Gamma 校准中";
            }
            else if (message.Contains("Complete", StringComparison.OrdinalIgnoreCase))
            {
                StopGammaTimeoutWatchdog();
                _responseGammaActive = false;
                WorkflowState = "Gamma 校准完成，开始发送 transition";
                StartResponseTransitionLoop();
            }
        }
        else if (message.Contains("NEXT", StringComparison.OrdinalIgnoreCase))
        {
            RecordNextResultReady();
        }
        else if (message.Contains("Results", StringComparison.OrdinalIgnoreCase))
        {
            _boardStatus.ResultMessages++;
            var raw = TryParseResponseResult(message);
            if (raw is not null)
            {
                RecordResponseResult(raw);
            }
            else
            {
                _boardStatus.LastError = "收到无法解析的 Results 消息";
                Debug.WriteLine($"Unable to parse Results message: {message}");
            }

            if (_testWorkflowActive)
            {
                WorkflowState = $"已收到结果 {_boardStatus.ResultMessages} 条";
            }
        }
        else if (message.Contains("Gamma", StringComparison.OrdinalIgnoreCase))
        {
            _boardStatus.GammaMessages++;
            RecordGammaRow(message);
        }
        else if (message.StartsWith("TL", StringComparison.OrdinalIgnoreCase))
        {
            RecordTestLatencyRow(message);
        }
        else if (_inputLagWorkflowActive && _inputLagAwaitingStartCommand && message.Contains("Sampling Time:", StringComparison.OrdinalIgnoreCase))
        {
            _inputLagAwaitingStartCommand = false;
            SendBoardCommand(BoardCommands.StartInputLag());
            InputLagState = "已确认采样时长，等待板卡请求 Input Lag 参数…";
            Status = "已发送 Input Lag 启动命令";
        }
        else if (_inputLagWorkflowActive && message.Contains("IL Clicks", StringComparison.OrdinalIgnoreCase))
        {
            SendBoardCommand(GetInputLagClicksCommand());
            InputLagState = $"已发送点击次数 {InputLagBoardClickCount}";
            Status = $"已响应 Input Lag 点击次数请求: {InputLagBoardClickCount}";
        }
        else if (_inputLagWorkflowActive && message.Contains("IL Time", StringComparison.OrdinalIgnoreCase))
        {
            SendBoardCommand(GetInputLagTimeCommand());
            InputLagState = $"已发送点击间隔 {InputLagTimeBetweenSeconds:0.0}s";
            Status = $"已响应 Input Lag 时间间隔请求: {InputLagTimeBetweenSeconds:0.0}s";
        }
        else if (_inputLagWorkflowActive && message.Contains("IL Finished", StringComparison.OrdinalIgnoreCase))
        {
            InputLagState = "板卡测试已完成，等待 Input Lag 原始结果";
            Status = "Input Lag 板卡测试已完成，正在等待原始结果返回";
        }
        else if (message.Contains("Input Lag", StringComparison.OrdinalIgnoreCase) ||
                 message.Contains("Latency:", StringComparison.OrdinalIgnoreCase) ||
                 (_inputLagWorkflowActive && message.Contains("IL:", StringComparison.OrdinalIgnoreCase)))
        {
            if (_inputLagWorkflowActive)
            {
                if (message.Contains("IL:", StringComparison.OrdinalIgnoreCase))
                {
                    var shotSummary = SummarizeInputLagRawMessage(message);
                    AppendInputLagShotResult(shotSummary);
                    InputLagState = IsMeaningfulInputLagSummary(shotSummary)
                        ? $"已收到 {_inputLagShotCount} 条 Input Lag 原始结果"
                        : $"Shot {_inputLagShotCount} 未检测到有效亮度变化";
                    Status = IsMeaningfulInputLagSummary(shotSummary)
                        ? $"系统延迟: {shotSummary}"
                        : $"系统延迟: Shot {_inputLagShotCount} 未检测到有效亮度变化";
                    return;
                }

                var colonIdx = message.IndexOf(':', StringComparison.Ordinal);
                if (colonIdx >= 0)
                {
                    var valueStr = message[(colonIdx + 1)..].Trim();
                    InputLagResult = valueStr;
                }
                else
                {
                    InputLagResult = message.Trim();
                }

                InputLagState = "测量完成";
                _inputLagWorkflowActive = false;
                _inputLagAwaitingStartCommand = false;
                Status = $"系统延迟: {InputLagResult}";
                ImportFolder = string.IsNullOrWhiteSpace(_activeResultsFolder) ? ResultsFolder : _activeResultsFolder;
                RefreshImportedFiles();
            }
        }
        else if (message.Contains("TEST CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                 message.Contains("Cancelling test", StringComparison.OrdinalIgnoreCase) ||
                 message.Contains("LIGHT LEVEL", StringComparison.OrdinalIgnoreCase) ||
                 message.Contains("Error", StringComparison.OrdinalIgnoreCase))
        {
            _boardStatus.LastError = message;
            if (_inputLagWorkflowActive)
            {
                InputLagState = "测试取消/错误";
                _inputLagWorkflowActive = false;
                _inputLagAwaitingStartCommand = false;
            }

            if (_testWorkflowActive)
            {
                WorkflowState = "测试取消/错误";
                ResetActiveTestWorkflow();
            }
        }

        OnPropertyChanged(nameof(BoardSummary));
        OnPropertyChanged(nameof(BoardLastError));

        if (IsInputLagConsoleNoise(message))
        {
            return;
        }

        if (message.Contains("Board", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Connected", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Error", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Results", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Ready to test", StringComparison.OrdinalIgnoreCase))
        {
            Status = $"设备: {displayMessage}";
        }
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
