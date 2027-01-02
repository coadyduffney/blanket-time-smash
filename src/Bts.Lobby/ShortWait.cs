using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Bts.Lobby;

/// <summary>
/// Waits for an event, but only a few milliseconds. Windows rounds such waits up to 16 ms in a program without a
/// window, unless they use a special timer. Other systems do not.
/// </summary>
/// <param name="news">What to wait for.</param>
internal sealed class ShortWait(WaitHandle news)
{
    private readonly WaitHandle[]? _newsOrTimer = FineTimer.TryCreate() is { } timer ? [news, timer] : null;

    public void Wait(int ms)
    {
        if (_newsOrTimer is not null && ((FineTimer)_newsOrTimer[1]).TryStart(ms))
            WaitHandle.WaitAny(_newsOrTimer);
        else
            news.WaitOne(ms);
    }

    private sealed class FineTimer : WaitHandle
    {
        private const uint HighResolution = 2;
        private const uint AllAccess = 0x1F0003;
        private const int UnitsPerMs = 10000;

        /// <returns>Null where there is no such timer, which includes old versions of Windows 10.</returns>
        public static FineTimer? TryCreate()
        {
            if (!OperatingSystem.IsWindows())
                return null;

            var handle = CreateWaitableTimerExW(IntPtr.Zero, null, HighResolution, AllAccess);
            return handle.IsInvalid ? null : new FineTimer { SafeWaitHandle = handle };
        }

        public bool TryStart(int ms)
        {
            long due = -ms * UnitsPerMs; // Negative means from now.
            return SetWaitableTimer(SafeWaitHandle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

        [DllImport("kernel32.dll")]
        private static extern bool SetWaitableTimer(
            SafeWaitHandle timer, ref long due, int period, IntPtr routine, IntPtr argument, bool resume);
    }
}
