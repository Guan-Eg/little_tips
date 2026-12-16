using Windows.ApplicationModel.DataTransfer;

namespace LittleTips.Services;

/// <summary>剪贴板写入：失败时重试，最多 5 次。</summary>
public sealed class ClipboardService
{
    private const int MaxAttempts = 5;

    private readonly Logger _logger;

    public ClipboardService(Logger logger) => _logger = logger;

    public async Task<bool> TryCopyAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                var package = new DataPackage();
                package.SetText(text);
                Clipboard.SetContent(package);
                Clipboard.Flush();
                return true;
            }
            catch (Exception ex)
            {
                _logger.Warn("Clipboard", $"复制失败（第 {attempt} 次）：{ex.Message}");
                await Task.Delay(50).ConfigureAwait(true);
            }
        }

        _logger.Error("Clipboard", $"复制失败，已重试 {MaxAttempts} 次");
        return false;
    }
}
