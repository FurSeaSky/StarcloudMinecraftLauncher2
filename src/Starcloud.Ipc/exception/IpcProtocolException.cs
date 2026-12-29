using Starcloud.Ipc.enums;

namespace Starcloud.Ipc.exception;

public sealed class IpcProtocolException : IpcException
{
    public IpcErrorCode ErrorCode { get; }

    public IpcProtocolException(IpcErrorCode errorCode, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
    }
}