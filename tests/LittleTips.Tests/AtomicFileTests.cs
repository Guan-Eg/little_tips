using LittleTips.Helpers;
using Xunit;

namespace LittleTips.Tests;

public class AtomicFileTests
{
    [Fact]
    public void WriteAllText_CreatesTargetAndLeavesNoTempFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), "LittleTips.Tests", Guid.NewGuid().ToString("N"));
        var target = Path.Combine(directory, "data.json");

        try
        {
            AtomicFile.WriteAllText(target, "{\"a\":1}");

            Assert.True(File.Exists(target));
            Assert.False(File.Exists(target + ".tmp"));
            Assert.Equal("{\"a\":1}", File.ReadAllText(target));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void WriteAllText_WhenTargetExists_KeepsPreviousVersionAsBackup()
    {
        var directory = Path.Combine(Path.GetTempPath(), "LittleTips.Tests", Guid.NewGuid().ToString("N"));
        var target = Path.Combine(directory, "data.json");
        var backup = Path.Combine(directory, "backup", "data-1.json");

        try
        {
            AtomicFile.WriteAllText(target, "old");
            AtomicFile.WriteAllText(target, "new", backup);

            Assert.Equal("new", File.ReadAllText(target));
            Assert.Equal("old", File.ReadAllText(backup));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void PruneBackups_KeepsOnlyNewestFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "LittleTips.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        try
        {
            for (var i = 0; i < 7; i++)
            {
                var file = Path.Combine(directory, $"settings-{i}.json");
                File.WriteAllText(file, i.ToString());
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(-i));
            }

            AtomicFile.PruneBackups(directory, "settings-", 5);

            Assert.Equal(5, Directory.GetFiles(directory, "settings-*.json").Length);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
