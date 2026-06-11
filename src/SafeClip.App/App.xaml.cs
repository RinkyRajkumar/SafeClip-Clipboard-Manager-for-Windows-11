using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using SafeClip.Data;
using SafeClip.Infrastructure;
using SafeClip.Models;
using SafeClip.Services;
using SafeClip.ViewModels;
using SafeClip.Views;

namespace SafeClip;

public partial class App : System.Windows.Application
{
    private readonly SemaphoreSlim _clipboardGate = new(1, 1);
    private Mutex? _singleInstanceMutex;
    private SqliteClipRepository? _repository;
    private SettingsService? _settingsService;
    private ClipboardMonitorService? _clipboard;
    private GlobalHotkeyService? _hotkey;
    private TrayIconService? _tray;
    private RiskScannerService? _riskScanner;
    private SensitiveDataDetector? _sensitiveDetector;
    private UrlCleanerService? _urlCleaner;
    private MainViewModel? _viewModel;
    private MainWindow? _mainWindow;
    private QuickOverlayWindow? _quickOverlay;

    protected override async void OnStartup(StartupEventArgs eventArgs)
    {
        base.OnStartup(eventArgs);

        _singleInstanceMutex = new Mutex(
            initiallyOwned: true,
            name: @"Local\SafeClip.SingleInstance",
            createdNew: out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "SafeClip is already running in the system tray.",
                "SafeClip",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        try
        {
            SafeClipPaths.EnsureCreated();
            _repository = new SqliteClipRepository(SafeClipPaths.DatabasePath);
            await _repository.InitializeAsync();

            _settingsService = new SettingsService(_repository);
            var settings = await _settingsService.LoadAsync();
            ThemeService.Apply(settings.Theme);

            await _repository.DeleteOlderThanAsync(settings.AutoDeleteDays);
            await _repository.PruneAsync(settings.MaxHistoryItems);

            _clipboard = new ClipboardMonitorService();
            _hotkey = new GlobalHotkeyService();
            _tray = new TrayIconService();
            _riskScanner = new RiskScannerService();
            _sensitiveDetector = new SensitiveDataDetector();
            _urlCleaner = new UrlCleanerService();

            _viewModel = new MainViewModel(
                _repository,
                _clipboard,
                _urlCleaner,
                _settingsService,
                settings);
            _viewModel.SettingsApplied += ViewModelOnSettingsApplied;
            await _viewModel.RefreshAsync();

            _mainWindow = new MainWindow
            {
                DataContext = _viewModel
            };
            MainWindow = _mainWindow;
            _quickOverlay = new QuickOverlayWindow(_viewModel);

            WireEvents();
            _mainWindow.SourceInitialized += (_, _) => InitializeNativeFeatures();
            _mainWindow.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"SafeClip could not start. {exception.Message}",
                "SafeClip startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs eventArgs)
    {
        _hotkey?.Dispose();
        _clipboard?.Dispose();
        _tray?.Dispose();
        _quickOverlay?.Close();
        _clipboardGate.Dispose();

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The process may be exiting before ownership was fully established.
            }

            _singleInstanceMutex.Dispose();
        }

        base.OnExit(eventArgs);
    }

    private void WireEvents()
    {
        if (_clipboard is null || _tray is null || _hotkey is null)
        {
            return;
        }

        _clipboard.ClipboardCaptured += ClipboardOnCaptured;
        _clipboard.ClipboardReadFailed += (_, message) => _tray.ShowWarning("Clipboard unavailable", message);
        _hotkey.Pressed += (_, _) => _quickOverlay?.ShowOverlay();

        _tray.OpenRequested += (_, _) => OpenMainWindow();
        _tray.SettingsRequested += (_, _) => OpenMainWindow("Settings");
        _tray.ClearRequested += async (_, _) =>
        {
            if (_repository is null || _viewModel is null)
            {
                return;
            }

            await _repository.ClearUnpinnedAsync();
            await _viewModel.RefreshAsync();
            _tray.ShowInfo("History cleared", "Pinned clips were kept.");
        };
        _tray.PauseRequested += async (_, _) => await ToggleMonitoringAsync();
        _tray.ExitRequested += (_, _) => ExitApplication();
    }

    private void InitializeNativeFeatures()
    {
        if (_mainWindow is null || _clipboard is null || _hotkey is null || _viewModel is null || _tray is null)
        {
            return;
        }

        var listening = _clipboard.Start(_mainWindow);
        if (!_viewModel.MonitoringEnabled)
        {
            _clipboard.SetEnabled(false);
        }

        if (!listening && _viewModel.MonitoringEnabled)
        {
            _tray.ShowWarning("Monitoring unavailable", "Windows did not allow clipboard monitoring to start.");
        }

        _hotkey.Attach(_mainWindow);
        RegisterHotkey(_viewModel.CurrentSettings);
        _tray.SetMonitoringState(_clipboard.IsListening);
    }

    private async void ClipboardOnCaptured(object? sender, ClipboardPayload payload)
    {
        if (_repository is null ||
            _viewModel is null ||
            _riskScanner is null ||
            _sensitiveDetector is null ||
            _urlCleaner is null ||
            _tray is null ||
            _clipboard is null)
        {
            return;
        }

        await _clipboardGate.WaitAsync();
        try
        {
            var settings = _viewModel.CurrentSettings;
            if (!settings.MonitoringEnabled)
            {
                return;
            }

            if (settings.SensitiveDataProtectionEnabled)
            {
                var sensitive = _sensitiveDetector.Detect(payload.Text);
                if (sensitive.IsSensitive)
                {
                    _tray.ShowInfo(
                        "Sensitive content ignored",
                        $"{sensitive.Category} content was not saved.");
                    return;
                }
            }

            var ignoredPatterns = await _repository.GetIgnoredPatternsAsync();
            var scan = _riskScanner.Scan(payload.Text, ignoredPatterns);
            var cleanedUrl = settings.UrlCleanerEnabled ? _urlCleaner.CleanFirst(payload.Text) : null;
            var contentType = payload.FilePaths.Count > 0
                ? ContentType.Files
                : cleanedUrl is not null
                    ? ContentType.Url
                    : payload.Html is not null
                        ? ContentType.Html
                        : ContentType.Text;

            var clip = new ClipItem
            {
                ContentType = contentType,
                TextContent = payload.Text,
                HtmlContent = payload.Html,
                FilePaths = payload.FilePaths.Count == 0
                    ? null
                    : JsonSerializer.Serialize(payload.FilePaths),
                SourceApp = ForegroundAppService.TryGetProcessName(),
                Title = CreateTitle(payload.Text),
                Hash = ContentHashService.Compute(payload.Text),
                RiskLevel = scan.Level,
                RiskReasons = JsonSerializer.Serialize(scan.Reasons),
                CreatedAt = DateTime.UtcNow,
                UseCount = 1
            };

            clip = await _repository.AddOrTouchAsync(clip);
            await _repository.PruneAsync(settings.MaxHistoryItems);
            await _viewModel.RefreshAsync();

            if (!settings.RiskWarningsEnabled || scan.Level == RiskLevel.Safe)
            {
                return;
            }

            if (scan.Level <= RiskLevel.Medium)
            {
                _tray.ShowWarning(
                    $"{scan.Level} risk clipboard content",
                    scan.Reasons.FirstOrDefault() ?? scan.RecommendedAction);
                return;
            }

            var warning = new RiskWarningWindow(clip, scan, cleanedUrl);
            if (_mainWindow?.IsVisible == true)
            {
                warning.Owner = _mainWindow;
            }

            warning.ShowDialog();
            await ApplyWarningDecisionAsync(warning.Decision, clip, scan, cleanedUrl);
        }
        catch (Exception)
        {
            _tray.ShowWarning(
                "SafeClip could not process a clip",
                "The clipboard content was left unchanged.");
        }
        finally
        {
            _clipboardGate.Release();
        }
    }

    private async Task ApplyWarningDecisionAsync(
        RiskWarningDecision decision,
        ClipItem clip,
        RiskScanResult scan,
        UrlCleanResult? cleanedUrl)
    {
        if (_repository is null || _viewModel is null || _clipboard is null)
        {
            return;
        }

        switch (decision)
        {
            case RiskWarningDecision.Delete:
                await _repository.DeleteAsync(clip.Id);
                break;
            case RiskWarningDecision.CopyCleaned when cleanedUrl?.WasChanged == true:
                await _clipboard.SetTextAsync(cleanedUrl.CleanedUrl);
                break;
            case RiskWarningDecision.IgnorePatterns:
                foreach (var patternId in scan.Matches.Select(match => match.PatternId).Distinct())
                {
                    await _repository.AddIgnoredPatternAsync(patternId);
                }
                break;
        }

        await _viewModel.RefreshAsync();
    }

    private void ViewModelOnSettingsApplied(object? sender, AppSettings settings)
    {
        ThemeService.Apply(settings.Theme);
        _clipboard?.SetEnabled(settings.MonitoringEnabled);
        _tray?.SetMonitoringState(_clipboard?.IsListening == true);
        RegisterHotkey(settings);
    }

    private void RegisterHotkey(AppSettings settings)
    {
        if (_hotkey is null || _tray is null)
        {
            return;
        }

        if (!_hotkey.TryRegister(settings, out var error))
        {
            _tray.ShowWarning(
                "Hotkey unavailable",
                $"The configured shortcut is already in use. {error}");
        }
    }

    private async Task ToggleMonitoringAsync()
    {
        if (_viewModel is null || _settingsService is null || _clipboard is null || _tray is null)
        {
            return;
        }

        _viewModel.MonitoringEnabled = !_clipboard.IsListening;
        await _settingsService.SaveAsync(_viewModel.CurrentSettings);
        _clipboard.SetEnabled(_viewModel.MonitoringEnabled);
        _tray.SetMonitoringState(_clipboard.IsListening);
        _tray.ShowInfo(
            "Clipboard monitoring",
            _clipboard.IsListening ? "Monitoring resumed." : "Monitoring paused.");
    }

    private void OpenMainWindow(string section = "History")
    {
        if (_mainWindow is null || _viewModel is null)
        {
            return;
        }

        _viewModel.SelectedSection = section;
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
    }

    private void ExitApplication()
    {
        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            _mainWindow.Close();
        }

        Shutdown();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        eventArgs.Handled = true;
        _tray?.ShowWarning(
            "SafeClip recovered from an error",
            "No clipboard content was sent or logged.");
    }

    private static string CreateTitle(string text)
    {
        var firstLine = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?
            .Trim() ?? "Clipboard item";
        return firstLine.Length <= 80 ? firstLine : string.Concat(firstLine.AsSpan(0, 80), "...");
    }
}
