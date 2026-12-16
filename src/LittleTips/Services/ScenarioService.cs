using System.Collections.ObjectModel;
using System.Text.Json;
using LittleTips.Helpers;
using LittleTips.Models;
using LittleTips.Models.Dto;

namespace LittleTips.Services;

public interface IScenarioService
{
    ObservableCollection<Scenario> Scenarios { get; }

    void Load();

    void SaveNow();

    Scenario? FindById(string? id);

    bool ValidateName(string name, Scenario? exclude, out string error);

    Scenario CreateScenario(string name);

    void RenameScenario(Scenario scenario, string name);

    /// <summary>删除场景；仅剩最后一个场景时返回 false。</summary>
    bool DeleteScenario(Scenario scenario);

    /// <summary>把场景向前（-1）或向后（+1）移动一位。</summary>
    void MoveScenario(Scenario scenario, int delta);

    void AddItem(Scenario scenario, TipItem item);

    void UpdateItem(Scenario scenario, TipItem item);

    void DeleteItem(Scenario scenario, TipItem item);

    /// <summary>追加条目，按「场景内快捷指令相同」去重，返回新增与跳过数量。</summary>
    (int Added, int Skipped) AddItems(Scenario scenario, IEnumerable<TipItem> items);

    /// <summary>补回被删除的内置场景，并为内置场景补齐缺失条目。</summary>
    void RestoreBuiltIn();

    event EventHandler<string>? Warning;
}

public sealed class ScenarioService : IScenarioService
{
    private const int MaxNameLength = 30;
    private const int CurrentSchemaVersion = 1;

    private readonly PathService _paths;
    private readonly Logger _logger;
    private readonly string _builtInSeedFile;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public ScenarioService(PathService paths, Logger logger, string builtInSeedFile)
    {
        _paths = paths;
        _logger = logger;
        _builtInSeedFile = builtInSeedFile;
    }

    public ObservableCollection<Scenario> Scenarios { get; } = new();

    public event EventHandler<string>? Warning;

    public void Load()
    {
        var file = _paths.ScenariosFile;
        if (!File.Exists(file))
        {
            Seed();
            SaveNow();
            return;
        }

        try
        {
            var json = File.ReadAllText(file);
            var dto = JsonSerializer.Deserialize<ScenariosFile>(json, JsonDefaults.Options) ?? new ScenariosFile();

            if (dto.SchemaVersion < CurrentSchemaVersion)
            {
                BackupForMigration(file, dto.SchemaVersion);
                dto.SchemaVersion = CurrentSchemaVersion;
            }

            Scenarios.Clear();
            foreach (var scenario in dto.Scenarios) Scenarios.Add(scenario);

            NormalizeAll();
            MergeBuiltInUpdates();
            _logger.Info("Scenario", $"场景加载完成 count={Scenarios.Count}");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            BackupCorruptFile(file);
            Scenarios.Clear();
            Seed();
            SaveNow();
            _logger.Error("Scenario", "scenarios.json 损坏，已重建内置场景", ex);
            Warning?.Invoke(this, "场景数据文件损坏，已恢复为内置场景（原文件已备份）");
        }
    }

