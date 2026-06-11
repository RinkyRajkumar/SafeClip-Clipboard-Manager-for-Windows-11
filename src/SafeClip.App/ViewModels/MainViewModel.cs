using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using SafeClip.Data;
using SafeClip.Infrastructure;
using SafeClip.Models;
using SafeClip.Services;

namespace SafeClip.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly IClipRepository _repository;
    private readonly ClipboardMonitorService _clipboard;
    private readonly UrlCleanerService _urlCleaner;
    private readonly SettingsService _settingsService;
    private AppSettings _settings;
    private string _searchText = string.Empty;
    private string _selectedRiskFilter = "All";
    private string _selectedSection = "History";
    private ClipItem? _selectedClip;
    private string _statusMessage = "Ready";
    private bool _isBusy;

    public MainViewModel(
        IClipRepository repository,
        ClipboardMonitorService clipboard,
        UrlCleanerService urlCleaner,
        SettingsService settingsService,
        AppSettings settings)
    {
        _repository = repository;
        _clipboard = clipboard;
        _urlCleaner = urlCleaner;
        _settingsService = settingsService;
        _settings = settings.Clone();

        FilteredClips = CollectionViewSource.GetDefaultView(Clips);
        FilteredClips.Filter = FilterClip;

        NavigateCommand = new RelayCommand(parameter => SelectedSection = parameter?.ToString() ?? "History");
        CopyCommand = new AsyncRelayCommand(CopyAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync);
        TogglePinCommand = new AsyncRelayCommand(TogglePinAsync);
        ClearUnpinnedCommand = new AsyncRelayCommand(_ => ClearUnpinnedAsync());
        ClearAllDataCommand = new AsyncRelayCommand(_ => ClearAllDataAsync());
        CopyCleanedUrlCommand = new AsyncRelayCommand(_ => CopyCleanedUrlAsync());
        SaveSettingsCommand = new AsyncRelayCommand(_ => SaveSettingsAsync());
    }

    public event EventHandler<AppSettings>? SettingsApplied;

    public ObservableCollection<ClipItem> Clips { get; } = [];
    public ICollectionView FilteredClips { get; }
    public IReadOnlyList<string> RiskFilters { get; } = ["All", "Safe", "Low", "Medium", "High", "Critical"];
    public IReadOnlyList<string> Themes { get; } = ["Dark", "Light", "System"];
    public IReadOnlyList<string> HotkeyModifierOptions { get; } = ["Ctrl+Shift", "Ctrl+Alt", "Alt+Shift"];
    public IReadOnlyList<string> HotkeyKeyOptions { get; } = ["V", "C", "H", "Space"];

    public ICommand NavigateCommand { get; }
    public ICommand CopyCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand TogglePinCommand { get; }
    public ICommand ClearUnpinnedCommand { get; }
    public ICommand ClearAllDataCommand { get; }
    public ICommand CopyCleanedUrlCommand { get; }
    public ICommand SaveSettingsCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                FilteredClips.Refresh();
            }
        }
    }

    public string SelectedRiskFilter
    {
        get => _selectedRiskFilter;
        set
        {
            if (SetProperty(ref _selectedRiskFilter, value))
            {
                FilteredClips.Refresh();
            }
        }
    }

    public string SelectedSection
    {
        get => _selectedSection;
        set
        {
            if (SetProperty(ref _selectedSection, value))
            {
                FilteredClips.Refresh();
                OnPropertyChanged(nameof(IsSettingsVisible));
            }
        }
    }

    public bool IsSettingsVisible =>
        string.Equals(SelectedSection, "Settings", StringComparison.OrdinalIgnoreCase);

    public ClipItem? SelectedClip
    {
        get => _selectedClip;
        set
        {
            if (SetProperty(ref _selectedClip, value))
            {
                OnPropertyChanged(nameof(SelectedUrl));
                OnPropertyChanged(nameof(HasCleanedUrl));
            }
        }
    }

    public UrlCleanResult? SelectedUrl =>
        SelectedClip is null || !_settings.UrlCleanerEnabled
            ? null
            : _urlCleaner.CleanFirst(SelectedClip.TextContent);

    public bool HasCleanedUrl => SelectedUrl?.WasChanged == true;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => SetProperty(ref _isBusy, value);
    }

    public AppSettings CurrentSettings => _settings;

    public bool StartWithWindows
    {
        get => _settings.StartWithWindows;
        set { _settings.StartWithWindows = value; OnPropertyChanged(); }
    }

    public bool MonitoringEnabled
    {
        get => _settings.MonitoringEnabled;
        set { _settings.MonitoringEnabled = value; OnPropertyChanged(); }
    }

    public bool RiskWarningsEnabled
    {
        get => _settings.RiskWarningsEnabled;
        set { _settings.RiskWarningsEnabled = value; OnPropertyChanged(); }
    }

    public bool UrlCleanerEnabled
    {
        get => _settings.UrlCleanerEnabled;
        set
        {
            _settings.UrlCleanerEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedUrl));
            OnPropertyChanged(nameof(HasCleanedUrl));
        }
    }

    public bool SensitiveDataProtectionEnabled
    {
        get => _settings.SensitiveDataProtectionEnabled;
        set { _settings.SensitiveDataProtectionEnabled = value; OnPropertyChanged(); }
    }

    public int MaxHistoryItems
    {
        get => _settings.MaxHistoryItems;
        set { _settings.MaxHistoryItems = value; OnPropertyChanged(); }
    }

    public int AutoDeleteDays
    {
        get => _settings.AutoDeleteDays;
        set { _settings.AutoDeleteDays = value; OnPropertyChanged(); }
    }

    public string Theme
    {
        get => _settings.Theme;
        set { _settings.Theme = value; OnPropertyChanged(); }
    }

    public string HotkeyModifiers
    {
        get => _settings.HotkeyModifiers;
        set { _settings.HotkeyModifiers = value; OnPropertyChanged(); }
    }

    public string HotkeyKey
    {
        get => _settings.HotkeyKey;
        set { _settings.HotkeyKey = value; OnPropertyChanged(); }
    }

    public async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            var currentId = SelectedClip?.Id;
            var clips = await _repository.GetClipsAsync();
            Clips.Clear();
            foreach (var clip in clips)
            {
                Clips.Add(clip);
            }

            SelectedClip = currentId.HasValue
                ? Clips.FirstOrDefault(clip => clip.Id == currentId.Value)
                : Clips.FirstOrDefault();
            FilteredClips.Refresh();
            StatusMessage = $"{Clips.Count} clips stored locally";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task CopyClipAsync(ClipItem clip)
    {
        if (await _clipboard.SetTextAsync(clip.TextContent))
        {
            await _repository.MarkUsedAsync(clip.Id);
            StatusMessage = "Copied to clipboard";
            await RefreshAsync();
        }
    }

    private bool FilterClip(object value)
    {
        if (value is not ClipItem clip)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(SearchText) &&
            !clip.TextContent.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.Equals(SelectedRiskFilter, "All", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(clip.RiskLevel.ToString(), SelectedRiskFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return SelectedSection switch
        {
            "Pinned" => clip.IsPinned,
            "Risky" => clip.RiskLevel >= RiskLevel.Medium,
            "URLs" => clip.ContentType == ContentType.Url,
            "Settings" => false,
            _ => true
        };
    }

    private async Task CopyAsync(object? parameter)
    {
        var clip = parameter as ClipItem ?? SelectedClip;
        if (clip is not null)
        {
            await CopyClipAsync(clip);
        }
    }

    private async Task DeleteAsync(object? parameter)
    {
        var clip = parameter as ClipItem ?? SelectedClip;
        if (clip is null)
        {
            return;
        }

        await _repository.DeleteAsync(clip.Id);
        StatusMessage = "Clip deleted";
        await RefreshAsync();
    }

    private async Task TogglePinAsync(object? parameter)
    {
        var clip = parameter as ClipItem ?? SelectedClip;
        if (clip is null)
        {
            return;
        }

        await _repository.SetPinnedAsync(clip.Id, !clip.IsPinned);
        StatusMessage = clip.IsPinned ? "Clip unpinned" : "Clip pinned";
        await RefreshAsync();
    }

    private async Task ClearUnpinnedAsync()
    {
        await _repository.ClearUnpinnedAsync();
        StatusMessage = "Unpinned history cleared";
        await RefreshAsync();
    }

    private async Task ClearAllDataAsync()
    {
        await _repository.ClearAllAsync();
        StatusMessage = "All clipboard history cleared";
        await RefreshAsync();
    }

    private async Task CopyCleanedUrlAsync()
    {
        var cleaned = SelectedUrl;
        if (cleaned is null)
        {
            return;
        }

        await _clipboard.SetTextAsync(cleaned.CleanedUrl);
        StatusMessage = "Cleaned URL copied";
    }

    private async Task SaveSettingsAsync()
    {
        await _settingsService.SaveAsync(_settings);
        await _repository.PruneAsync(_settings.MaxHistoryItems);
        await _repository.DeleteOlderThanAsync(_settings.AutoDeleteDays);
        SettingsApplied?.Invoke(this, _settings.Clone());
        StatusMessage = "Settings saved";
        await RefreshAsync();
    }
}
