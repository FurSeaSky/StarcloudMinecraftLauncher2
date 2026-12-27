using Starcloud.KernelCore.consts;

namespace Starcloud.KernelCore.Update.consts;

public static class UpdateConst
{
    public static readonly Uri UPDATE_URL = new Uri(KernelConsts.BaseUrl, "downloads");

    public static string ManifestFileName(ReleaseChannel channel) => channel switch
    {
        ReleaseChannel.PublicBeta => "latest-public-beta.json",
        ReleaseChannel.Beta => "latest-beta.json",
        ReleaseChannel.Alpha => "latest-alpha.json",
        ReleaseChannel.PreAlpha => "latest-pre-alpha.json",
        _ => "latest.json",
    };

    public static Uri ManifestUrl(ReleaseChannel channel) =>
        new(UPDATE_URL.AbsoluteUri.TrimEnd('/') + "/" + ManifestFileName(channel));
}
