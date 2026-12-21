using System.Drawing;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MrCapitalQ.XboxModeCli;

internal static class PointerHelper
{
    public static void MovePointerToScreenCorner()
    {
        // Guard is needed for SetProcessDpiAwarenessContext call.
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
            return;

        _ = PInvoke.SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        var width = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSCREEN);
        var height = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSCREEN);

        if (width <= 0 || height <= 0)
        {
            Console.WriteLine("Unable to determine the size of the primary monitor. The mouse pointer was not moved.");
            return;
        }

        var point = new Point(width - 1, height - 1);

        // SetPhysicalCursorPos is used instead of SetCursorPos so the coordinates are never scaled by DPI
        // virtualization on mixed scale, multi-monitor setups.
        if (!PInvoke.SetPhysicalCursorPos(point.X, point.Y))
            Console.WriteLine($"Failed to move the mouse pointer to ({point.X}, {point.Y}). Win32Error: {Marshal.GetLastWin32Error()}");
    }
}
