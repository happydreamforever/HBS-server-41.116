using System;
using System.Collections.Generic;
using System.Threading;

namespace UCS.Database;

// Constant-space, allocation-free event handlers: never log command bodies,
// credentials or player payloads. A monitoring exporter can sample Snapshot.
internal static class MongoMetrics
{
    private static long _started, _completed, _failed, _commandTicks;
    private static long _checkedOut, _checkoutCount, _checkoutTicks, _checkoutFailures;
    internal static void CommandStarted() => Interlocked.Increment(ref _started);
    internal static void CommandCompleted(TimeSpan duration, bool failed)
    {
        Interlocked.Increment(ref _completed);
        Interlocked.Add(ref _commandTicks, duration.Ticks);
        if (failed) Interlocked.Increment(ref _failed);
    }
    internal static void CheckedOut(TimeSpan duration)
    {
        Interlocked.Increment(ref _checkedOut);
        Interlocked.Increment(ref _checkoutCount);
        Interlocked.Add(ref _checkoutTicks, duration.Ticks);
    }
    internal static void CheckedIn() => Interlocked.Decrement(ref _checkedOut);
    internal static void CheckoutFailed() => Interlocked.Increment(ref _checkoutFailures);
    internal static Dictionary<string, long> Snapshot() => new Dictionary<string, long>
    {
        ["commands_started"] = Interlocked.Read(ref _started),
        ["commands_completed"] = Interlocked.Read(ref _completed),
        ["commands_failed"] = Interlocked.Read(ref _failed),
        ["command_duration_ticks"] = Interlocked.Read(ref _commandTicks),
        ["connections_checked_out"] = Interlocked.Read(ref _checkedOut),
        ["checkouts"] = Interlocked.Read(ref _checkoutCount),
        ["checkout_duration_ticks"] = Interlocked.Read(ref _checkoutTicks),
        ["checkout_failures"] = Interlocked.Read(ref _checkoutFailures)
    };
}
