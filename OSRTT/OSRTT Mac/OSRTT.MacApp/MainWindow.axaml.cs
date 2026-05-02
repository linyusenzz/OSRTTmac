using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OSRTT.MacApp.Models;
using OSRTT.MacApp.Platforms;
using OSRTT.MacApp.Services;
using OSRTT.MacApp.ViewModels;

namespace OSRTT.MacApp;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();

        var shell = new MacPlatformShell();
        var paths = new AppPaths(shell);
        var settingsStore = new SettingsStore(paths);
        var resultsStore = new ResultsStore(paths);
        var resultsImportExportService = new ResultsImportExportService();
        var resultsCsvParser = new ResultsCsvParser();
        var boardService = new SerialBoardService();
        var displayService = new MacDisplayService();
        var testAppLauncher = new MacTestAppLauncher(TestAppPathResolver.ResolveDefaultPath());

        _viewModel = new MainWindowViewModel(boardService, shell, displayService, testAppLauncher, settingsStore, resultsStore, resultsImportExportService, resultsCsvParser, paths);
        DataContext = _viewModel;
    }

    private void RefreshPorts_Click(object? sender, RoutedEventArgs e) => _viewModel.RefreshPorts();
    private void Connect_Click(object? sender, RoutedEventArgs e) => _viewModel.ConnectSelectedPort();
    private void Disconnect_Click(object? sender, RoutedEventArgs e) => _viewModel.DisconnectPort();
    private void RefreshDisplays_Click(object? sender, RoutedEventArgs e) => _viewModel.RefreshDisplays();
    private void ApplyWorkflowSettings_Click(object? sender, RoutedEventArgs e) => _viewModel.ApplyWorkflowSettings();
    private void StartTestWorkflow_Click(object? sender, RoutedEventArgs e) => _viewModel.StartTestWorkflow();
    private void CreateResultsFolder_Click(object? sender, RoutedEventArgs e) => _viewModel.CreateResultsFolder();
    private void OpenResultsFolder_Click(object? sender, RoutedEventArgs e) => _viewModel.OpenResultsFolder();
    private void LaunchTestApp_Click(object? sender, RoutedEventArgs e) => _viewModel.LaunchTestApp();
    private void UseResultsFolderAsImportSource_Click(object? sender, RoutedEventArgs e) => _viewModel.UseResultsFolderAsImportSource();
    private void OpenImportFolder_Click(object? sender, RoutedEventArgs e) => _viewModel.OpenImportFolder();
    private void RefreshImportedFiles_Click(object? sender, RoutedEventArgs e) => _viewModel.RefreshImportedFiles();
    private void OpenSelectedImportedFile_Click(object? sender, RoutedEventArgs e) => _viewModel.OpenSelectedImportedFile();
    private void ExportSampleProcessedResults_Click(object? sender, RoutedEventArgs e) => _viewModel.ExportSampleProcessedResults();
    private void ParseSelectedImportedFile_Click(object? sender, RoutedEventArgs e) => _viewModel.ParseSelectedImportedFile();
    private void ParseAllRawFiles_Click(object? sender, RoutedEventArgs e) => _viewModel.ParseAllRawFiles();
    private void RevealLastSavedCsv_Click(object? sender, RoutedEventArgs e) => _viewModel.RevealLastSavedCsv();
    private void SendManualCommand_Click(object? sender, RoutedEventArgs e) => _viewModel.SendManualBoardCommand();
    private void StartInputLag_Click(object? sender, RoutedEventArgs e) => _viewModel.StartInputLagWorkflow();

    private void LaunchGraphs_Click(object? sender, RoutedEventArgs e)
    {
        MainTabControl.SelectedIndex = 1;
    }

    private void CoreBoardCommand_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string command })
        {
            _viewModel.SendBoardCommand(command);
        }
        else if (sender is Button { DataContext: BoardCommandButton item })
        {
            _viewModel.SendBoardCommand(item.Command);
        }
    }

    private async void BrowseTestApp_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select OSRTT Test App Bundle (.app)",
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            var folderPath = folders[0].Path.LocalPath;
            if (folderPath.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.TestAppPath = folderPath;
                _viewModel.SaveTestAppPath(folderPath);
                return;
            }

            var appInFolder = Directory
                .GetDirectories(folderPath, "*.app", SearchOption.TopDirectoryOnly)
                .FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(appInFolder))
            {
                _viewModel.TestAppPath = appInFolder;
                _viewModel.SaveTestAppPath(appInFolder);
                return;
            }
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select OSRTT Test Executable",
            AllowMultiple = false
        });

        if (files.Count > 0)
        {
            var path = files[0].Path.LocalPath;
            _viewModel.TestAppPath = path;
            _viewModel.SaveTestAppPath(path);
        }
    }
}
