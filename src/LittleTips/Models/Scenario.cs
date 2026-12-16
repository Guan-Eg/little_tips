namespace LittleTips.Models;

/// <summary>场景：一个分类下的条目集合。</summary>
public sealed class Scenario
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Name { get; set; } = string.Empty;

    public int Order { get; set; }

    public bool IsBuiltIn { get; set; }

    /// <summary>内置场景固定键：git / docker / powershell / vscode / sql / linux。</summary>
    public string? BuiltInKey { get; set; }

    public string CreatedAt { get; set; } = DateTimeOffset.Now.ToString("O");

    public string UpdatedAt { get; set; } = DateTimeOffset.Now.ToString("O");

    public List<TipItem> Items { get; set; } = new();
}
