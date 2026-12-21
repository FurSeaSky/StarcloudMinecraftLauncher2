namespace Starcloud.Kernel.KernelConsts;

public static class KernelWebAddressConsts
{
    public static readonly Uri BaseUrl = new("https://starcloudfur.cn");
    public static readonly Uri UpdateUrl = new(BaseUrl, "downloads");

    public enum UpdateType
    {
        LATEST,
        LATEST_PUBLC_BETA,
        LATEST_PUBLIC_BETA = LATEST_PUBLC_BETA,
        LATEST_BETA,
        LATEST_ALPHA,
        LATEST_PRE_ALPHA,
    }

    public static string ManifestFileName(UpdateType type) => type switch
    {
        UpdateType.LATEST_PUBLC_BETA => "latest-public-beta.json",
        UpdateType.LATEST_BETA => "latest-beta.json",
        UpdateType.LATEST_ALPHA => "latest-alpha.json",
        UpdateType.LATEST_PRE_ALPHA => "latest-pre-alpha.json",
        _ => "latest.json",
    };

    public static Uri ManifestUrl(UpdateType type) =>
        new(UpdateUrl.AbsoluteUri.TrimEnd('/') + "/" + ManifestFileName(type));
}
