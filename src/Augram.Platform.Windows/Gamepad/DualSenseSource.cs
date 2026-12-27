using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Augram.Core.Abstractions;
using Augram.Core.Diagnostics;
using Augram.Core.Gamepad;
using Augram.Platform.Windows.Interop;

namespace Augram.Platform.Windows.Gamepad;

/// <summary>
/// <see cref="IGamepadSource"/> over a DualSense's HID reports (plan 0016): the first one found, a wired one before a wireless
/// one, opened shared and read-only, so the game and Steam keep it and nothing is written to it. A wireless pad starts without
/// its touchpad; only when the listener asks for that is it asked, once per connection, for the report that has it
/// (<c>docs/learnings/0009-dualsense-over-bluetooth.md</c>: what that costs). While none is connected it looks again every
/// <see cref="SearchInterval"/>, one call that opens nothing. The pad reports 250 times a second (680 wireless); only a report whose buttons
/// or touches changed goes on. A pad that cannot be opened (HidHide hiding it from Augram, say) is logged once, not per try.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DualSenseSource : IGamepadSource
{
    public static readonly TimeSpan SearchInterval = TimeSpan.FromSeconds(2);

    private readonly IEventLog _log;

    public DualSenseSource(IEventLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        _log = log;
    }

    public GamepadConnection Connection => Find() switch
    {
        null => GamepadConnection.None,
        { } path when DualSensePath.IsWired(path) => GamepadConnection.Wired,
        _ => GamepadConnection.Wireless,
    };

    public IDisposable Listen(Action<GamepadState?> report, bool fullWireless)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new Listener(_log, report, fullWireless);
    }

    /// <summary>The path of the DualSense to read (<see cref="DualSensePath.Choose"/>), or null when none is present.</summary>
    internal static string? Find()
    {
        const uint present = NativeMethods.CmGetDeviceInterfaceListPresent;
        if (NativeMethods.CmGetDeviceInterfaceListSize(out var length, NativeMethods.HidInterface, 0, present) != 0 || length <= 1)
        {
            return null;
        }

        // A list that grew in between fails here and is read again at the next search.
        var buffer = new char[length];
        return NativeMethods.CmGetDeviceInterfaceList(NativeMethods.HidInterface, 0, buffer, length, present) != 0
            ? null
            : DualSensePath.Choose(new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>One listening: a thread-pool loop until disposed; reads are overlapped, so disposing ends one that waits.</summary>
    private sealed class Listener : IDisposable
    {
        private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

        private readonly IEventLog _log;
        private readonly Action<GamepadState?> _report;
        private readonly bool _fullWireless;
        private readonly CancellationTokenSource _stopping = new();
        private readonly Task _loop;
        private string? _refused;

        public Listener(IEventLog log, Action<GamepadState?> report, bool fullWireless)
        {
            _log = log;
            _report = report;
            _fullWireless = fullWireless;
            _loop = Task.Run(RunAsync);
        }

        public void Dispose()
        {
            if (_stopping.IsCancellationRequested)
            {
                return;
            }

            _stopping.Cancel();
            _loop.Wait(StopTimeout);
        }

        private async Task RunAsync()
        {
            try
            {
                while (true)
                {
                    if (Find() is { } path)
                    {
                        await ReadAsync(path).ConfigureAwait(false);
                    }

                    await Task.Delay(SearchInterval, _stopping.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Disposed.
            }
            catch (Exception exception)
            {
                _log.Error(LogSources.Gamepad, "Gamepad reading stopped", exception);
            }
        }

        private async Task ReadAsync(string path)
        {
            using var handle = NativeMethods.CreateFile(path, NativeMethods.GenericRead, NativeMethods.FileShareReadWrite, 0, NativeMethods.OpenExisting, NativeMethods.FileFlagOverlapped, 0);
            if (handle.IsInvalid)
            {
                if (_refused != path)
                {
                    _refused = path;
                    _log.Warning(LogSources.Gamepad, "Gamepad could not be opened", ("error", new Win32Exception(Marshal.GetLastPInvokeError()).Message), ("device", path));
                }

                return;
            }

            _refused = null;
            var wireless = DualSensePath.IsWireless(path);
            _log.Info(LogSources.Gamepad, "Gamepad connected", ("wireless", wireless), ("device", path));
            var buffer = new byte[DualSenseReport.WirelessLength];
            var toAsk = _fullWireless;
            var nextSearch = Environment.TickCount64 + (long)SearchInterval.TotalMilliseconds;
            GamepadState? last = null;
            try
            {
                using var stream = new FileStream(handle, FileAccess.Read, bufferSize: 0, isAsync: true);
                while (true)
                {
                    var read = await stream.ReadAsync(buffer, _stopping.Token).ConfigureAwait(false);
                    if (DualSenseReport.TryRead(buffer.AsSpan(0, read), wireless, last?.Buttons ?? GamepadButtons.None, out var state) && state != last)
                    {
                        last = state;
                        _report(state);
                    }

                    if (!wireless)
                    {
                        continue;
                    }

                    // Not asked when another program already has the pad on its full report.
                    if (toAsk && DualSenseReport.LacksTouch(buffer.AsSpan(0, read), wireless))
                    {
                        toAsk = false;
                        AskForTouch(path);
                    }

                    // A cable plugged in while the wireless pad is read: the wired one takes over.
                    if (Environment.TickCount64 >= nextSearch)
                    {
                        nextSearch = Environment.TickCount64 + (long)SearchInterval.TotalMilliseconds;
                        if (Find() is { } found && DualSensePath.IsWired(found))
                        {
                            _log.Info(LogSources.Gamepad, "Gamepad gone", ("reason", "A wired gamepad is connected."));
                            _report(null);
                            return;
                        }
                    }
                }
            }
            catch (IOException exception)
            {
                _log.Info(LogSources.Gamepad, "Gamepad gone", ("reason", exception.Message));
                _report(null);
            }
        }

        /// <summary>On a handle of its own: the request is synchronous, and the reading handle is overlapped.</summary>
        private void AskForTouch(string path)
        {
            using var handle = NativeMethods.CreateFile(path, NativeMethods.GenericRead, NativeMethods.FileShareReadWrite, 0, NativeMethods.OpenExisting, 0, 0);
            var request = new byte[DualSenseReport.FullReportRequestLength];
            request[0] = DualSenseReport.FullReportRequestId;
            if (!handle.IsInvalid && NativeMethods.HidGetFeature(handle, request, request.Length))
            {
                _log.Info(LogSources.Gamepad, "Full wireless mode: the gamepad was switched");
            }
            else
            {
                _log.Warning(LogSources.Gamepad, "Full wireless mode: the gamepad could not be switched", ("error", new Win32Exception(Marshal.GetLastPInvokeError()).Message));
            }
        }
    }
}
