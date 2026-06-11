using SafeClip.Services;

namespace SafeClip.Tests;

public sealed class SensitiveDataDetectorTests
{
    private readonly SensitiveDataDetector _detector = new();

    [Theory]
    [InlineData("Authorization: Bearer abcdefghijklmnopqrstuvwxyz123456")]
    [InlineData("sk-proj-abcdefghijklmnopqrstuvwxyz1234567890")]
    [InlineData("ghp_abcdefghijklmnopqrstuvwxyz1234567890")]
    [InlineData("password=correct-horse-battery-staple")]
    [InlineData("OTP code: 482193")]
    [InlineData("-----BEGIN PRIVATE KEY-----\nsecret\n-----END PRIVATE KEY-----")]
    public void Detect_KnownSecretFormats_AreSensitive(string value)
    {
        var result = _detector.Detect(value);

        Assert.True(result.IsSensitive);
        Assert.NotNull(result.Category);
    }

    [Fact]
    public void Detect_ValidCreditCardChecksum_IsSensitive()
    {
        var result = _detector.Detect("4111 1111 1111 1111");

        Assert.True(result.IsSensitive);
        Assert.Equal("Payment card", result.Category);
    }

    [Theory]
    [InlineData("Order 123456 ships tomorrow")]
    [InlineData("https://example.com/docs?chapter=4")]
    [InlineData("Use password managers for better security")]
    public void Detect_OrdinaryContent_IsNotSensitive(string value)
    {
        Assert.False(_detector.Detect(value).IsSensitive);
    }
}
