using System.Text.Json;

namespace SafeClip.Models;

public sealed class ClipItem
{
    public long Id { get; set; }
    public ContentType ContentType { get; set; }
    public string TextContent { get; set; } = string.Empty;
    public string? HtmlContent { get; set; }
    public string? FilePaths { get; set; }
    public string? ImagePath { get; set; }
    public string? SourceApp { get; set; }
    public string? Title { get; set; }
    public string Hash { get; set; } = string.Empty;
    public RiskLevel RiskLevel { get; set; }
    public string RiskReasons { get; set; } = "[]";
    public bool IsPinned { get; set; }
    public bool IsFavorite { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public int UseCount { get; set; }

    public string Preview
    {
        get
        {
            var value = TextContent.Replace("\r", " ").Replace("\n", " ").Trim();
            return value.Length <= 180 ? value : string.Concat(value.AsSpan(0, 180), "...");
        }
    }

    public string CreatedDisplay => CreatedAt.ToLocalTime().ToString("g");
    public string RiskDisplay => RiskLevel.ToString();
    public string TypeDisplay => ContentType.ToString();

    public IReadOnlyList<string> RiskReasonList
    {
        get
        {
            try
            {
                return JsonSerializer.Deserialize<List<string>>(RiskReasons) ?? [];
            }
            catch (JsonException)
            {
                return [];
            }
        }
    }
}
