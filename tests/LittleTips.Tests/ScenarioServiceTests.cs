using System.Text.Json;
using LittleTips.Helpers;
using LittleTips.Models;
using LittleTips.Models.Dto;
using LittleTips.Services;
using Xunit;

namespace LittleTips.Tests;

public class ScenarioServiceTests
{
    private static ScenarioService CreateService(TestWorkspace workspace) =>
        new(workspace.Paths, workspace.Logger, workspace.SeedFile);

    private static void WriteScenariosFile(TestWorkspace workspace, params Scenario[] scenarios)
    {
        var dto = new ScenariosFile { SchemaVersion = 1, Scenarios = scenarios.ToList() };
        File.WriteAllText(workspace.Paths.ScenariosFile, JsonSerializer.Serialize(dto, JsonDefaults.Options));
    }

    [Fact]
    public void Load_MissingFile_SeedsBuiltInScenarios()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(
            TestWorkspace.CreateSeedScenario("git", "Git", "git status"),
            TestWorkspace.CreateSeedScenario("docker", "Docker", "docker ps"));

        var service = CreateService(workspace);
        service.Load();

        Assert.Equal(2, service.Scenarios.Count);
        Assert.True(File.Exists(workspace.Paths.ScenariosFile));
        Assert.Equal("Git", service.Scenarios[0].Name);
    }

    [Fact]
    public void Load_CorruptFile_RebuildsFromSeedAndReportsWarning()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(TestWorkspace.CreateSeedScenario("git", "Git", "git status"));
        File.WriteAllText(workspace.Paths.ScenariosFile, "not json at all");

        var service = CreateService(workspace);
        string? warning = null;
        service.Warning += (_, message) => warning = message;

        service.Load();

        Assert.Single(service.Scenarios);
        Assert.NotNull(warning);
        Assert.NotEmpty(Directory.GetFiles(workspace.Root, "scenarios.corrupt-*.json"));
    }

    [Fact]
    public void AddItems_SkipsDuplicateCommandsIgnoringCaseAndSpaces()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(TestWorkspace.CreateSeedScenario("git", "Git", "git status"));

        var service = CreateService(workspace);
        service.Load();
        var scenario = service.Scenarios[0];

        var (added, skipped) = service.AddItems(scenario, new[]
        {
            new TipItem { Name = "重复", Command = "  GIT STATUS  " },
            new TipItem { Name = "新增", Command = "git log --oneline" },
            new TipItem { Name = "再次新增", Command = "git diff" }
        });

        Assert.Equal(2, added);
        Assert.Equal(1, skipped);
        Assert.Equal(3, scenario.Items.Count);
        Assert.Equal(2, scenario.Items[2].Order);
    }

    [Fact]
    public void ValidateName_RejectsEmptyTooLongAndDuplicate()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(TestWorkspace.CreateSeedScenario("git", "Git", "git status"));

        var service = CreateService(workspace);
        service.Load();
        var existing = service.Scenarios[0];

        Assert.False(service.ValidateName("   ", null, out var emptyError));
        Assert.Contains("不能为空", emptyError);

        Assert.False(service.ValidateName(new string('a', 31), null, out var longError));
        Assert.Contains("30", longError);

        Assert.False(service.ValidateName("git", null, out var duplicateError));
        Assert.Contains("同名", duplicateError);

        Assert.True(service.ValidateName("git", existing, out _));
        Assert.True(service.ValidateName("团队规范", null, out _));
    }

    [Fact]
    public void DeleteScenario_RefusesWhenOnlyOneScenarioLeft()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(TestWorkspace.CreateSeedScenario("git", "Git", "git status"));

        var service = CreateService(workspace);
        service.Load();

        Assert.False(service.DeleteScenario(service.Scenarios[0]));
        Assert.Single(service.Scenarios);

        service.CreateScenario("Docker");
        Assert.True(service.DeleteScenario(service.Scenarios[0]));
        Assert.Single(service.Scenarios);
    }

    [Fact]
    public void MoveScenario_SwapsOrderWithNeighbour()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(
            TestWorkspace.CreateSeedScenario("git", "Git", "git status"),
            TestWorkspace.CreateSeedScenario("docker", "Docker", "docker ps"));

        var service = CreateService(workspace);
        service.Load();

        service.MoveScenario(service.Scenarios[0], 1);

        Assert.Equal("Docker", service.Scenarios[0].Name);
        Assert.Equal("Git", service.Scenarios[1].Name);
        Assert.Equal(0, service.Scenarios[0].Order);
        Assert.Equal(1, service.Scenarios[1].Order);
    }

    [Fact]
    public void UpdateAndDeleteItem_KeepOrdersConsistent()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(TestWorkspace.CreateSeedScenario("git", "Git", "git status", "git diff", "git log"));

        var service = CreateService(workspace);
        service.Load();
        var scenario = service.Scenarios[0];
        var target = scenario.Items[1];

        service.UpdateItem(scenario, new TipItem { Id = target.Id, Name = "查看差异", Command = "git diff --stat" });
        Assert.Equal("git diff --stat", scenario.Items[1].Command);

        service.DeleteItem(scenario, scenario.Items[0]);
        Assert.Equal(2, scenario.Items.Count);
        Assert.Equal(0, scenario.Items[0].Order);
        Assert.Equal(1, scenario.Items[1].Order);
    }

    [Fact]
    public void RestoreBuiltIn_AddsDeletedScenarioAndMissingItems()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(
            TestWorkspace.CreateSeedScenario("git", "Git", "git status", "git diff"),
            TestWorkspace.CreateSeedScenario("docker", "Docker", "docker ps"));

        var service = CreateService(workspace);
        service.Load();

        service.DeleteScenario(service.Scenarios.First(s => s.BuiltInKey == "docker"));
        var git = service.Scenarios.First(s => s.BuiltInKey == "git");
        service.DeleteItem(git, git.Items[0]);
        Assert.Single(git.Items);

        service.RestoreBuiltIn();

        Assert.Equal(2, service.Scenarios.Count);
        Assert.Equal(2, service.Scenarios.First(s => s.BuiltInKey == "git").Items.Count);
        Assert.Single(service.Scenarios.First(s => s.BuiltInKey == "docker").Items);
    }

    [Fact]
    public void Load_MergesNewBuiltInItemsOnlyForUnmodifiedScenario()
    {
        using var workspace = new TestWorkspace();
        workspace.WriteSeed(TestWorkspace.CreateSeedScenario("git", "Git", "git status", "git diff"));

        var unmodified = TestWorkspace.CreateSeedScenario("git", "Git", "git status");
        WriteScenariosFile(workspace, unmodified);

        var service = CreateService(workspace);
        service.Load();

        Assert.Equal(2, service.Scenarios[0].Items.Count);

        var modified = TestWorkspace.CreateSeedScenario("git", "Git", "git status");
        modified.UpdatedAt = "2026-12-17T09:00:00+08:00";
        WriteScenariosFile(workspace, modified);

        var second = CreateService(workspace);
        second.Load();

        Assert.Single(second.Scenarios[0].Items);
    }
}
