using SafeClip.Services;

namespace SafeClip.Tests;

public sealed class ContentHashServiceTests
{
    [Fact]
    public void Compute_NormalizesLineEndingsAndOuterWhitespace()
    {
        var windows = ContentHashService.Compute("  first\r\nsecond\r\n");
        var unix = ContentHashService.Compute("first\nsecond");

        Assert.Equal(windows, unix);
    }

    [Fact]
    public void Compute_PreservesMeaningfulCase()
    {
        Assert.NotEqual(
            ContentHashService.Compute("SafeClip"),
            ContentHashService.Compute("safeclip"));
    }
}
