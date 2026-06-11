using System.Text.RegularExpressions;
using SafeClip.Models;

namespace SafeClip.Services;

public sealed partial class SensitiveDataDetector
{
    public SensitiveDataResult Detect(string text)
    {
        if (PrivateKeyRegex().IsMatch(text))
        {
            return Sensitive("Private key", "A private key block was detected.");
        }

        if (AuthorizationRegex().IsMatch(text))
        {
            return Sensitive("Authorization token", "An authorization or bearer token was detected.");
        }

        if (OpenAiKeyRegex().IsMatch(text))
        {
            return Sensitive("API key", "An OpenAI-style secret key was detected.");
        }

        if (GitHubTokenRegex().IsMatch(text))
        {
            return Sensitive("GitHub token", "A GitHub access token was detected.");
        }

        if (JwtRegex().IsMatch(text))
        {
            return Sensitive("JWT", "A JSON Web Token was detected.");
        }

        if (PasswordAssignmentRegex().IsMatch(text))
        {
            return Sensitive("Password", "A password assignment was detected.");
        }

        if (ApiKeyAssignmentRegex().IsMatch(text))
        {
            return Sensitive("API key", "An API key or client secret assignment was detected.");
        }

        if (OtpRegex().IsMatch(text))
        {
            return Sensitive("One-time code", "A one-time verification code was detected.");
        }

        if (ContainsCreditCardNumber(text))
        {
            return Sensitive("Payment card", "A credit-card-like number passed checksum validation.");
        }

        return new SensitiveDataResult(false, null, null);
    }

    private static SensitiveDataResult Sensitive(string category, string reason) =>
        new(true, category, reason);

    private static bool ContainsCreditCardNumber(string text)
    {
        foreach (Match match in CardCandidateRegex().Matches(text))
        {
            var digits = new string(match.Value.Where(char.IsDigit).ToArray());
            if (digits.Length is >= 13 and <= 19 && PassesLuhn(digits))
            {
                return true;
            }
        }

        return false;
    }

    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        var alternate = false;

        for (var index = digits.Length - 1; index >= 0; index--)
        {
            var value = digits[index] - '0';
            if (alternate)
            {
                value *= 2;
                if (value > 9)
                {
                    value -= 9;
                }
            }

            sum += value;
            alternate = !alternate;
        }

        return sum % 10 == 0;
    }

    [GeneratedRegex(@"-----BEGIN (?:RSA |EC |OPENSSH |DSA )?PRIVATE KEY-----", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PrivateKeyRegex();

    [GeneratedRegex(@"\b(?:Authorization\s*:\s*(?:Basic|Bearer)|Bearer)\s+[A-Za-z0-9._~+/=-]{12,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AuthorizationRegex();

    [GeneratedRegex(@"\bsk-(?:proj-)?[A-Za-z0-9_-]{20,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex OpenAiKeyRegex();

    [GeneratedRegex(@"\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,})\b", RegexOptions.CultureInvariant)]
    private static partial Regex GitHubTokenRegex();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"\b(?:password|passwd|pwd)\s*[:=]\s*['""]?\S{4,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PasswordAssignmentRegex();

    [GeneratedRegex(@"\b(?:api[_-]?key|client[_-]?secret|access[_-]?token|secret[_-]?key)\s*[:=]\s*['""]?[A-Za-z0-9_./+=-]{12,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ApiKeyAssignmentRegex();

    [GeneratedRegex(@"\b(?:otp|one[- ]time(?: password| code)?|verification code|2fa code|security code)\D{0,12}(\d{4,8})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtpRegex();

    [GeneratedRegex(@"(?<!\d)(?:\d[ -]?){12,18}\d(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex CardCandidateRegex();
}
