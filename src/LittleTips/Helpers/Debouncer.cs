namespace LittleTips.Helpers;

/// <summary>把高频调用合并为一次延迟执行（用于设置防抖写盘），复用一个定时器避免每次分配任务。</summary>
public sealed class Debouncer : IDisposable
{
    private readonly TimeSpan _delay;
    private readonly object _gate = new();
    private readonly Timer _timer;
    private Action? _pending;
    private bool _disposed;

    public Debouncer(TimeSpan delay)
    {
        _delay = delay;
        _timer = new Timer(_ => OnTick(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Debounce(Action action)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _pending = action;
            _timer.Change(_delay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnTick()
    {
        Action? action;
        lock (_gate)
        {
            action = _pending;
            _pending = null;
        }

        action?.Invoke();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _pending = null;
            _timer.Dispose();
        }
    }
}
