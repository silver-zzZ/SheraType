using System.Windows.Interop;

namespace SheraType.App.Services;

internal sealed class HotkeyService : IDisposable
{
    private const int SearchHotkeyId = 0x5157;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private Action? _onSearch;
    private bool _registered;

    public void Register(WindowInteropHelper helper, Action onSearch)
    {
        _hwnd = helper.Handle;
        _onSearch = onSearch;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);

        // Win+/ is the default SheraType search bar shortcut.
        _registered = NativeMethods.RegisterHotKey(_hwnd, SearchHotkeyId, NativeMethods.MOD_WIN, NativeMethods.VK_OEM_2);
        if (!_registered)
        {
            // Fallback: Ctrl+Alt+/ for environments where Win+/ is reserved.
            _registered = NativeMethods.RegisterHotKey(_hwnd, SearchHotkeyId, NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_OEM_2);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == SearchHotkeyId)
        {
            handled = true;
            _onSearch?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_registered && _hwnd != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_hwnd, SearchHotkeyId);
        }
        _source?.RemoveHook(WndProc);
    }
}
