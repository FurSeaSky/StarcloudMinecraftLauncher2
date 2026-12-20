using Starcloud.Kernel.KernelConsts;

namespace Starcloud.Kernel.KernelFeatures;

public class CheckUpdate
{
    public bool HasUpdate()
    {
        return false;
    }

    public KernelWebAddressConsts.UpdateType getSelectUpdateType()
    {
        return KernelWebAddressConsts.UpdateType.LATEST;
    }


    public void Update(KernelWebAddressConsts.UpdateType ut = KernelWebAddressConsts.UpdateType.LATEST)
    {
        
    }
}