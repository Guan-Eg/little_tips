using System.Globalization;
using System.Text;
using System.Text.Json;
using ExcelDataReader;
using LittleTips.Models;

namespace LittleTips.Services;

/// <summary>导入解析的致命错误：整份文件不导入任何数据。</summary>
public sealed class ImportException : Exception
{
    public ImportException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

public interface IImportService
{
    /// <summary>按扩展名解析文件，做表头映射与逐行校验；只读不写。</summary>
    ImportPreview Parse(string filePath);
}

/// <summary>导入解析（CSV / JSON / Excel），规则见《04-导入格式约定.md》。</summary>
public sealed class ImportService : IImportService
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public const int MaxDataRows = 5000;
    public const int MaxNameLength = 100;
    public const int MaxCommandLength = 4000;
    public const int MaxRemarkLength = 1000;

    private static readonly string[] NameAliases = { "功能名称", "功能", "名称", "标题", "name", "title" };
    private static readonly string[] CommandAliases = { "快捷指令", "指令", "命令", "快捷键", "command", "cmd", "shortcut" };
    private static readonly string[] RemarkAliases = { "备注", "说明", "描述", "remark", "note", "description", "comment" };

    static ImportService()
    {
        // .xls（BIFF8）与 GB18030 CSV 需要代码页支持
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public ImportPreview Parse(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ImportException("E_FILE_NOT_FOUND", "未选择文件");

        var info = new FileInfo(filePath);
        if (!info.Exists) throw new ImportException("E_FILE_NOT_FOUND", "文件不存在或已被移动");
        if (info.Length > MaxFileBytes) throw new ImportException("E_FILE_TOO_LARGE", "文件过大（超过 5 MB），请拆分后导入");

        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".csv" => ParseCsv(filePath),
            ".json" => ParseJson(filePath),
            ".xlsx" or ".xls" => ParseExcel(filePath),
            _ => throw new ImportException("E_UNSUPPORTED_FORMAT", "仅支持 .xlsx / .xls / .csv / .json 文件")
        };
    }

    #region CSV

