using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using SafeClip.Interop;
using SafeClip.Models;

namespace SafeClip.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x5343;
    private HwndSource? _source;
    private IntPtr _handle;
    private bool _registered;

    public event EventHandler? Pressed;

    public void Attach(Window window)
    {
        _handle = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(_handle);
        _source?.AddHook(WndProc);
    }

    public bool TryRegister(AppSettings settings, out string? error)
    {
        error = null;
        Unregister();

        if (!Enum.TryParse<Key>(settings.HotkeyKey, ignoreCase: true, out var key))
        {
            error = "The configured hotkey key is invalid.";
            return false;
        }

        var modifiers = ParseModifiers(settings.HotkeyModifiers) | NativeMethods.ModNoRepeat;
        var virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        _registered = NativeMethods.RegisterHotKey(_handle, HotkeyId, modifiers, virtualKey);

        if (!_registered)
        {
            error = new Win32Exception().Message;
        }

        return _registered;
    }

    public void Dispose()
    {
        Unregister();
        _source?.RemoveHook(WndProc);
        _source = null;
    }

    private void Unregister()
    {
        if (_registered && _handle != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_handle, HotkeyId);
            _registered = false;
        }
    }

    private IntPtr WndProc(
        IntPtr hwnd,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        if (message == NativeMethods.WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    private static uint ParseModifiers(string value)
    {
        var modifiers = 0u;
        foreach (var part in value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            modifiers |= part.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => NativeMethods.ModControl,
                "SHIFT" => NativeMethods.ModShift,
                "ALT" => NativeMethods.ModAlt,
                _ => 0
            };
        }

        return modifiers;
    }
}
