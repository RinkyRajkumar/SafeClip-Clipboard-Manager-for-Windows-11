using System.ComponentModel;
using System.Windows;

namespace SafeClip;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized)
            {
                Hide();
            }
        };
    }

    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs eventArgs)
    {
        if (!AllowClose)
        {
            eventArgs.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(eventArgs);
    }
}
