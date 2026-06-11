using SafeClip.Models;

namespace SafeClip.Data;

public interface IClipRepository
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<ClipItem> AddOrTouchAsync(ClipItem clip, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClipItem>> GetClipsAsync(string? search = null, CancellationToken cancellationToken = default);
    Task MarkUsedAsync(long id, CancellationToken cancellationToken = default);
    Task SetPinnedAsync(long id, bool isPinned, CancellationToken cancellationToken = default);
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);
    Task ClearUnpinnedAsync(CancellationToken cancellationToken = default);
    Task ClearAllAsync(CancellationToken cancellationToken = default);
    Task PruneAsync(int maxHistoryItems, CancellationToken cancellationToken = default);
    Task DeleteOlderThanAsync(int days, CancellationToken cancellationToken = default);
    Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default);
    Task SaveSettingAsync(string key, string value, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetIgnoredPatternsAsync(CancellationToken cancellationToken = default);
    Task AddIgnoredPatternAsync(string patternId, CancellationToken cancellationToken = default);
}
