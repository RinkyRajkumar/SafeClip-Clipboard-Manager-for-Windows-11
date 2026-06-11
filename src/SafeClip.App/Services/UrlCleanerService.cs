using System.Text.RegularExpressions;
using SafeClip.Models;

namespace SafeClip.Services;

public sealed partial class UrlCleanerService
{
    private static readonly HashSet<string> TrackingParameters = new(StringComparer.OrdinalIgnoreCase)
    {
        "utm_source",
        "utm_medium",
        "utm_campaign",
        "utm_term",
        "utm_content",
        "fbclid",
        "gclid",
        "mc_cid",
        "mc_eid",
        "igshid",
        "si",
        "spm",
        "ref"
    };

    public UrlCleanResult? CleanFirst(string text)
    {
        var match = UrlRegex().Match(text);
        return match.Success ? Clean(match.Value) : null;
    }

    public string CleanText(string text) =>
        UrlRegex().Replace(text, match => Clean(match.Value).CleanedUrl);

    public UrlCleanResult Clean(string url)
    {
        var trailing = string.Empty;
        while (url.Length > 0 && ".,;:!?)]}".Contains(url[^1]))
        {
            trailing = url[^1] + trailing;
            url = url[..^1];
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return new UrlCleanResult(url + trailing, url + trailing);
        }

        var kept = new List<string>();
        var query = uri.Query.TrimStart('?');

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separatorIndex = pair.IndexOf('=');
            var rawName = separatorIndex >= 0 ? pair[..separatorIndex] : pair;
            var name = Uri.UnescapeDataString(rawName.Replace("+", " ", StringComparison.Ordinal));
            if (!TrackingParameters.Contains(name))
            {
                kept.Add(pair);
            }
        }

        var builder = new UriBuilder(uri)
        {
            Query = string.Join("&", kept)
        };

        return new UrlCleanResult(url + trailing, builder.Uri.AbsoluteUri + trailing);
    }

    public bool ContainsUrl(string text) => UrlRegex().IsMatch(text);

    [GeneratedRegex(@"https?://[^\s<>""']+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlRegex();
}
