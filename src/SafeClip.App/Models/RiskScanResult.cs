namespace SafeClip.Models;

public sealed record RiskMatch(string PatternId, string Reason, RiskLevel Level);

public sealed record RiskScanResult(
    RiskLevel Level,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<RiskMatch> Matches,
    string RecommendedAction);

public sealed record SensitiveDataResult(bool IsSensitive, string? Category, string? Reason);

public sealed record UrlCleanResult(string OriginalUrl, string CleanedUrl)
{
    public bool WasChanged => !string.Equals(OriginalUrl, CleanedUrl, StringComparison.Ordinal);
}
