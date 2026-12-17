namespace LittleTips.Services;

/// <summary>
/// 单实例：命名 Mutex 判定首个实例；后续启动通过命名事件通知已运行实例显示并激活窗口。
/// </summary>
public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\LittleTips.SingleInstance";
    private const string EventName = @"Local\LittleTips.Activate";

    private readonly Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private Thread? _listener;
    private volatile bool _disposed;

    public SingleInstanceService()
    {
        try
        {
            _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
            IsFirstInstance = createdNew;
            if (createdNew)
            {
                _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            }
        }
        catch (AbandonedMutexException)
        {
            // 上一个实例异常退出：当前进程接管
            IsFirstInstance = true;
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        }
        catch
        {
            IsFirstInstance = true;
        }
    }

    public bool IsFirstInstance { get; }

    /// <summary>收到其他实例的激活请求（在后台线程触发，调用方需切回 UI 线程）。</summary>
    public event Action? ActivationRequested;

    /// <summary>第二个实例启动时调用：通知已运行实例显示窗口。</summary>
    public static void SignalExistingInstance()
    {
        try
        {
            using var handle = EventWaitHandle.OpenExisting(EventName);
            handle.Set();
        }
        catch
        {
            // 已有实例尚未创建事件时忽略
        }
    }

    public void StartListening()
    {
        if (!IsFirstInstance || _activateEvent is null || _listener is not null) return;

        _listener = new Thread(() =>
        {
            while (!_disposed)
            {
                try
                {
                    // 阻塞等待，不产生空闲轮询唤醒；Dispose 时通过 Set 事件唤醒退出
                    if (_activateEvent.WaitOne()) ActivationRequested?.Invoke();
                }
                catch
                {
                    break;
                }
            }
        })
        {
            IsBackground = true,
            Name = "LittleTips.SingleInstance"
        };
        _listener.Start();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            _activateEvent?.Set();
        }
        catch
        {
            // ignore
        }

        try
        {
            _listener?.Join(300);
        }
        catch
        {
            // ignore
        }

        _activateEvent?.Dispose();
        _activateEvent = null;

        if (_mutex is not null)
        {
            try
            {
                if (IsFirstInstance) _mutex.ReleaseMutex();
            }
            catch
            {
                // ignore
            }

            _mutex.Dispose();
        }
    }
}
