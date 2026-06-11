using System.Security.Cryptography;
using System.Text;

namespace SafeClip.Services;

public static class ContentHashService
{
    public static string Normalize(string content) =>
        content.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Trim()
            .Normalize(NormalizationForm.FormC);

    public static string Compute(string content)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(content)));
        return Convert.ToHexString(bytes);
    }
}
