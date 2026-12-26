using Starcloud.KernelCore.Bootstrap;
using Starcloud.KernelCore.Update.consts;

namespace Starcloud.KernelCore.Update;

public class KernelLauncher
{
    public void Run()
    {
        HttpClient checkUpdateHttpClient =  new HttpClient();
        new CheckUpdate(UpdateConst.UPDATE_URL.AbsolutePath,"lastest",checkUpdateHttpClient).CheckAsync();
    }
}