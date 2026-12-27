using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Augram.Core.Abstractions;
using Augram.Core.Diagnostics;
using Augram.Core.Gamepad;
using Augram.Platform.Windows.Interop;

namespace Augram.Platform.Windows.Gamepad;

/// <summary>
/// <see cref="IGamepadSource"/> over a wired DualSense's HID reports (plan 0016): the first one found, opened shared and
/// read-only, so the game and Steam keep it and nothing is written to it. While none is connected it looks again every
/// <see cref="SearchInterval"/>, one call that opens nothing. The pad reports 250 times a second; only a report whose buttons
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

    public IDisposable Listen(Action<GamepadState?> report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new Listener(_log, report);
    }

    /// <summary>The path of the first wired DualSense present, or null.</summary>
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
            : new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(DualSensePath.IsWired);
    }

    /// <summary>One listening: a thread-pool loop until disposed; reads are overlapped, so disposing ends one that waits.</summary>
    private sealed class Listener : IDisposable
    {
        private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

        private readonly IEventLog _log;
        private readonly Action<GamepadState?> _report;
        private readonly CancellationTokenSource _stopping = new();
        private readonly Task _loop;
        private string? _refused;

        public Listener(IEventLog log, Action<GamepadState?> report)
        {
            _log = log;
            _report = report;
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
            _log.Info(LogSources.Gamepad, "Gamepad connected", ("device", path));
            var buffer = new byte[DualSenseReport.UsbLength];
            GamepadState? last = null;
            try
            {
                using var stream = new FileStream(handle, FileAccess.Read, bufferSize: 0, isAsync: true);
                while (true)
                {
                    var read = await stream.ReadAsync(buffer, _stopping.Token).ConfigureAwait(false);
                    if (DualSenseReport.TryRead(buffer.AsSpan(0, read), last?.Buttons ?? GamepadButtons.None, out var state) && state != last)
                    {
                        last = state;
                        _report(state);
                    }
                }
            }
            catch (IOException exception)
            {
                _log.Info(LogSources.Gamepad, "Gamepad gone", ("reason", exception.Message));
                _report(null);
            }
        }
    }
}
