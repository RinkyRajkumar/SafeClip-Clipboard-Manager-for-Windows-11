using System.Collections.Specialized;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using SafeClip.Interop;
using SafeClip.Models;

namespace SafeClip.Services;

public sealed class ClipboardMonitorService : IDisposable
{
    private readonly DispatcherTimer _debounceTimer;
    private HwndSource? _source;
    private IntPtr _windowHandle;
    private string? _selfWriteHash;
    private DateTime _selfWriteExpiresAt;
    private bool _disposed;

    public ClipboardMonitorService()
    {
        _debounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _debounceTimer.Tick += DebounceTimerOnTick;
    }

    public event EventHandler<ClipboardPayload>? ClipboardCaptured;
    public event EventHandler<string>? ClipboardReadFailed;

    public bool IsListening { get; private set; }

    public bool Start(Window window)
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(ClipboardMonitorService));
        }

        _windowHandle = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(_windowHandle);
        _source?.AddHook(WndProc);
        IsListening = NativeMethods.AddClipboardFormatListener(_windowHandle);
        return IsListening;
    }

    public void SetEnabled(bool enabled)
    {
        if (_windowHandle == IntPtr.Zero || enabled == IsListening)
        {
            return;
        }

        IsListening = enabled
            ? NativeMethods.AddClipboardFormatListener(_windowHandle)
            : !NativeMethods.RemoveClipboardFormatListener(_windowHandle) && IsListening;
    }

    public async Task<bool> SetTextAsync(string text)
    {
        _selfWriteHash = ContentHashService.Compute(text);
        _selfWriteExpiresAt = DateTime.UtcNow.AddSeconds(2);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(
                    () => Clipboard.SetText(text, TextDataFormat.UnicodeText));
                return true;
            }
            catch (System.Runtime.InteropServices.COMException) when (attempt < 4)
            {
                await Task.Delay(40 * (attempt + 1));
            }
        }

        ClipboardReadFailed?.Invoke(this, "The clipboard is currently locked by another application.");
        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debounceTimer.Stop();
        if (_windowHandle != IntPtr.Zero && IsListening)
        {
            NativeMethods.RemoveClipboardFormatListener(_windowHandle);
        }

        _source?.RemoveHook(WndProc);
        _source = null;
    }

    private IntPtr WndProc(
        IntPtr hwnd,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        if (message == NativeMethods.WmClipboardUpdate && IsListening)
        {
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        return IntPtr.Zero;
    }

    private async void DebounceTimerOnTick(object? sender, EventArgs eventArgs)
    {
        _debounceTimer.Stop();
        var payload = await ReadClipboardAsync();
        if (payload is null || string.IsNullOrWhiteSpace(payload.Text))
        {
            return;
        }

        var hash = ContentHashService.Compute(payload.Text);
        if (DateTime.UtcNow <= _selfWriteExpiresAt &&
            string.Equals(hash, _selfWriteHash, StringComparison.Ordinal))
        {
            return;
        }

        ClipboardCaptured?.Invoke(this, payload);
    }

    private async Task<ClipboardPayload?> ReadClipboardAsync()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                return await System.Windows.Application.Current.Dispatcher.InvokeAsync(ReadClipboard);
            }
            catch (System.Runtime.InteropServices.COMException) when (attempt < 4)
            {
                await Task.Delay(35 * (attempt + 1));
            }
            catch (Exception exception) when (
                exception is not OutOfMemoryException and
                not StackOverflowException)
            {
                ClipboardReadFailed?.Invoke(this, "SafeClip could not read this clipboard format.");
                return null;
            }
        }

        ClipboardReadFailed?.Invoke(this, "The clipboard is currently locked by another application.");
        return null;
    }

    private static ClipboardPayload? ReadClipboard()
    {
        string text;
        string? html = null;
        var files = new List<string>();

        if (Clipboard.ContainsFileDropList())
        {
            StringCollection paths = Clipboard.GetFileDropList();
            files.AddRange(paths.Cast<string>());
            text = string.Join(Environment.NewLine, files);
        }
        else if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
        {
            text = Clipboard.GetText(TextDataFormat.UnicodeText);
        }
        else if (Clipboard.ContainsText(TextDataFormat.Text))
        {
            text = Clipboard.GetText(TextDataFormat.Text);
        }
        else
        {
            return null;
        }

        if (Clipboard.ContainsText(TextDataFormat.Html))
        {
            html = Clipboard.GetText(TextDataFormat.Html);
        }

        return new ClipboardPayload(text, html, files);
    }
}
