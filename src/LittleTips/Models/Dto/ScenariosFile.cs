namespace LittleTips.Models.Dto;

/// <summary>scenarios.json 顶层结构。</summary>
public sealed class ScenariosFile
{
    public int SchemaVersion { get; set; } = 1;

    public List<Scenario> Scenarios { get; set; } = new();
}
