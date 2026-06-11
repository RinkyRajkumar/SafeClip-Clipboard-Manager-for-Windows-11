using SafeClip.Data;
using SafeClip.Models;
using SafeClip.Services;

namespace SafeClip.Tests;

public sealed class SqliteClipRepositoryTests : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "SafeClip.Tests",
        Guid.NewGuid().ToString("N"));
    private SqliteClipRepository _repository = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        _repository = new SqliteClipRepository(Path.Combine(_directory, "test.db"));
        await _repository.InitializeAsync();
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task AddOrTouch_DuplicateHash_KeepsSingleRecord()
    {
        var first = NewClip("same content");
        var second = NewClip("same content");

        var storedFirst = await _repository.AddOrTouchAsync(first);
        var storedSecond = await _repository.AddOrTouchAsync(second);
        var clips = await _repository.GetClipsAsync();

        Assert.Equal(storedFirst.Id, storedSecond.Id);
        Assert.Single(clips);
        Assert.Equal(2, clips[0].UseCount);
        Assert.NotNull(clips[0].LastUsedAt);
    }

    [Fact]
    public async Task ClearUnpinned_PreservesPinnedClips()
    {
        var pinned = await _repository.AddOrTouchAsync(NewClip("keep me"));
        await _repository.SetPinnedAsync(pinned.Id, true);
        await _repository.AddOrTouchAsync(NewClip("remove me"));

        await _repository.ClearUnpinnedAsync();
        var clips = await _repository.GetClipsAsync();

        var remaining = Assert.Single(clips);
        Assert.Equal("keep me", remaining.TextContent);
        Assert.True(remaining.IsPinned);
    }

    [Fact]
    public async Task SettingsAndIgnoredPatterns_RoundTrip()
    {
        await _repository.SaveSettingAsync("theme", "Dark");
        await _repository.AddIgnoredPatternAsync("curl");
        await _repository.AddIgnoredPatternAsync("curl");

        Assert.Equal("Dark", await _repository.GetSettingAsync("theme"));
        var ignored = await _repository.GetIgnoredPatternsAsync();
        Assert.Single(ignored);
        Assert.Contains("curl", ignored);
    }

    private static ClipItem NewClip(string text) =>
        new()
        {
            ContentType = ContentType.Text,
            TextContent = text,
            Hash = ContentHashService.Compute(text),
            RiskLevel = RiskLevel.Safe,
            RiskReasons = "[]",
            CreatedAt = DateTime.UtcNow,
            UseCount = 1
        };
}
