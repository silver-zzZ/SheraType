namespace SheraType.App.Services;

internal sealed class ImeStateWatcher
{
    public bool IsComposing()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;

        var context = NativeMethods.ImmGetContext(hwnd);
        if (context == IntPtr.Zero) return false;
        try
        {
            return NativeMethods.ImmGetCompositionString(context, NativeMethods.GCS_COMPSTR, null, 0) > 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            NativeMethods.ImmReleaseContext(hwnd, context);
        }
    }
}
