using System.Text;
using LittleTips.Services;
using Xunit;

namespace LittleTips.Tests;

public class ImportServiceTests
{
    private static readonly ImportService Service = new();

    private static string WriteTemp(TestWorkspace workspace, string name, string content, Encoding? encoding = null)
    {
        var path = Path.Combine(workspace.Root, name);
        File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    [Fact]
    public void ParseCsv_TemplateFile_ReadsRowsAndEmptyRemark()
    {
        using var workspace = new TestWorkspace();
        var template = Directory.GetFiles(AppContext.BaseDirectory, "import-template.csv", SearchOption.AllDirectories).First();
        var preview = Service.Parse(template);

        Assert.Equal(4, preview.Items.Count);
        Assert.Equal("撤销最近一次提交（保留改动）", preview.Items[0].Name);
        Assert.Equal("git reset --soft HEAD~1", preview.Items[0].Command);
        Assert.NotNull(preview.Items[0].Remark);
        Assert.Null(preview.Items[1].Remark);
        Assert.Contains("grep -v", preview.Items[3].Command);
        Assert.Equal(0, preview.FailedRows);
    }

    [Fact]
    public void ParseCsv_SupportsQuotedMultilineAndSemicolonDelimiter()
    {
        using var workspace = new TestWorkspace();
        var csv = "名称;命令;说明\r\n" +
                  "多行命令;\"echo a\r\necho b\";\"带 \"\"引号\"\" 的说明\"\r\n" +
                  "普通命令;ls -la;\r\n";
        var preview = Service.Parse(WriteTemp(workspace, "multi.csv", csv, new UTF8Encoding(true)));

        Assert.Equal(2, preview.Items.Count);
        Assert.Equal("echo a\necho b", preview.Items[0].Command);
        Assert.Equal("带 \"引号\" 的说明", preview.Items[0].Remark);
        Assert.Equal("ls -la", preview.Items[1].Command);
    }

    [Fact]
    public void ParseCsv_Gb18030Encoding_FallsBackCorrectly()
    {
        using var workspace = new TestWorkspace();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var csv = "功能名称,快捷指令,备注\r\n查看状态,git status,工作区状态\r\n";
        var path = WriteTemp(workspace, "gbk.csv", csv, Encoding.GetEncoding("GB18030"));

        var preview = Service.Parse(path);

        Assert.Single(preview.Items);
        Assert.Equal("查看状态", preview.Items[0].Name);
        Assert.Equal("工作区状态", preview.Items[0].Remark);
    }

    [Fact]
    public void ParseCsv_ReorderedColumnsAndExtraColumn_AreMappedByAlias()
    {
        using var workspace = new TestWorkspace();
        var csv = "说明,额外列,command,title\n" +
                  "只列出容器,忽略, docker ps ,列出运行中容器\n" +
                  "忽略,忽略, ,缺少名称\n" +
                  ",忽略,,缺少指令\n";
        var preview = Service.Parse(WriteTemp(workspace, "reorder.csv", csv));

        Assert.Single(preview.Items);
        Assert.Equal("列出运行中容器", preview.Items[0].Name);
        Assert.Equal("docker ps", preview.Items[0].Command);
        Assert.Equal("只列出容器", preview.Items[0].Remark);
        Assert.Equal(2, preview.FailedRows);
        Assert.All(preview.Issues, issue => Assert.Equal("E_ROW_INCOMPLETE", issue.Code));
        Assert.Contains("第 3 行", preview.Issues[0].Message);
    }

    [Fact]
    public void ParseCsv_DuplicateHeaderAlias_WarnsAndUsesLeftmost()
    {
        using var workspace = new TestWorkspace();
        var csv = "功能名称,名称,快捷指令\ngit status,重复名称,git status\n";
        var preview = Service.Parse(WriteTemp(workspace, "dup.csv", csv));

        Assert.Single(preview.Items);
        Assert.Equal("git status", preview.Items[0].Name);
        Assert.Contains(preview.Issues, i => i.Code == "W_DUPLICATE_HEADER" && i.IsWarning);
    }

    [Fact]
    public void ParseCsv_MissingRequiredColumn_ThrowsFatal()
    {
        using var workspace = new TestWorkspace();
        var path = WriteTemp(workspace, "missing.csv", "功能名称,备注\ngit status,无指令列\n");

        var ex = Assert.Throws<ImportException>(() => Service.Parse(path));

        Assert.Equal("E_COLUMN_MISSING", ex.Code);
        Assert.Contains("快捷指令", ex.Message);
    }

    [Fact]
    public void ParseCsv_TruncatesOverlongFieldsWithWarning()
    {
        using var workspace = new TestWorkspace();
        var longName = new string('名', 120);
        var longCommand = new string('c', 4100);
        var csv = $"功能名称,快捷指令,备注\n{longName},{longCommand},{new string('r', 1100)}\n";

        var preview = Service.Parse(WriteTemp(workspace, "long.csv", csv));

        Assert.Single(preview.Items);
        Assert.Equal(100, preview.Items[0].Name.Length);
        Assert.Equal(4000, preview.Items[0].Command.Length);
        Assert.Equal(1000, preview.Items[0].Remark!.Length);
        Assert.Equal(3, preview.Issues.Count(i => i.Code == "E_ROW_TOO_LONG" && i.IsWarning));
    }

    [Fact]
    public void ParseJson_ArrayWithMixedKeys_MapsFields()
    {
        using var workspace = new TestWorkspace();
        var json = """
        [
          { "功能名称": "查看日志", "快捷指令": "docker logs -f app", "备注": "跟踪输出" },
          { "name": "进入容器", "command": "docker exec -it app sh", "remark": null },
          { "title": "清理镜像", "shortcut": "docker image prune -f" }
        ]
        """;
        var preview = Service.Parse(WriteTemp(workspace, "array.json", json));

        Assert.Equal(3, preview.Items.Count);
        Assert.Equal("查看日志", preview.Items[0].Name);
        Assert.Equal("跟踪输出", preview.Items[0].Remark);
        Assert.Null(preview.Items[1].Remark);
        Assert.Equal("清理镜像", preview.Items[2].Name);
    }

    [Fact]
    public void ParseJson_ObjectWithScenario_SuggestsNameAndSkipsIncompleteRows()
    {
        using var workspace = new TestWorkspace();
        var json = """
        {
          "scenario": "团队规范",
          "items": [
            { "功能名称": "拉取", "快捷指令": "git pull --rebase" },
            { "功能名称": "只有名称" },
            "not-an-object"
          ]
        }
        """;
        var preview = Service.Parse(WriteTemp(workspace, "scenario.json", json));

        Assert.Equal("团队规范", preview.SuggestedScenarioName);
        Assert.Single(preview.Items);
        Assert.Equal(2, preview.FailedRows);
    }

    [Fact]
    public void ParseJson_InvalidShapes_ThrowFatal()
    {
        using var workspace = new TestWorkspace();

        var ex1 = Assert.Throws<ImportException>(() => Service.Parse(WriteTemp(workspace, "bad1.json", "{\"foo\": 1}")));
        Assert.Equal("E_JSON_SHAPE", ex1.Code);

        var ex2 = Assert.Throws<ImportException>(() => Service.Parse(WriteTemp(workspace, "bad2.json", "not json")));
        Assert.Equal("E_JSON_SHAPE", ex2.Code);

        var ex3 = Assert.Throws<ImportException>(() => Service.Parse(WriteTemp(workspace, "bad3.json", "[{\"name\":\"a\"}]")));
        Assert.Equal("E_COLUMN_MISSING", ex3.Code);
    }

    [Fact]
    public void Parse_UnsupportedExtensionAndEmptyFile_ThrowFatal()
    {
        using var workspace = new TestWorkspace();
        var txt = WriteTemp(workspace, "notes.txt", "hello");
        var ex = Assert.Throws<ImportException>(() => Service.Parse(txt));
        Assert.Equal("E_UNSUPPORTED_FORMAT", ex.Code);

        var empty = WriteTemp(workspace, "empty.csv", string.Empty);
        var ex2 = Assert.Throws<ImportException>(() => Service.Parse(empty));
        Assert.Equal("E_COLUMN_MISSING", ex2.Code);
    }

    [Fact]
    public void ParseExcel_TemplateFile_ReadsFirstSheetRows()
    {
        using var workspace = new TestWorkspace();
        var template = Directory.GetFiles(AppContext.BaseDirectory, "import-template.xlsx", SearchOption.AllDirectories).First();
        var preview = Service.Parse(template);

        Assert.Equal(4, preview.Items.Count);
        Assert.Equal("列出运行中容器", preview.Items[0].Name);
        Assert.Contains("docker ps --format", preview.Items[0].Command);
        Assert.Equal("进入容器并切换工作目录", preview.Items[3].Name);
        Assert.Contains("\n", preview.Items[3].Remark);
    }
}
