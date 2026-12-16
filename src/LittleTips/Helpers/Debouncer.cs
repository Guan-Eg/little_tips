namespace LittleTips.Helpers;

/// <summary>把高频调用合并为一次延迟执行（用于设置防抖写盘）。</summary>
public sealed class Debouncer : IDisposable
{
    private readonly TimeSpan _delay;
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;

    public Debouncer(TimeSpan delay) => _delay = delay;

    public void Debounce(Action action)
    {
        CancellationTokenSource cts;
        lock (_gate)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            cts = _cts = new CancellationTokenSource();
        }

        var token = cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(_delay, token).ConfigureAwait(false);
                if (!token.IsCancellationRequested) action();
            }
            catch (OperationCanceledException)
            {
                // 被后续调用取代，属正常路径
            }
        });
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }
    }
}
