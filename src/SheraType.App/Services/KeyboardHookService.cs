using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using SheraType.Core.Models;
using SheraType.Core.Settings;
using SheraType.Core.Text;

namespace SheraType.App.Services;

internal sealed class KeyboardHookService : IDisposable
{
    private readonly Func<IReadOnlyList<Snippet>> _snippets;
    private readonly Func<AppSettings> _settings;
    private readonly Action<Snippet, string> _onTrigger;
    private readonly TriggerMatcher _matcher = new();
    private readonly StringBuilder _buffer = new();
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private IntPtr _hook;
    private bool _disposed;

    public KeyboardHookService(Func<IReadOnlyList<Snippet>> snippets, Func<AppSettings> settings, Action<Snippet, string> onTrigger)
    {
        _snippets = snippets;
        _settings = settings;
        _onTrigger = onTrigger;
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hook != IntPtr.Zero) return;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        _hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WH_KEYBOARD_LL,
            _proc,
            NativeMethods.GetModuleHandle(curModule?.ModuleName),
            0);
    }

    public void Stop()
    {
        if (_hook == IntPtr.Zero) return;
        NativeMethods.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0 || (wParam != NativeMethods.WM_KEYDOWN && wParam != NativeMethods.WM_SYSKEYDOWN))
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        if ((info.flags & NativeMethods.LLKHF_INJECTED) != 0)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var settings = _settings();
        if (!settings.IsExpansionEnabled || IsIgnoredForeground(settings))
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var vk = (int)info.vkCode;
        if (vk is NativeMethods.VK_CONTROL or NativeMethods.VK_MENU or NativeMethods.VK_LWIN or NativeMethods.VK_RWIN)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var modifierDown = IsKeyDown(NativeMethods.VK_CONTROL)
            || IsKeyDown(NativeMethods.VK_MENU)
            || IsKeyDown(NativeMethods.VK_LWIN)
            || IsKeyDown(NativeMethods.VK_RWIN);

        if (vk == NativeMethods.VK_ESCAPE)
        {
            _buffer.Clear();
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        if (vk == NativeMethods.VK_BACK)
        {
            if (modifierDown)
            {
                _buffer.Clear();
            }
            else if (_buffer.Length > 0)
            {
                _buffer.Length--;
            }
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        if (modifierDown || IsNavigationOrEditingKey(vk))
        {
            _buffer.Clear();
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var delimiter = GetDelimiterKind(vk);
        if (delimiter is not DelimiterKind.None)
        {
            var match = _matcher.TryMatch(_buffer.ToString(), _snippets());
            if (match is not null && IsSnippetEnabledDelimiter(delimiter, match.Snippet))
            {
                _buffer.Clear();
                _onTrigger(match.Snippet, match.Trigger);
                return new IntPtr(1); // swallow delimiter
            }

            _buffer.Clear();
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var ch = TryTranslateChar(info.vkCode, info.scanCode);
        if (ch is not null && !char.IsControl(ch.Value))
        {
            _buffer.Append(ch.Value);
            if (_buffer.Length > 96)
            {
                _buffer.Remove(0, _buffer.Length - 96);
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private enum DelimiterKind
    {
        None,
        Space,
        Enter,
        Tab
    }

    private static DelimiterKind GetDelimiterKind(int vk)
    {
        return vk switch
        {
            NativeMethods.VK_SPACE => DelimiterKind.Space,
            NativeMethods.VK_RETURN => DelimiterKind.Enter,
            NativeMethods.VK_TAB => DelimiterKind.Tab,
            _ => DelimiterKind.None
        };
    }

    private static bool IsSnippetEnabledDelimiter(DelimiterKind delimiter, Snippet snippet)
    {
        return delimiter switch
        {
            DelimiterKind.Space => snippet.ExpandOnSpace,
            DelimiterKind.Enter => snippet.ExpandOnEnter,
            DelimiterKind.Tab => snippet.ExpandOnTab,
            _ => false
        };
    }

    private static bool IsNavigationOrEditingKey(int vk)
    {
        return vk is NativeMethods.VK_DELETE
            or NativeMethods.VK_LEFT
            or NativeMethods.VK_RIGHT
            or NativeMethods.VK_UP
            or NativeMethods.VK_DOWN
            or NativeMethods.VK_HOME
            or NativeMethods.VK_END
            or NativeMethods.VK_PRIOR
            or NativeMethods.VK_NEXT
            or NativeMethods.VK_PAUSE
            or NativeMethods.VK_CAPITAL;
    }

    private static bool IsKeyDown(int vk)
    {
        return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
    }

    private static bool IsIgnoredForeground(AppSettings settings)
    {
        var process = NativeMethods.GetForegroundProcessName();
        if (string.IsNullOrWhiteSpace(process)) return false;
        return settings.IgnoredProcesses.Any(p => string.Equals(p, process, StringComparison.OrdinalIgnoreCase));
    }

    private static char? TryTranslateChar(uint vkCode, uint scanCode)
    {
        var state = new byte[256];
        if (!NativeMethods.GetKeyboardState(state)) return null;
        var sb = new StringBuilder(8);
        var result = NativeMethods.ToUnicode(vkCode, scanCode, state, sb, sb.Capacity, 0);
        return result == 1 && sb.Length > 0 ? sb[0] : null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        _disposed = true;
    }
}
