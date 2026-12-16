using LittleTips.Services;
using Microsoft.UI.Xaml;

namespace LittleTips;

public partial class App : Application
{
    private MainWindow? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var paths = new PathService();
        paths.EnsureDirectories();

        var logger = new Logger(paths);
        logger.HookGlobalExceptions();
        UnhandledException += (_, e) => logger.Error("App", "未处理异常", e.Exception);

        var settings = new SettingsService(paths, logger);
        settings.Load();

        var scenarios = new ScenarioService(
            paths,
            logger,
            Path.Combine(AppContext.BaseDirectory, "Assets", "builtin-scenarios.json"));
        scenarios.Load();

        var clipboard = new ClipboardService(logger);

        logger.Info("App", "启动完成");

        _window = new MainWindow(paths, settings, scenarios, clipboard, logger);
        _window.Activate();
    }
}
