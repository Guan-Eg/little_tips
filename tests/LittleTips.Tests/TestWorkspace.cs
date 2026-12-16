using System.Text.Json;
using LittleTips.Helpers;
using LittleTips.Models;
using LittleTips.Models.Dto;
using LittleTips.Services;

namespace LittleTips.Tests;

/// <summary>每个测试一个临时数据目录，测试结束后清理。</summary>
public sealed class TestWorkspace : IDisposable
{
    public TestWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "LittleTips.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);

        Paths = new PathService(Root);
        Paths.EnsureDirectories();
        Logger = new Logger(Paths);
        SeedFile = Path.Combine(Root, "builtin-scenarios.json");
    }

    public string Root { get; }

    public PathService Paths { get; }

    public Logger Logger { get; }

    public string SeedFile { get; }

    public void WriteSeed(params Scenario[] scenarios)
    {
        var dto = new ScenariosFile { SchemaVersion = 1, Scenarios = scenarios.ToList() };
        File.WriteAllText(SeedFile, JsonSerializer.Serialize(dto, JsonDefaults.Options));
    }

    public static Scenario CreateSeedScenario(string builtInKey, string name, params string[] commands)
    {
        var scenario = new Scenario
        {
            Id = Guid.NewGuid().ToString(),
            Name = name,
            BuiltInKey = builtInKey,
            IsBuiltIn = true,
            CreatedAt = "2026-12-16T09:00:00+08:00",
            UpdatedAt = "2026-12-16T09:00:00+08:00"
        };

        for (var i = 0; i < commands.Length; i++)
        {
            scenario.Items.Add(new TipItem
            {
                Id = Guid.NewGuid().ToString(),
                Name = $"条目{i + 1}",
                Command = commands[i],
                Order = i
            });
        }

        return scenario;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 清理失败不影响测试结论
        }
    }
}
