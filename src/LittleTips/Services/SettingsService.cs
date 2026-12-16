using System.Text.Json;
using LittleTips.Helpers;
using LittleTips.Models;

namespace LittleTips.Services;

public interface ISettingsService
{
    AppSettings Current { get; }

    void Load();

    /// <summary>设置变更后调用：立即通知界面，并在 200ms 防抖后落盘。</summary>
    void RequestSave();

    void SaveNow();

    event EventHandler<AppSettings>? Changed;

    /// <summary>需要提示给用户的问题（配置损坏、保存失败等）。</summary>
    event EventHandler<string>? Warning;
}

public sealed class SettingsService : ISettingsService
{
    private readonly PathService _paths;
    private readonly Logger _logger;
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(200));
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public SettingsService(PathService paths, Logger logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public AppSettings Current { get; private set; } = CreateDefault();

    public event EventHandler<AppSettings>? Changed;

    public event EventHandler<string>? Warning;

    public void Load()
    {
        var file = _paths.SettingsFile;
        if (!File.Exists(file))
        {
            Current = CreateDefault();
            _logger.Info("Settings", "未找到 settings.json，使用默认值");
            return;
        }

        try
        {
            var json = File.ReadAllText(file);
            var raw = JsonSerializer.Deserialize<AppSettings>(json, JsonDefaults.Options) ?? new AppSettings();

            if (raw.SchemaVersion < AppSettings.CurrentSchemaVersion)
            {
                BackupForMigration(file, raw.SchemaVersion);
                raw.SchemaVersion = AppSettings.CurrentSchemaVersion;
            }

            raw.Normalize();
            Current = raw;
            _logger.Info("Settings", "设置加载完成");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            BackupCorruptFile(file);
            Current = CreateDefault();
            _logger.Error("Settings", "settings.json 损坏，已重置为默认值", ex);
            Warning?.Invoke(this, "配置文件损坏，已重置为默认设置（原文件已备份）");
        }
    }

    public void RequestSave()
    {
        Changed?.Invoke(this, Current);
        _debouncer.Debounce(SaveNow);
    }

    public void SaveNow()
    {
        try
        {
            _writeLock.Wait();
            try
            {
                var json = JsonSerializer.Serialize(Current, JsonDefaults.Options);
                var backup = Path.Combine(_paths.BackupDirectory, $"settings-{DateTime.Now:yyyyMMddHHmmss}.json");
                AtomicFile.WriteAllText(_paths.SettingsFile, json, backup);
                AtomicFile.PruneBackups(_paths.BackupDirectory, "settings-", 5);
            }
            finally
            {
                _writeLock.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Settings", "写入 settings.json 失败", ex);
            Warning?.Invoke(this, "设置保存失败（目录不可写），已保留本次改动");
        }
    }

    private static AppSettings CreateDefault()
    {
        var settings = new AppSettings();
        settings.Normalize();
        return settings;
    }

    private void BackupCorruptFile(string file)
    {
        try
        {
            var target = Path.Combine(
                _paths.Root,
                $"settings.corrupt-{DateTime.Now:yyyyMMddHHmmss}.json");
            File.Move(file, target, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.Error("Settings", "备份损坏文件失败", ex);
        }
    }

    private void BackupForMigration(string file, int oldVersion)
    {
        try
        {
            Directory.CreateDirectory(_paths.BackupDirectory);
            var target = Path.Combine(
                _paths.BackupDirectory,
                $"settings-v{oldVersion}-{DateTime.Now:yyyyMMddHHmmss}.json");
            File.Copy(file, target, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.Error("Settings", "迁移前备份失败", ex);
        }
    }
}
