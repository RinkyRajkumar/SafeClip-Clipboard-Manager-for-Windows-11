using SafeClip.Models;
using SafeClip.Services;

namespace SafeClip.Tests;

public sealed class RiskScannerServiceTests
{
    private readonly RiskScannerService _scanner = new();

    [Fact]
    public void Scan_NormalText_IsSafe()
    {
        var result = _scanner.Scan("Meeting notes for Friday.");

        Assert.Equal(RiskLevel.Safe, result.Level);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Scan_RecursiveDelete_IsCritical()
    {
        var result = _scanner.Scan("sudo rm -rf /");

        Assert.Equal(RiskLevel.Critical, result.Level);
        Assert.Contains(result.Matches, match => match.PatternId == "rm-rf");
    }

    [Fact]
    public void Scan_EncodedPowerShell_IsHigh()
    {
        var result = _scanner.Scan("powershell.exe -EncodedCommand ZQBjAGgAbwA=");

        Assert.True(result.Level >= RiskLevel.High);
        Assert.Contains(result.Matches, match => match.PatternId == "powershell-encoded");
    }

    [Fact]
    public void Scan_HiddenUnicode_IsHigh()
    {
        var result = _scanner.Scan("invoice.txt\u202Egpj.exe");

        Assert.Equal(RiskLevel.High, result.Level);
        Assert.Contains(result.Matches, match => match.PatternId == "hidden-unicode");
    }

    [Fact]
    public void Scan_IgnoredPattern_SuppressesMatch()
    {
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "shutdown" };

        var result = _scanner.Scan("shutdown /s /t 0", ignored);

        Assert.DoesNotContain(result.Matches, match => match.PatternId == "shutdown");
    }
}
