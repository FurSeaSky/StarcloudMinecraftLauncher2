using Starcloud.UI.Host.ViewModels;

namespace Starcloud.UI.Host.Services;

// TODO(frontend): 真实数据由 Zygote 服务经前端 IPC 提供；这里集中存放页面假数据。
public static class FakeData
{
    public static IReadOnlyList<LocalVersionItem> Versions { get; } =
    [
        new LocalVersionItem { Id = "1.20.1", KindText = "原版", Category = "正式版", SizeText = "312 MB", LastPlayedText = "2026-12-20 21:30", Pinned = true, Favorite = true },
        new LocalVersionItem { Id = "1.21.4", KindText = "原版", Category = "正式版", SizeText = "428 MB", LastPlayedText = "从未" },
        new LocalVersionItem { Id = "1.20.1-forge", KindText = "Forge", Category = "正式版", Isolated = true, SizeText = "512 MB", LastPlayedText = "2026-12-18 19:02" },
    ];
}

public static class FakeVersions
{
    public static IReadOnlyList<LocalVersionItem> All => FakeData.Versions;
}
