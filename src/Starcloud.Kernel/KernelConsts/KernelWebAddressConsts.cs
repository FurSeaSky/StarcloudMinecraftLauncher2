namespace Starcloud.Kernel.KernelConsts;

public static class KernelWebAddressConsts
{
    public static readonly Uri BaseUrl = new Uri("https://starcloudfur.cn");
    public static readonly Uri UpdateUrl = new Uri(BaseUrl,"downloads");
    public enum UpdateType
    {
        LATEST,
        LATEST_PUBLC_BETA,
        LATEST_BETA,
        LATEST_ALPHA,
        LATEST_PRE_ALPHA,
    }
}