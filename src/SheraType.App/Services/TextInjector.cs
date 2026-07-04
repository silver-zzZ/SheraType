using System.Runtime.InteropServices;
using System.Windows;
using SheraType.Core.Settings;

namespace SheraType.App.Services;

internal sealed class TextInjector
{
    public async Task<bool> DeleteAndInjectAsync(int triggerLength, string text, int cursorBackSteps, AppSettings settings)
    {
        if (triggerLength > 0)
        {
            if (!SendVirtualKey(NativeMethods.VK_BACK, triggerLength))
            {
                return false;
            }
            await Task.Delay(30).ConfigureAwait(true);
        }

        return await InjectAsync(text, cursorBackSteps, settings).ConfigureAwait(true);
    }

    public async Task<bool> InjectAsync(string text, int cursorBackSteps, AppSettings settings)
    {
        if (string.IsNullOrEmpty(text)) return true;

        var injected = false;
        if (CanUseDirectUnicode(text, settings.ShortTextSendInputLimit))
        {
            injected = SendUnicodeString(text);
        }
        else
        {
            injected = await PasteViaClipboardAsync(text, settings.ClipboardRestoreDelayMs).ConfigureAwait(true);
        }

        if (!injected)
        {
            return false;
        }

        if (cursorBackSteps > 0)
        {
            await Task.Delay(20).ConfigureAwait(true);
            return SendVirtualKey(NativeMethods.VK_LEFT, cursorBackSteps);
        }

        return true;
    }

    public string? TryGetClipboardText()
    {
        try
        {
            return System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : null;
        }
        catch
        {
            return null;
        }
    }

    private static bool CanUseDirectUnicode(string text, int limit)
    {
        if (text.Length > limit) return false;
        if (text.Contains('\r') || text.Contains('\n') || text.Contains('\t')) return false;
        return true;
    }

    private static async Task<bool> PasteViaClipboardAsync(string text, int restoreDelayMs)
    {
        System.Windows.IDataObject? previous = null;
        try { previous = System.Windows.Clipboard.GetDataObject(); } catch { }

        try
        {
            System.Windows.Clipboard.SetText(text);
        }
        catch
        {
            return false;
        }

        await Task.Delay(35).ConfigureAwait(true);
        var pasted = SendChord(NativeMethods.VK_CONTROL, 0x56); // Ctrl+V
        await Task.Delay(Math.Max(80, restoreDelayMs)).ConfigureAwait(true);

        if (previous is not null)
        {
            try { System.Windows.Clipboard.SetDataObject(previous, true); } catch { }
        }

        return pasted;
    }

    private static bool SendUnicodeString(string text)
    {
        var inputs = new List<NativeMethods.INPUT>(text.Length * 2);
        foreach (var ch in text)
        {
            inputs.Add(CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wScan = ch, dwFlags = NativeMethods.KEYEVENTF_UNICODE }));
            inputs.Add(CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wScan = ch, dwFlags = NativeMethods.KEYEVENTF_UNICODE | NativeMethods.KEYEVENTF_KEYUP }));
        }

        return SendInputs(inputs);
    }

    private static bool SendVirtualKey(int vk, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var inputs = new[]
            {
                CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wVk = (ushort)vk }),
                CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wVk = (ushort)vk, dwFlags = NativeMethods.KEYEVENTF_KEYUP })
            };
            if (!SendInputs(inputs))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SendChord(int modifierVk, int keyVk)
    {
        var inputs = new[]
        {
            CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wVk = (ushort)modifierVk }),
            CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wVk = (ushort)keyVk }),
            CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wVk = (ushort)keyVk, dwFlags = NativeMethods.KEYEVENTF_KEYUP }),
            CreateKeyboardInput(new NativeMethods.KEYBDINPUT { wVk = (ushort)modifierVk, dwFlags = NativeMethods.KEYEVENTF_KEYUP })
        };
        return SendInputs(inputs);
    }

    private static NativeMethods.INPUT CreateKeyboardInput(NativeMethods.KEYBDINPUT keyboardInput)
    {
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.INPUTUNION { ki = keyboardInput }
        };
    }

    private static bool SendInputs(IReadOnlyCollection<NativeMethods.INPUT> inputs)
    {
        if (inputs.Count == 0) return true;
        var sent = NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>());
        return sent == inputs.Count;
    }
}
