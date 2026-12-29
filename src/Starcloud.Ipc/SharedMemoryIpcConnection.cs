using System.Buffers.Binary;
using System.IO.MemoryMappedFiles;
using Starcloud.Ipc.consts;
using Starcloud.Ipc.enums;
using Starcloud.Ipc.exception;

namespace Starcloud.Ipc;

public sealed class SharedMemoryIpcConnection : IIpcConnection
{
    private const int Magic = 0x53434D31;
    private const int LayoutVersion = 1;
    private const int HeaderSize = 192;
    private const long ServerWriteOffset = 64;
    private const long ServerReadOffset = 72;
    private const long ClientWriteOffset = 128;
    private const long ClientReadOffset = 136;
    public const int MinCapacity = 16 * 1024;
    public const int MaxCapacity = 16 * 1024 * 1024;
    public const int DefaultCapacity = IpcProtocol.MaxMessageBytes + 4096;

    private readonly string _filePath;
    private readonly bool _isServer;
    private readonly int _capacity;
    private readonly MemoryMappedFile _map;
    private readonly MemoryMappedViewAccessor _view;
    private readonly FileStream _fileStream;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly long _outWriteOffset;
    private readonly long _outPeerReadOffset;
    private readonly long _outDataOffset;
    private readonly long _inWriteOffset;
    private readonly long _inReadOffset;
    private readonly long _inDataOffset;
    private int _disposed;

    private SharedMemoryIpcConnection(
        string filePath,
        bool isServer,
        int capacity,
        MemoryMappedFile map,
        MemoryMappedViewAccessor view,
        FileStream fileStream)
    {
        _filePath = filePath;
        _isServer = isServer;
        _capacity = capacity;
        _map = map;
        _view = view;
        _fileStream = fileStream;

        if (isServer)
        {
            _outWriteOffset = ServerWriteOffset;
            _outPeerReadOffset = ServerReadOffset;
            _outDataOffset = HeaderSize;
            _inWriteOffset = ClientWriteOffset;
            _inReadOffset = ClientReadOffset;
            _inDataOffset = HeaderSize + capacity;
        }
        else
        {
            _outWriteOffset = ClientWriteOffset;
            _outPeerReadOffset = ClientReadOffset;
            _outDataOffset = HeaderSize + capacity;
            _inWriteOffset = ServerWriteOffset;
            _inReadOffset = ServerReadOffset;
            _inDataOffset = HeaderSize;
        }
    }

    public string BackingFilePath => _filePath;

    public int Capacity => _capacity;

