
using System.Runtime.InteropServices;

namespace MrCapitalQ.XboxModeCli;

internal static partial class XboxModeInterop
{
    private const string LibraryName = "api-ms-win-gaming-experience-l1-1-0.dll";

    public static bool IsSupported => SafeCall(() => IsGamingFullScreenExperienceSupported() != 0);

    public static bool CanSet => SafeCall(() => CanSetGamingFullScreenExperience() != 0);

    public static bool IsActive => SafeCall(() => IsGamingFullScreenExperienceActive() != 0);

    // Return value only indicates whether the call was successful, not whether the mode was actually set.
    // Check IsActive() afterwards to confirm mode has changed.
    public static bool Set(bool isActive) => SafeCall(() => SetGamingFullScreenExperience(isActive ? 1 : 0) == 0);

    private static bool SafeCall(Func<bool> func)
    {
        try
        {
            return func();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [LibraryImport(LibraryName)]
    private static partial int IsGamingFullScreenExperienceSupported();

    [LibraryImport(LibraryName)]
    private static partial int CanSetGamingFullScreenExperience();

    [LibraryImport(LibraryName)]
    private static partial int IsGamingFullScreenExperienceActive();

    [LibraryImport(LibraryName)]
    private static partial int SetGamingFullScreenExperience(int enabled);
}
