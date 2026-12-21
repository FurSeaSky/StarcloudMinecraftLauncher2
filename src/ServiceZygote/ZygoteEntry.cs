using ServiceZygote.Bootstrap;
using ServiceZygote.Intf;

namespace ServiceZygote;

public class ZygoteEntry : IZygote
{
    private readonly ZygoteHost _host;
    private bool _started;

    public ZygoteEntry(ZygoteHost host)
    {
        _host = host;
    }

    public void Initialize()
    {
        _host.Initialize();
    }

    public void StartZygote()
    {
        _host.StartAsync().GetAwaiter().GetResult();
        _started = true;
    }

    public void StopZygote()
    {
        if (!_started)
        {
            return;
        }
        _host.StopAllAsync().GetAwaiter().GetResult();
        _started = false;
    }
}