    public static SharedMemoryIpcConnection CreateServer(string filePath, int? capacity = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var fullPath = Path.GetFullPath(filePath);
        var resolvedCapacity = NormalizeCapacity(capacity);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        TryDeleteFile(fullPath);

        var fileSize = HeaderSize + 2L * resolvedCapacity;
        var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite);
        MemoryMappedFile? map = null;
        MemoryMappedViewAccessor? view = null;
        try
        {
            stream.SetLength(fileSize);
            map = MemoryMappedFile.CreateFromFile(
                stream,
                null,
                fileSize,
                MemoryMappedFileAccess.ReadWrite,
                HandleInheritability.None,
                leaveOpen: true);
            view = map.CreateViewAccessor(0, fileSize, MemoryMappedFileAccess.ReadWrite);
            var connection = new SharedMemoryIpcConnection(fullPath, true, resolvedCapacity, map, view, stream);
            connection.InitializeHeader();
            map = null;
            view = null;
            return connection;
        }
        catch
        {
            view?.Dispose();
            map?.Dispose();
            stream.Dispose();
            TryDeleteFile(fullPath);
            throw;
        }
    }

    public static async Task<SharedMemoryIpcConnection> ConnectAsync(
        string filePath,
        int? expectedCapacity = null,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var fullPath = Path.GetFullPath(filePath);
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(5);
        var deadline = DateTime.UtcNow + effectiveTimeout;
        var lastError = "共享内存通道尚未就绪。";

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (File.Exists(fullPath))
            {
                try
                {
                    var stream = new FileStream(fullPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                    try
                    {
                        var fileSize = stream.Length;
                        if (fileSize < HeaderSize + 2L * MinCapacity)
                        {
                            lastError = "共享内存通道文件长度无效。";
                            stream.Dispose();
                        }
                        else
                        {
                            var map = MemoryMappedFile.CreateFromFile(
                                stream,
                                null,
                                fileSize,
                                MemoryMappedFileAccess.ReadWrite,
                                HandleInheritability.None,
                                leaveOpen: true);
                            try
                            {
                                using var headerView = map.CreateViewAccessor(0, HeaderSize, MemoryMappedFileAccess.Read);
                                var magic = headerView.ReadInt32(0);
                                var version = headerView.ReadInt32(4);
                                var capacity = headerView.ReadInt32(8);
                                if (magic != Magic || version != LayoutVersion)
                                {
                                    lastError = "共享内存通道头尚未初始化。";
                                    map.Dispose();
                                    stream.Dispose();
                                }
                                else if (expectedCapacity is not null && expectedCapacity.Value != capacity)
                                {
                                    map.Dispose();
                                    stream.Dispose();
                                    throw new IpcProtocolException(
                                        IpcErrorCode.InvalidMessage,
                                        $"共享内存通道容量不匹配：期望 {expectedCapacity.Value}，实际 {capacity}。");
                                }
                                else if (capacity < MinCapacity || capacity > MaxCapacity)
                                {
                                    map.Dispose();
                                    stream.Dispose();
                                    throw new IpcProtocolException(
                                        IpcErrorCode.InvalidMessage,
                                        $"共享内存通道容量非法：{capacity}。");
                                }
                                else
                                {
                                    var view = map.CreateViewAccessor(0, fileSize, MemoryMappedFileAccess.ReadWrite);
                                    try
                                    {
                                        return new SharedMemoryIpcConnection(fullPath, false, capacity, map, view, stream);
                                    }
                                    catch
                                    {
                                        view.Dispose();
                                        map.Dispose();
                                        stream.Dispose();
                                        throw;
                                    }
                                }
                            }
                            catch (IpcProtocolException)
                            {
                                throw;
                            }
                            catch (Exception ex)
                            {
                                map.Dispose();
                                stream.Dispose();
                                lastError = $"打开共享内存通道失败：{ex.Message}";
                            }
                        }
                    }
                    catch (IpcProtocolException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        stream.Dispose();
                        lastError = $"打开共享内存通道失败：{ex.Message}";
                    }
                }
                catch (IpcProtocolException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastError = $"打开共享内存通道失败：{ex.Message}";
                }
            }

            if (DateTime.UtcNow >= deadline)
            {
                throw new IpcTransportException($"连接共享内存通道 {fullPath} 超时：{lastError}");
            }

            await Task.Delay(10, cancellationToken).ConfigureAwait(false);
        }
    }

    private void InitializeHeader()
    {
        _view.Write(0, Magic);
        _view.Write(4, LayoutVersion);
        _view.Write(8, _capacity);
        _view.Write(12, 0);
        _view.Write(ServerWriteOffset, 0L);
        _view.Write(ServerReadOffset, 0L);
        _view.Write(ClientWriteOffset, 0L);
        _view.Write(ClientReadOffset, 0L);
        Thread.MemoryBarrier();
        _view.Flush();
    }

    public async ValueTask SendAsync(IpcEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var payload = IpcMessageCodec.Encode(envelope);
        var frameLength = 4 + payload.Length;
        if (frameLength > _capacity)
        {
            throw new IpcProtocolException(
                IpcErrorCode.MessageTooLarge,
                $"共享内存消息帧长度 {frameLength} 超过通道容量 {_capacity}。");
        }

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await WriteFrameAsync(payload, frameLength, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task WriteFrameAsync(byte[] payload, int frameLength, CancellationToken cancellationToken)
    {
        var frame = new byte[frameLength];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, 4), payload.Length);
        payload.CopyTo(frame.AsSpan(4));

        var spin = new SpinWait();
        while (true)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            Thread.MemoryBarrier();
            var writeSequence = _view.ReadInt64(_outWriteOffset);
            var readSequence = _view.ReadInt64(_outPeerReadOffset);
            var available = _capacity - (writeSequence - readSequence);
            if (available >= frameLength)
            {
                WriteRing(_outDataOffset, writeSequence, frame);
                Thread.MemoryBarrier();
                _view.Write(_outWriteOffset, writeSequence + frameLength);
                Thread.MemoryBarrier();
                return;
            }

            if (spin.NextSpinWillYield)
            {
                spin.Reset();
                await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                spin.SpinOnce();
            }
        }
    }

    public async Task<IpcEnvelope?> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        var spin = new SpinWait();
        while (true)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            Thread.MemoryBarrier();
            var writeSequence = _view.ReadInt64(_inWriteOffset);
            var readSequence = _view.ReadInt64(_inReadOffset);
            var available = writeSequence - readSequence;
            if (available >= 4)
            {
                Span<byte> lengthBytes = stackalloc byte[4];
                ReadRing(_inDataOffset, readSequence, lengthBytes);
                var length = BinaryPrimitives.ReadInt32BigEndian(lengthBytes);
                if (length <= 0)
                {
                    throw new IpcProtocolException(IpcErrorCode.InvalidMessage, $"IPC 帧长度无效：{length}。");
                }

                if (length > IpcProtocol.MaxMessageBytes)
                {
                    throw new IpcProtocolException(
                        IpcErrorCode.MessageTooLarge,
                        $"IPC 帧长度 {length} 超过上限 {IpcProtocol.MaxMessageBytes}。");
                }

                if (available < 4L + length)
                {
                    throw new IpcProtocolException(IpcErrorCode.InvalidMessage, "共享内存帧数据不完整。");
                }

                var payload = new byte[length];
                ReadRing(_inDataOffset, readSequence + 4, payload);
                Thread.MemoryBarrier();
                _view.Write(_inReadOffset, readSequence + 4 + length);
                Thread.MemoryBarrier();
                return IpcMessageCodec.Decode(payload);
            }

            if (spin.NextSpinWillYield)
            {
                spin.Reset();
                await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                spin.SpinOnce();
            }
        }
    }

    private void WriteRing(long dataOffset, long sequence, ReadOnlySpan<byte> source)
    {
        var index = (int)(sequence % _capacity);
        var first = Math.Min(source.Length, _capacity - index);
        WriteBytes(dataOffset + index, source[..first]);
        var remaining = source.Length - first;
        if (remaining > 0)
        {
            WriteBytes(dataOffset, source[first..]);
        }
    }

    private void ReadRing(long dataOffset, long sequence, Span<byte> destination)
    {
        var index = (int)(sequence % _capacity);
        var first = Math.Min(destination.Length, _capacity - index);
        ReadBytes(dataOffset + index, destination[..first]);
        var remaining = destination.Length - first;
        if (remaining > 0)
        {
            ReadBytes(dataOffset, destination[first..]);
        }
    }

    private void WriteBytes(long offset, ReadOnlySpan<byte> source)
    {
        var buffer = source.ToArray();
        _view.WriteArray(offset, buffer, 0, buffer.Length);
    }

    private void ReadBytes(long offset, Span<byte> destination)
    {
        var buffer = new byte[destination.Length];
        _view.ReadArray(offset, buffer, 0, buffer.Length);
        buffer.CopyTo(destination);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        _view.Dispose();
        _map.Dispose();
        _fileStream.Dispose();
        _sendLock.Dispose();
        if (_isServer)
        {
            TryDeleteFile(_filePath);
        }

        return ValueTask.CompletedTask;
    }

    private static int NormalizeCapacity(int? capacity)
    {
        var resolved = capacity ?? DefaultCapacity;
        if (resolved < MinCapacity || resolved > MaxCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                $"共享内存通道容量必须在 {MinCapacity} 到 {MaxCapacity} 之间。");
        }

        return resolved;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
