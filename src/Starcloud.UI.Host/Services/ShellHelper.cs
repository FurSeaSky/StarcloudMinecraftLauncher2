using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Services;

public static class ShellHelper
{
    public static async Task CopyTextAsync(Visual source, string text)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(source)?.Clipboard;
            if (clipboard is null) { Toast.Show("剪贴板不可用，请手动复制。"); return; }
            await clipboard.SetTextAsync(text);
            Toast.Show("已复制到剪贴板。");
        }
        catch (Exception error)
        {
            Toast.Show($"复制失败：{error.Message}", ToastKind.Error);
        }
    }

    // TODO(frontend): 真实目录与启动能力由 Zygote 服务提供，当前仅打开本地路径。
    public static void OpenDirectory(string? path)
    {
        Toast.Show(string.IsNullOrWhiteSpace(path) ? "尚未指定目录。" : $"TODO：打开目录 {path}");
    }

    public static void OpenUri(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) { Toast.Show("链接为空。", ToastKind.Error); return; }
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception error)
        {
            Toast.Show($"打开链接失败：{error.Message}", ToastKind.Error);
        }
    }
}
