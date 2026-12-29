namespace Starcloud.Ipc.enums;

public enum IpcErrorCode
{
    InvalidMessage,
    ProtocolMismatch,
    MessageTooLarge,
    UnknownMessageType,
    TransportFailure,
    ConnectionClosed,
    HandlerFailed,
}
