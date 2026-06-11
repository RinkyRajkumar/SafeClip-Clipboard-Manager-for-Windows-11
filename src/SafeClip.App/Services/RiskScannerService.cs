using System.Text.RegularExpressions;
using SafeClip.Models;

namespace SafeClip.Services;

public sealed partial class RiskScannerService
{
    private sealed record Rule(
        string Id,
        Regex Pattern,
        RiskLevel Level,
        string Reason);

    private static readonly IReadOnlyList<Rule> Rules =
    [
        Create("rm-rf", @"(?im)(?:^|\s)(?:sudo\s+)?rm\s+-[a-z]*r[a-z]*f[a-z]*\s+(?:/|\*|~)", RiskLevel.Critical, "Destructive recursive file deletion command"),
        Create("sudo-rm", @"(?im)\bsudo\s+rm\b", RiskLevel.High, "Elevated file deletion command"),
        Create("windows-del", @"(?im)\bdel\s+/f(?:\s+/s)?(?:\s+/q)?\b", RiskLevel.Critical, "Forced recursive Windows deletion command"),
        Create("format-drive", @"(?im)\bformat\s+[a-z]:", RiskLevel.Critical, "Drive formatting command"),
        Create("shutdown", @"(?im)\bshutdown(?:\.exe)?\s+/s\b", RiskLevel.High, "System shutdown command"),
        Create("powershell-encoded", @"(?im)\b(?:powershell|pwsh)(?:\.exe)?\b[^\r\n]*(?:-enc|-encodedcommand)\b", RiskLevel.High, "Encoded PowerShell command"),
        Create("base64-decode", @"(?im)\bFromBase64String\s*\(", RiskLevel.High, "Base64 decoding commonly used for obfuscated scripts"),
        Create("invoke-webrequest", @"(?im)\bInvoke-WebRequest\b", RiskLevel.Medium, "PowerShell network download command"),
        Create("iwr", @"(?im)(?:^|[\s;&|])iwr(?:\s|$)", RiskLevel.Medium, "PowerShell download alias"),
        Create("curl", @"(?im)(?:^|[\s;&|])curl(?:\.exe)?(?:\s|$)", RiskLevel.Low, "Command-line network download"),
        Create("wget", @"(?im)(?:^|[\s;&|])wget(?:\.exe)?(?:\s|$)", RiskLevel.Low, "Command-line network download"),
        Create("start-process", @"(?im)\bStart-Process\b", RiskLevel.Medium, "PowerShell process launch"),
        Create("reg-add", @"(?im)\breg(?:\.exe)?\s+add\b", RiskLevel.High, "Registry modification command"),
        Create("scheduled-task", @"(?im)\bschtasks(?:\.exe)?\b", RiskLevel.High, "Scheduled task modification command"),
        Create("download-execute", @"(?im)(?:https?://\S+).*(?:\||;|&&).*(?:powershell|pwsh|cmd|bash|sh)\b|(?:curl|wget|iwr|Invoke-WebRequest).*(?:\||;|&&).*(?:iex|Invoke-Expression|powershell|pwsh|cmd|bash|sh)\b", RiskLevel.Critical, "Downloaded content appears to be executed"),
        Create("command-chain", @"(?im)\b(?:powershell|pwsh|cmd|bash|sh|sudo|rm|del|reg|schtasks|curl|wget|iwr)\b[^\r\n]*(?:&&|;|\|)", RiskLevel.Medium, "Multiple shell commands are chained together"),
        Create("invoke-expression", @"(?im)\b(?:Invoke-Expression|iex)\b", RiskLevel.High, "Dynamic PowerShell expression execution")
    ];

    public RiskScanResult Scan(string text, IReadOnlySet<string>? ignoredPatterns = null)
    {
        var matches = new List<RiskMatch>();

        foreach (var rule in Rules)
        {
            if (ignoredPatterns?.Contains(rule.Id) == true || !rule.Pattern.IsMatch(text))
            {
                continue;
            }

            matches.Add(new RiskMatch(rule.Id, rule.Reason, rule.Level));
        }

        if (HiddenUnicodeRegex().IsMatch(text) && ignoredPatterns?.Contains("hidden-unicode") != true)
        {
            matches.Add(new RiskMatch(
                "hidden-unicode",
                "Contains hidden or bidirectional Unicode control characters",
                RiskLevel.High));
        }

        var level = matches.Count == 0 ? RiskLevel.Safe : matches.Max(match => match.Level);
        var reasons = matches.Select(match => match.Reason).Distinct(StringComparer.Ordinal).ToArray();
        var action = level switch
        {
            RiskLevel.Safe => "No special action is needed.",
            RiskLevel.Low => "Review the command before pasting.",
            RiskLevel.Medium => "Verify the source and inspect every command before running it.",
            RiskLevel.High => "Do not run this content unless you fully understand and trust it.",
            RiskLevel.Critical => "Delete this clip unless you intentionally copied a destructive command.",
            _ => "Review this content."
        };

        return new RiskScanResult(level, reasons, matches, action);
    }

    private static Rule Create(string id, string pattern, RiskLevel level, string reason) =>
        new(id, new Regex(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant), level, reason);

    [GeneratedRegex("[\\u200B-\\u200F\\u202A-\\u202E\\u2060\\u2066-\\u2069\\uFEFF]", RegexOptions.CultureInvariant)]
    private static partial Regex HiddenUnicodeRegex();
}
