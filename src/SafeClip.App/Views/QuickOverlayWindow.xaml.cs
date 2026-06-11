using System.Windows;
using System.Windows.Input;
using SafeClip.Models;
using SafeClip.ViewModels;

namespace SafeClip.Views;

public partial class QuickOverlayWindow : Window
{
    private readonly MainViewModel _viewModel;

    public QuickOverlayWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public void ShowOverlay()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2);
        Top = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2);
        Show();
        Activate();
        OverlayList.SelectedItem = _viewModel.SelectedClip ?? _viewModel.Clips.FirstOrDefault();
        OverlayList.Focus();
    }

    private async void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs eventArgs)
    {
        if (eventArgs.Key == Key.Escape)
        {
            Hide();
            eventArgs.Handled = true;
            return;
        }

        if (eventArgs.Key == Key.Enter && OverlayList.SelectedItem is ClipItem clip)
        {
            await _viewModel.CopyClipAsync(clip);
            Hide();
            eventArgs.Handled = true;
        }
    }

    private void OnDeactivated(object? sender, EventArgs eventArgs) => Hide();
}
