using LittleTips.Services;
using Microsoft.UI.Xaml;

namespace LittleTips;

public partial class App : Application
{
    private MainWindow? _window;
    private SingleInstanceService? _singleInstance;

    public App() => InitializeComponent();

    /// <summary>正在退出：此时关闭窗口不再拦截为「隐藏到托盘」。</summary>
    public static bool IsExiting { get; set; }

    /// <summary>主窗口真正关闭后的兜底结束进程（避免托盘消息窗口让进程残留）。</summary>
    public static void Terminate() => Environment.Exit(0);

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _singleInstance = new SingleInstanceService();
        if (!_singleInstance.IsFirstInstance)
        {
            // 已有实例在运行：通知其显示窗口后直接退出
            SingleInstanceService.SignalExistingInstance();
            Terminate();
            return;
        }

        var paths = new PathService();
        paths.EnsureDirectories();

        var logger = new Logger(paths);
        logger.HookGlobalExceptions();
        UnhandledException += (_, e) => logger.Error("App", "未处理异常", e.Exception);

        var settings = new SettingsService(paths, logger);
        settings.Load();

        // 开机自启：以设置为准写回当前 exe 路径（移动程序目录后自动自愈），并把开关同步为真实注册表状态
        var autoStart = new AutoStartService(logger);
        var desiredAutoStart = settings.Current.Behavior.AutoStart;
        var autoStartApplied = desiredAutoStart ? autoStart.Enable(out _) : autoStart.Disable(out _);
        var enabledNow = autoStartApplied && autoStart.IsEnabled();
        if (settings.Current.Behavior.AutoStart != enabledNow)
        {
            settings.Current.Behavior.AutoStart = enabledNow;
            settings.SaveNow();
        }

        var scenarios = new ScenarioService(
            paths,
            logger,
            Path.Combine(AppContext.BaseDirectory, "Assets", "builtin-scenarios.json"));
        scenarios.Load();

        var clipboard = new ClipboardService(logger);
        var importService = new ImportService();

        logger.Info("App", "启动完成");

        _window = new MainWindow(paths, settings, scenarios, clipboard, logger, autoStart, importService);
        _window.Activate();

        _singleInstance.ActivationRequested += () =>
            _window?.DispatcherQueue.TryEnqueue(() => _window?.ShowWindow());
        _singleInstance.StartListening();
    }
}
