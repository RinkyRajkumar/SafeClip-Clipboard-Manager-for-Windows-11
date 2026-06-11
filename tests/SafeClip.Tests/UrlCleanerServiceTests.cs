using SafeClip.Services;

namespace SafeClip.Tests;

public sealed class UrlCleanerServiceTests
{
    private readonly UrlCleanerService _cleaner = new();

    [Fact]
    public void Clean_RemovesTrackingAndKeepsUsefulParameters()
    {
        var result = _cleaner.Clean(
            "https://example.com/article?id=42&utm_source=newsletter&fbclid=abc#details");

        Assert.True(result.WasChanged);
        Assert.Contains("id=42", result.CleanedUrl);
        Assert.DoesNotContain("utm_source", result.CleanedUrl);
        Assert.DoesNotContain("fbclid", result.CleanedUrl);
        Assert.EndsWith("#details", result.CleanedUrl);
    }

    [Fact]
    public void CleanText_ReplacesUrlInsideText()
    {
        var result = _cleaner.CleanText(
            "See https://example.com/page?utm_campaign=spring&item=7 for details.");

        Assert.DoesNotContain("utm_campaign", result);
        Assert.Contains("item=7", result);
        Assert.EndsWith("for details.", result);
    }

    [Fact]
    public void Clean_UrlWithoutTracking_IsUnchanged()
    {
        var result = _cleaner.Clean("https://example.com/path?q=clipboard");

        Assert.False(result.WasChanged);
    }
}
