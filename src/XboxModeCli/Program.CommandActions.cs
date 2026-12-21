using System.CommandLine;
using System.Diagnostics;
using Windows.Win32;

namespace MrCapitalQ.XboxModeCli;

internal static class CommandActions
{
    public static async Task<int> SetXboxModeActionAsync(ParseResult parseResult,
        bool isActive,
        CancellationToken cancellationToken)
    {
        cancellationToken = await CreateMultiInstanceCancellationAsync(cancellationToken);

        Console.WriteLine($"{(isActive ? "Activating" : "Deactivating")} XBOX mode...");

        if (!XboxModeInterop.IsSupported)
        {
            Console.WriteLine("XBOX mode is not supported on this system.");
            return 1;
        }

        if (!XboxModeInterop.CanSet)
        {
            Console.WriteLine("XBOX mode cannot be activated or deactivated.");
            return 1;
        }

        if (isActive == XboxModeInterop.IsActive)
        {
            Console.WriteLine($"XBOX mode is already {(isActive ? "activated" : "deactivated")}. No action needed.");
            return 0;
        }

        if (parseResult.GetValue(CommandOptions.WaitForSessionUnlockOption) is { } timeoutSeconds)
        {
            Console.WriteLine("Checking if session is locked.");
            var timeout = TimeSpan.FromSeconds(timeoutSeconds);

            try
            {
                await SessionHelper.UnlockedAsync(timeout, cancellationToken);
            }
            catch (TimeoutException)
            {
                Console.WriteLine($"Wait for session to unlock timed out after {timeout}. Giving up.");
                return 1;
            }
        }

        var isSuccessful = await XboxModeHelper.SetXboxModeAsync(isActive, cancellationToken);

        if (!isSuccessful)
            return 1;

        var postCommandTasks = new List<Task>();

        if (isActive && parseResult.GetValue(CommandOptions.MovePointerOption) is { } movePointerDelaySeconds)
        {
            var movePointerDelay = TimeSpan.FromSeconds(movePointerDelaySeconds);
            postCommandTasks.Add(ExecuteActionWithDelayAsync(() =>
                {
                    Console.WriteLine("Moving mouse pointer offscreen.");
                    PointerHelper.MovePointerToScreenCorner();

                    return Task.CompletedTask;
                },
                movePointerDelay,
                $"Waiting {movePointerDelay} before moving mouse pointer offscreen.",
                cancellationToken));
        }

        if (!isActive && parseResult.GetValue(CommandOptions.ExitXboxAppOption) is { } exitXboxAppDelayMs)
        {
            var exitXboxAppDelay = TimeSpan.FromSeconds(exitXboxAppDelayMs);
            postCommandTasks.Add(ExecuteActionWithDelayAsync(async () =>
                {
                    Console.WriteLine("Closing the XBOX app...");
                    foreach (var windowHandle in await XboxModeHelper.GetXboxAppWindowsAsync(cancellationToken))
                    {
                        PInvoke.PostMessage(new(windowHandle), PInvoke.WM_CLOSE, 0, 0);
                    }
                },
                exitXboxAppDelay,
                $"Waiting {exitXboxAppDelay} before closing the XBOX app.",
                cancellationToken));
        }

        if (parseResult.GetValue(CommandOptions.CloseSettingsAppOption) is { } exitSettingsAppDelaySeconds)
        {
            var exitSettingsAppDelay = TimeSpan.FromSeconds(exitSettingsAppDelaySeconds);
            postCommandTasks.Add(ExecuteActionWithDelayAsync(() =>
                {
                    Console.WriteLine("Closing the Settings app...");
                    foreach (var process in Process.GetProcessesByName("SystemSettings"))
                    {
                        process.Kill();
                    }

                    return Task.CompletedTask;
                },
                exitSettingsAppDelay,
                $"Waiting {exitSettingsAppDelay} before closing the Settings app.",
                cancellationToken));
        }

        await Task.WhenAll(postCommandTasks);

        return 0;
    }

    private static async Task ExecuteActionWithDelayAsync(Func<Task> func,
        TimeSpan delay,
        string delayMessage,
        CancellationToken cancellationToken = default)
    {
        if (delay > TimeSpan.Zero)
        {
            Console.WriteLine(delayMessage);
            await Task.Delay(delay, cancellationToken);
        }

        await func();
    }

    private static async Task<CancellationToken> CreateMultiInstanceCancellationAsync(CancellationToken originalCancellationToken = default)
    {
        try
        {
            var fileName = "XboxModeCli.txt";
            var path = Path.Combine(Path.GetTempPath(), fileName);

            var currentId = Guid.NewGuid().ToString();
            var cts = CancellationTokenSource.CreateLinkedTokenSource(originalCancellationToken);

            var watcher = new FileSystemWatcher(Path.GetTempPath(), fileName);
            watcher.Changed += async (s, e) =>
            {
                if (currentId == await File.ReadAllTextAsync(path, originalCancellationToken))
                    return;

                Console.WriteLine("Another instance has started execution. Cancelling current execution.");
                cts.Cancel();
                watcher?.Dispose();
                watcher = null;
            };

            await File.WriteAllTextAsync(path, currentId, originalCancellationToken);

            watcher.EnableRaisingEvents = true;

            return cts.Token;
        }
        catch (Exception)
        {
            Console.WriteLine("Failed to ensure single instance execution and cannot continue.");
            throw;
        }
    }
}
