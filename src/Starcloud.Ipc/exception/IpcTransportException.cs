namespace Starcloud.Ipc.exception;

public sealed class IpcTransportException : IpcException
{
    public IpcTransportException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}