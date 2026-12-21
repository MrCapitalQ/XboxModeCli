using System.Diagnostics;
using Windows.Win32;

namespace MrCapitalQ.XboxModeCli;

internal class XboxModeHelper
{
    // XboxPcApp is the process name of the original UWP-based XBOX app when XBOX mode was introduced.
    // XboxPcAppCE is the process name of the new webview-based XBOX app experience replacing the previous version.
    private static readonly HashSet<string> s_xboxProcessNames = ["XboxPcApp", "XboxPcAppCE"];

    public static async Task<bool> SetXboxModeAsync(bool isActive, CancellationToken cancellationToken = default)
    {
        if (XboxModeInterop.IsActive == isActive)
        {
            Console.WriteLine($"XBOX mode is already {(isActive ? "activated" : "deactivated")}. No action needed.");
            return true;
        }

        var maxAttempts = 5;
        var attempt = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            Console.WriteLine($"{(isActive ? "Activating" : "Deactivating")} XBOX mode (attempt {attempt + 1} of {maxAttempts}).");
            XboxModeInterop.Set(isActive);

            await Task.Delay(250, cancellationToken);

            if (XboxModeInterop.IsActive == isActive)
            {
                Console.WriteLine($"XBOX mode {(isActive ? "activated" : "deactivated")}.");
                return true;
            }
            else if (++attempt < maxAttempts)
                Console.WriteLine($"Attempt {attempt} of {maxAttempts} failed. Trying again.");
            else
                break;
        }

        Console.WriteLine($"XBOX mode failed to {(isActive ? "activate" : "deactivate")} after {maxAttempts} attempts.");
        return false;
    }

    public static async Task<IEnumerable<nint>> GetXboxAppWindowsAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<nint>();

        foreach (var processName in s_xboxProcessNames)
        {
            // The main UI window of the XBOX app can be either the main window of the process or a window presented by the
            // ApplicationFrameHost process but should always relate back to the XboxPcApp process.
            foreach (var process in Process.GetProcessesByName(processName))
            {
                // Get all top-level windows and check if any of them are related to the XboxPcApp process and are in
                // full-screen mode by comparing the size.
                var windows = await WindowHelper.GetTopLevelWindowIdsAsync(cancellationToken);
                foreach (var windowHandle in windows)
                {
                    if (!await WindowHelper.IsWindowRelatedToProcessAsync(windowHandle, process, cancellationToken)
                        || !PInvoke.IsWindowVisible(new(windowHandle)))
                        continue;

                    result.Add(windowHandle);
                }
            }
        }

        return result.AsReadOnly();
    }
}
