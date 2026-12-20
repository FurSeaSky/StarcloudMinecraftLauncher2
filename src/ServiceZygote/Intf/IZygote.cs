namespace ServiceZygote.Intf;

public interface IZygote
{
    public void Initialize();
    public void StartZygote();
    public void StopZygote();
}