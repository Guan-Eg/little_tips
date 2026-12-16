using System.Text;

namespace LittleTips.Helpers;

/// <summary>原子写：先写临时文件，再替换目标文件，异常中断不产生半截文件。</summary>
public static class AtomicFile
{
    public static void WriteAllText(string targetPath, string content, string? backupPath = null)
    {
        var directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        var tempPath = targetPath + ".tmp";
        File.WriteAllText(tempPath, content, new UTF8Encoding(false));

        if (File.Exists(targetPath))
        {
            if (!string.IsNullOrEmpty(backupPath))
            {
                var backupDirectory = Path.GetDirectoryName(backupPath);
                if (!string.IsNullOrEmpty(backupDirectory)) Directory.CreateDirectory(backupDirectory);
            }

            File.Replace(tempPath, targetPath, backupPath, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tempPath, targetPath);
        }
    }

    /// <summary>保留目录下最近 keep 份匹配前缀的备份文件。</summary>
    public static void PruneBackups(string directory, string prefix, int keep)
    {
        if (!Directory.Exists(directory)) return;

        var files = new DirectoryInfo(directory)
            .GetFiles(prefix + "*")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Skip(keep)
            .ToList();

        foreach (var file in files)
        {
            try
            {
                file.Delete();
            }
            catch (IOException)
            {
                // 备份清理失败不影响主流程
            }
        }
    }
}
