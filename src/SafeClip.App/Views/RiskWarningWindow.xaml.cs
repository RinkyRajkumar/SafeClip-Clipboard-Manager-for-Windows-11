using System.Windows;
using SafeClip.Models;

namespace SafeClip.Views;

public enum RiskWarningDecision
{
    Keep,
    Delete,
    CopyCleaned,
    IgnorePatterns
}

public partial class RiskWarningWindow : Window
{
    public RiskWarningWindow(ClipItem clip, RiskScanResult scan, UrlCleanResult? cleanedUrl)
    {
        InitializeComponent();
        DataContext = new
        {
            RiskLevel = scan.Level,
            scan.Reasons,
            scan.RecommendedAction,
            Preview = clip.TextContent.Length <= 1200
                ? clip.TextContent
                : string.Concat(clip.TextContent.AsSpan(0, 1200), "..."),
            HasCleanedUrl = cleanedUrl?.WasChanged == true
        };
    }

    public RiskWarningDecision Decision { get; private set; } = RiskWarningDecision.Keep;

    private void KeepOnClick(object sender, RoutedEventArgs eventArgs) => Finish(RiskWarningDecision.Keep);
    private void DeleteOnClick(object sender, RoutedEventArgs eventArgs) => Finish(RiskWarningDecision.Delete);
    private void CopyCleanedOnClick(object sender, RoutedEventArgs eventArgs) => Finish(RiskWarningDecision.CopyCleaned);
    private void IgnoreOnClick(object sender, RoutedEventArgs eventArgs) => Finish(RiskWarningDecision.IgnorePatterns);

    private void Finish(RiskWarningDecision decision)
    {
        Decision = decision;
        DialogResult = true;
    }
}
