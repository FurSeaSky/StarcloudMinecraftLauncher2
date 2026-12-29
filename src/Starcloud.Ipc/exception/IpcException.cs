namespace Starcloud.Ipc.exception;

public class IpcException : Exception
{
    public IpcException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
