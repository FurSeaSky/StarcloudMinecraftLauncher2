namespace Starcloud.Ipc.exception;

public sealed class IpcConnectionClosedException : IpcException
{
    public IpcConnectionClosedException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
