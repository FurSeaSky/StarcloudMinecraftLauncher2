using Starcloud.Kernel.KernelFeatures;

namespace Starcloud.Kernel;

public class KernelEntry
{
    public void Start()
    {
        CheckUpdate cu = new CheckUpdate();
        if (cu.HasUpdate())
        {
            cu.Update(cu.getSelectUpdateType());
            Environment.Exit(0);
        }
        
    }
}