    private static ImportPreview ParseCsv(string filePath)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(filePath);
        }
        catch (IOException ex)
        {
            throw MapIoException(ex);
        }
        catch (UnauthorizedAccessException)
        {
            throw new ImportException("E_FILE_LOCKED", "无法读取文件，请检查权限或关闭占用程序后重试");
        }

        var text = DecodeText(bytes);
        var delimiter = DetectDelimiter(text);
        var rows = ParseDelimitedRows(text, delimiter);
        var nonEmpty = rows.Where(r => r.Cells.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (nonEmpty.Count == 0) throw new ImportException("E_COLUMN_MISSING", "未找到『功能名称』或『快捷指令』列（文件为空）");

        var header = nonEmpty[0];
        var preview = new ImportPreview();
        var columns = MapColumns(header.Cells, preview);
        var dataRows = nonEmpty.Skip(1).ToList();
        if (dataRows.Count > MaxDataRows) throw new ImportException("E_ROW_LIMIT", "单次最多导入 5000 行");

        foreach (var row in dataRows)
        {
            var name = CellAt(row.Cells, columns.Name);
            var command = CellAt(row.Cells, columns.Command);
            var remark = CellAt(row.Cells, columns.Remark);
            AddRow(preview, name, command, remark, $"第 {row.Line} 行");
        }

        return preview;
    }

    private static string DecodeText(byte[] bytes)
    {
        if (bytes.Length == 0) return string.Empty;

        // BOM 优先
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            try
            {
                return Encoding.GetEncoding("GB18030", EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)
                    .GetString(bytes);
            }
            catch (Exception ex) when (ex is DecoderFallbackException or ArgumentException)
            {
                throw new ImportException("E_ENCODING", "文件编码无法识别，请另存为 UTF-8 后重试");
            }
        }
    }

    private static char DetectDelimiter(string text)
    {
        var i = 0;
        while (i < text.Length)
        {
            // 跳过空白行
            while (i < text.Length && (text[i] == '\r' || text[i] == '\n' || char.IsWhiteSpace(text[i]))) i++;
            if (i >= text.Length) return ',';
            break;
        }

        var counts = new Dictionary<char, int> { [','] = 0, [';'] = 0, ['\t'] = 0 };
        var inQuotes = false;
        for (; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"') i++;
                else inQuotes = !inQuotes;
                continue;
            }

            if (inQuotes) continue;
            if (c == '\r' || c == '\n') break;
            if (counts.ContainsKey(c)) counts[c]++;
        }

        return counts.OrderByDescending(kv => kv.Value).First().Key;
    }

    private sealed record ParsedRow(int Line, List<string> Cells);

    private static List<ParsedRow> ParseDelimitedRows(string text, char delimiter)
    {
        var rows = new List<ParsedRow>();
        var cells = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var rowStartLine = 1;

        void FlushRow()
        {
            cells.Add(field.ToString());
            field.Clear();
            rows.Add(new ParsedRow(rowStartLine, cells));
            cells = new List<string>();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else if (c == '\r')
                {
                    if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                    field.Append('\n');
                    line++;
                }
                else if (c == '\n')
                {
                    field.Append('\n');
                    line++;
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            if (c == '"' && field.Length == 0)
            {
                inQuotes = true;
            }
            else if (c == delimiter)
            {
                cells.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                FlushRow();
                line++;
                rowStartLine = line;
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || cells.Count > 0) FlushRow();
        return rows;
    }

    private static string CellAt(List<string> cells, int index) =>
        index >= 0 && index < cells.Count ? cells[index] : string.Empty;

    #endregion

    #region JSON

    private static ImportPreview ParseJson(string filePath)
    {
        string json;
        try
        {
            var bytes = File.ReadAllBytes(filePath);
            json = DecodeText(bytes);
        }
        catch (IOException ex)
        {
            throw MapIoException(ex);
        }
        catch (UnauthorizedAccessException)
        {
            throw new ImportException("E_FILE_LOCKED", "无法读取文件，请检查权限或关闭占用程序后重试");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
        }
        catch (JsonException)
        {
            throw new ImportException("E_JSON_SHAPE", "JSON 格式错误，请检查文件内容或参考导入模板");
        }

        using (document)
        {
            var root = document.RootElement;
            var preview = new ImportPreview();
            JsonElement items;

            if (root.ValueKind == JsonValueKind.Array)
            {
                items = root;
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                if (TryGetPropertyIgnoreCase(root, "items", out var itemsElement) && itemsElement.ValueKind == JsonValueKind.Array)
                {
                    items = itemsElement;
                    if (TryGetPropertyIgnoreCase(root, "scenario", out var scenarioElement) &&
                        scenarioElement.ValueKind == JsonValueKind.String)
                    {
                        var suggested = scenarioElement.GetString()?.Trim();
                        if (!string.IsNullOrEmpty(suggested)) preview.SuggestedScenarioName = suggested;
                    }
                }
                else
                {
                    throw new ImportException("E_JSON_SHAPE", "JSON 结构不受支持（缺少 items 数组），请参考导入模板");
                }
            }
            else
            {
                throw new ImportException("E_JSON_SHAPE", "JSON 结构不受支持，请参考导入模板");
            }

            var index = 0;
            var anyNameKey = false;
            var anyCommandKey = false;

            foreach (var element in items.EnumerateArray())
            {
                index++;
                if (element.ValueKind != JsonValueKind.Object)
                {
                    preview.Issues.Add(new ImportIssue
                    {
                        Code = "E_ROW_INCOMPLETE",
                        Message = $"第 {index} 项：不是对象，已跳过"
                    });
                    preview.FailedRows++;
                    continue;
                }

                var name = string.Empty;
                var command = string.Empty;
                var remark = string.Empty;
                var nameSet = false;
                var commandSet = false;
                var remarkSet = false;

                foreach (var property in element.EnumerateObject())
                {
                    var key = NormalizeHeader(property.Name);
                    var value = JsonValueToString(property.Value);

                    if (!nameSet && NameAliases.Contains(key))
                    {
                        name = value;
                        nameSet = true;
                        anyNameKey = true;
                    }
                    else if (!commandSet && CommandAliases.Contains(key))
                    {
                        command = value;
                        commandSet = true;
                        anyCommandKey = true;
                    }
                    else if (!remarkSet && RemarkAliases.Contains(key))
                    {
                        remark = value;
                        remarkSet = true;
                    }
                }

                AddRow(preview, name, command, remark, $"第 {index} 项");
            }

            if (index > 0 && (!anyNameKey || !anyCommandKey))
                throw new ImportException("E_COLUMN_MISSING", "未找到『功能名称』或『快捷指令』列");

            return preview;
        }
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name.Trim(), name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string JsonValueToString(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => value.GetRawText(),
        _ => string.Empty
    };

    #endregion

    #region Excel

    private static ImportPreview ParseExcel(string filePath)
    {
        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = ExcelReaderFactory.CreateReader(stream);

            do
            {
                var sheetRows = new List<(int RowNumber, List<string> Cells)>();
                while (reader.Read())
                {
                    var rowNumber = reader.Depth + 1;
                    var cells = new List<string>(reader.FieldCount);
                    for (var i = 0; i < reader.FieldCount; i++)
                        cells.Add(FormatCell(reader.GetValue(i)));

                    if (cells.Any(c => !string.IsNullOrWhiteSpace(c)))
                        sheetRows.Add((rowNumber, cells));
                }

                if (sheetRows.Count == 0) continue; // 跳过空 Sheet，取首个非空 Sheet

                var preview = new ImportPreview();
                var columns = MapColumns(sheetRows[0].Cells, preview);
                var dataRows = sheetRows.Skip(1).ToList();
                if (dataRows.Count > MaxDataRows) throw new ImportException("E_ROW_LIMIT", "单次最多导入 5000 行");

                foreach (var row in dataRows)
                {
                    var name = CellAt(row.Cells, columns.Name);
                    var command = CellAt(row.Cells, columns.Command);
                    var remark = CellAt(row.Cells, columns.Remark);
                    AddRow(preview, name, command, remark, $"第 {row.RowNumber} 行");
                }

                return preview;
            }
            while (reader.NextResult());

            throw new ImportException("E_COLUMN_MISSING", "未找到『功能名称』或『快捷指令』列（文件为空）");
        }
        catch (ImportException)
        {
            throw;
        }
        catch (IOException ex)
        {
            throw MapIoException(ex);
        }
        catch (UnauthorizedAccessException)
        {
            throw new ImportException("E_FILE_LOCKED", "无法读取文件，请检查权限或关闭占用程序后重试");
        }
        catch (Exception ex)
        {
            throw new ImportException("E_UNSUPPORTED_FORMAT", $"无法解析 Excel 文件：{ex.Message}");
        }
    }

    private static string FormatCell(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        double number => Math.Abs(number - Math.Round(number)) < 1e-9
            ? ((long)Math.Round(number)).ToString(CultureInfo.InvariantCulture)
            : number.ToString("G15", CultureInfo.InvariantCulture),
        float single => single.ToString("G7", CultureInfo.InvariantCulture),
        decimal money => money.ToString(CultureInfo.InvariantCulture),
        DateTime date => date.TimeOfDay == TimeSpan.Zero
            ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    private static ImportException MapIoException(IOException ex)
    {
        var code = ex.HResult & 0xFFFF;
        return code is 32 or 33
            ? new ImportException("E_FILE_LOCKED", "文件被其他程序占用，请关闭后重试")
            : new ImportException("E_FILE_READ", $"读取文件失败：{ex.Message}");
    }

    #endregion

    #region 表头映射与行校验

    private sealed record ColumnMap(int Name, int Command, int Remark);

    private static ColumnMap MapColumns(List<string> header, ImportPreview preview)
    {
        var name = -1;
        var command = -1;
        var remark = -1;

        for (var i = 0; i < header.Count; i++)
        {
            var normalized = NormalizeHeader(header[i]);
            if (normalized.Length == 0) continue;

            if (NameAliases.Contains(normalized))
            {
                if (name < 0) name = i;
                else AddDuplicateHeaderWarning(preview, header[i]);
            }
            else if (CommandAliases.Contains(normalized))
            {
                if (command < 0) command = i;
                else AddDuplicateHeaderWarning(preview, header[i]);
            }
            else if (RemarkAliases.Contains(normalized))
            {
                if (remark < 0) remark = i;
                else AddDuplicateHeaderWarning(preview, header[i]);
            }
        }

        if (name < 0 || command < 0)
            throw new ImportException("E_COLUMN_MISSING", "未找到『功能名称』或『快捷指令』列");

        return new ColumnMap(name, command, remark);
    }

    private static void AddDuplicateHeaderWarning(ImportPreview preview, string rawHeader) =>
        preview.Issues.Add(new ImportIssue
        {
            Code = "W_DUPLICATE_HEADER",
            Message = $"表头『{rawHeader.Trim()}』重复，已使用最左侧列",
            IsWarning = true
        });

    private static string NormalizeHeader(string? value) => (value ?? string.Empty)
        .Replace("\uFEFF", string.Empty)
        .Replace('（', '(')
        .Replace('）', ')')
        .Trim()
        .ToLowerInvariant();

    private static void AddRow(ImportPreview preview, string rawName, string rawCommand, string rawRemark, string location)
    {
        var name = rawName.Trim();
        var command = rawCommand.Trim();
        var remark = rawRemark.Trim();

        if (name.Length == 0 || command.Length == 0)
        {
            var missing = name.Length == 0 ? "功能名称" : "快捷指令";
            preview.Issues.Add(new ImportIssue
            {
                Code = "E_ROW_INCOMPLETE",
                Message = $"{location}：缺少{missing}，已跳过"
            });
            preview.FailedRows++;
            return;
        }

        if (preview.Items.Count + preview.FailedRows >= MaxDataRows)
            throw new ImportException("E_ROW_LIMIT", "单次最多导入 5000 行");

        if (name.Length > MaxNameLength)
        {
            name = Truncate(name, MaxNameLength);
            AddTooLongWarning(preview, location, "功能名称", MaxNameLength);
        }

        if (command.Length > MaxCommandLength)
        {
            command = Truncate(command, MaxCommandLength);
            AddTooLongWarning(preview, location, "快捷指令", MaxCommandLength);
        }

        if (remark.Length > MaxRemarkLength)
        {
            remark = Truncate(remark, MaxRemarkLength);
            AddTooLongWarning(preview, location, "备注", MaxRemarkLength);
        }

        preview.Items.Add(new TipItem
        {
            Name = name,
            Command = command,
            Remark = remark.Length == 0 ? null : remark
        });
    }

    private static void AddTooLongWarning(ImportPreview preview, string location, string field, int limit) =>
        preview.Issues.Add(new ImportIssue
        {
            Code = "E_ROW_TOO_LONG",
            Message = $"{location}：{field}超过 {limit} 字符，已截断",
            IsWarning = true
        });

    private static string Truncate(string value, int maxLength) => value[..maxLength];

    #endregion
}