    public void SaveNow()
    {
        try
        {
            _writeLock.Wait();
            try
            {
                var dto = new ScenariosFile
                {
                    SchemaVersion = CurrentSchemaVersion,
                    Scenarios = Scenarios.ToList()
                };
                var json = JsonSerializer.Serialize(dto, JsonDefaults.Options);
                var backup = Path.Combine(_paths.BackupDirectory, $"scenarios-{DateTime.Now:yyyyMMddHHmmss}.json");
                AtomicFile.WriteAllText(_paths.ScenariosFile, json, backup);
                AtomicFile.PruneBackups(_paths.BackupDirectory, "scenarios-", 5);
            }
            finally
            {
                _writeLock.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Scenario", "写入 scenarios.json 失败", ex);
            Warning?.Invoke(this, "场景数据保存失败（目录不可写），已保留本次改动");
        }
    }

    public Scenario? FindById(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : Scenarios.FirstOrDefault(s => s.Id == id);

    public bool ValidateName(string name, Scenario? exclude, out string error)
    {
        var trimmed = name?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            error = "场景名称不能为空";
            return false;
        }

        if (trimmed.Length > MaxNameLength)
        {
            error = $"场景名称不能超过 {MaxNameLength} 个字符";
            return false;
        }

        var duplicated = Scenarios.Any(s =>
            s != exclude && string.Equals(s.Name, trimmed, StringComparison.OrdinalIgnoreCase));

        if (duplicated)
        {
            error = "已存在同名场景";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public Scenario CreateScenario(string name)
    {
        var scenario = new Scenario
        {
            Name = name.Trim(),
            Order = Scenarios.Count
        };

        Scenarios.Add(scenario);
        ReindexScenarios();
        SaveNow();
        _logger.Info("Scenario", $"新建场景 name={scenario.Name}");
        return scenario;
    }

    public void RenameScenario(Scenario scenario, string name)
    {
        scenario.Name = name.Trim();
        Touch(scenario);
        SaveNow();
    }

    public bool DeleteScenario(Scenario scenario)
    {
        if (Scenarios.Count <= 1)
        {
            _logger.Warn("Scenario", "仅剩一个场景，拒绝删除");
            return false;
        }

        Scenarios.Remove(scenario);
        ReindexScenarios();
        SaveNow();
        _logger.Info("Scenario", $"删除场景 name={scenario.Name}");
        return true;
    }

    public void MoveScenario(Scenario scenario, int delta)
    {
        var ordered = Scenarios.OrderBy(s => s.Order).ToList();
        var index = ordered.IndexOf(scenario);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= ordered.Count) return;

        (ordered[index].Order, ordered[target].Order) = (ordered[target].Order, ordered[index].Order);
        Scenarios.Clear();
        foreach (var item in ordered.OrderBy(s => s.Order)) Scenarios.Add(item);
        SaveNow();
    }

    public void AddItem(Scenario scenario, TipItem item)
    {
        item.Order = scenario.Items.Count;
        scenario.Items.Add(item);
        Touch(scenario);
        SaveNow();
    }

    public void UpdateItem(Scenario scenario, TipItem item)
    {
        var index = scenario.Items.FindIndex(i => i.Id == item.Id);
        if (index < 0) return;

        item.Order = scenario.Items[index].Order;
        item.CreatedAt = scenario.Items[index].CreatedAt;
        item.UpdatedAt = DateTimeOffset.Now.ToString("O");
        scenario.Items[index] = item;
        Touch(scenario);
        SaveNow();
    }

    public void DeleteItem(Scenario scenario, TipItem item)
    {
        var removed = scenario.Items.RemoveAll(i => i.Id == item.Id);
        if (removed == 0) return;

        ReindexItems(scenario);
        Touch(scenario);
        SaveNow();
    }

    public (int Added, int Skipped) AddItems(Scenario scenario, IEnumerable<TipItem> items)
    {
        var existing = scenario.Items.Select(i => NormalizeCommand(i.Command)).ToHashSet(StringComparer.Ordinal);
        var added = 0;
        var skipped = 0;

        foreach (var item in items)
        {
            var key = NormalizeCommand(item.Command);
            if (!existing.Add(key))
            {
                skipped++;
                continue;
            }

            item.Order = scenario.Items.Count;
            scenario.Items.Add(item);
            added++;
        }

        if (added > 0)
        {
            Touch(scenario);
            SaveNow();
        }

        return (added, skipped);
    }

    public void RestoreBuiltIn()
    {
        var seeds = ReadSeed();
        if (seeds.Count == 0) return;

        foreach (var seed in seeds)
        {
            var existing = Scenarios.FirstOrDefault(s =>
                !string.IsNullOrEmpty(s.BuiltInKey) && s.BuiltInKey == seed.BuiltInKey);

            if (existing is null)
            {
                seed.Order = Scenarios.Count;
                Scenarios.Add(seed);
                continue;
            }

            var commands = existing.Items.Select(i => NormalizeCommand(i.Command)).ToHashSet(StringComparer.Ordinal);
            foreach (var item in seed.Items)
            {
                if (!commands.Add(NormalizeCommand(item.Command))) continue;
                item.Id = Guid.NewGuid().ToString();
                item.Order = existing.Items.Count;
                existing.Items.Add(item);
            }

            Touch(existing);
        }

        ReindexScenarios();
        SaveNow();
        _logger.Info("Scenario", "已恢复内置场景");
    }

    /// <summary>去重判定键：去首尾空格后忽略大小写。</summary>
    public static string NormalizeCommand(string command) => command.Trim().ToUpperInvariant();

    private void Seed()
    {
        var seeds = ReadSeed();
        if (seeds.Count == 0)
        {
            _logger.Warn("Scenario", "未找到内置场景种子文件，已创建空数据");
            return;
        }

        foreach (var seed in seeds) Scenarios.Add(seed);
        NormalizeAll();
        _logger.Info("Scenario", $"已播种内置场景 count={Scenarios.Count}");
    }

    private List<Scenario> ReadSeed()
    {
        try
        {
            if (!File.Exists(_builtInSeedFile))
            {
                _logger.Warn("Scenario", $"内置场景种子文件不存在：{_builtInSeedFile}");
                return new List<Scenario>();
            }

            var json = File.ReadAllText(_builtInSeedFile);
            var dto = JsonSerializer.Deserialize<ScenariosFile>(json, JsonDefaults.Options);
            return dto?.Scenarios ?? new List<Scenario>();
        }
        catch (Exception ex)
        {
            _logger.Error("Scenario", "读取内置场景种子文件失败", ex);
            return new List<Scenario>();
        }
    }

    /// <summary>用户未修改过的内置场景，启动时合并随程序新增的条目。</summary>
    private void MergeBuiltInUpdates()
    {
        var seeds = ReadSeed();
        if (seeds.Count == 0) return;

        var changed = false;
        foreach (var seed in seeds)
        {
            var existing = Scenarios.FirstOrDefault(s =>
                s.IsBuiltIn && !string.IsNullOrEmpty(s.BuiltInKey) && s.BuiltInKey == seed.BuiltInKey);

            if (existing is null || existing.UpdatedAt != existing.CreatedAt) continue;

            var commands = existing.Items.Select(i => NormalizeCommand(i.Command)).ToHashSet(StringComparer.Ordinal);
            foreach (var item in seed.Items)
            {
                if (!commands.Add(NormalizeCommand(item.Command))) continue;

                item.Id = Guid.NewGuid().ToString();
                item.Order = existing.Items.Count;
                existing.Items.Add(item);
                changed = true;
            }
        }

        if (changed)
        {
            SaveNow();
            _logger.Info("Scenario", "已合并内置场景新增条目");
        }
    }

    private void NormalizeAll()
    {
        foreach (var scenario in Scenarios)
        {
            scenario.Name = scenario.Name.Trim();
            scenario.Items ??= new List<TipItem>();

            foreach (var item in scenario.Items)
            {
                if (string.IsNullOrWhiteSpace(item.Id)) item.Id = Guid.NewGuid().ToString();
                item.Name = item.Name.Trim();
            }

            ReindexItems(scenario);
        }

        ReindexScenarios();
    }

    private void ReindexScenarios()
    {
        var ordered = Scenarios.OrderBy(s => s.Order).ThenBy(s => s.CreatedAt, StringComparer.Ordinal).ToList();
        for (var i = 0; i < ordered.Count; i++) ordered[i].Order = i;

        Scenarios.Clear();
        foreach (var scenario in ordered) Scenarios.Add(scenario);
    }

    private static void ReindexItems(Scenario scenario)
    {
        var ordered = scenario.Items.OrderBy(i => i.Order).ToList();
        for (var i = 0; i < ordered.Count; i++) ordered[i].Order = i;
        scenario.Items = ordered;
    }

    private static void Touch(Scenario scenario) => scenario.UpdatedAt = DateTimeOffset.Now.ToString("O");

    private void BackupCorruptFile(string file)
    {
        try
        {
            var target = Path.Combine(
                _paths.Root,
                $"scenarios.corrupt-{DateTime.Now:yyyyMMddHHmmss}.json");
            File.Move(file, target, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.Error("Scenario", "备份损坏文件失败", ex);
        }
    }

    private void BackupForMigration(string file, int oldVersion)
    {
        try
        {
            Directory.CreateDirectory(_paths.BackupDirectory);
            var target = Path.Combine(
                _paths.BackupDirectory,
                $"scenarios-v{oldVersion}-{DateTime.Now:yyyyMMddHHmmss}.json");
            File.Copy(file, target, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.Error("Scenario", "迁移前备份失败", ex);
        }
    }
}
