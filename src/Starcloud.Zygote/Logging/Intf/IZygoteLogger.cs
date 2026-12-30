namespace Starcloud.Zygote.Logging.Intf;


public interface IZygoteLogger
{
    void Trace(string message);

    void Debug(string message);

    void Info(string message);

    void Warn(string message);

    void Error(string message);

    void Error(string message, Exception exception);
}
