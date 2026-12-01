using System.Collections.Concurrent;

namespace Tictactoe.Application.UnitTests.Mocks;

/// <summary>
/// Records every delay asked for. By default each delay completes at once (no real waiting);
/// with <see cref="Hold"/> set, delays never complete, so a test can cancel during a wait.
/// </summary>
public sealed class MockTimeProvider : TimeProvider
{
    public ConcurrentQueue<TimeSpan> Delays { get; } = new();
    public bool Hold { get; set; }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Delays.Enqueue(dueTime);
        if (!Hold)
            callback(state);
        return new NoTimer();
    }

    private sealed class NoTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
