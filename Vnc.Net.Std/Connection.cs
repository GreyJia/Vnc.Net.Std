using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipelines;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Vnc.Net.Std
{
    public class Connection
    {
        private readonly CancellationTokenSource CancelSource = new CancellationTokenSource();
        private readonly TcpClient Tcp;
        private readonly Pipe IncomingPacketsPipe;
        public readonly MonitorSnippet Section;
        private readonly ZRLEEncoding ZRLEEncoding = new ZRLEEncoding();
        private readonly RawEncoding RawEncoding = new RawEncoding();
        private readonly List<IVncHandler> Handlers = new List<IVncHandler>();
        private readonly SemaphoreSlim Lock = new SemaphoreSlim(1, 1);

        public ushort FramebufferWidth { get; private set; }
        public ushort FramebufferHeight { get; private set; }
        public PixelFormat PixelFormat { get; private set; }
        public string Name { get; private set; }

        public static readonly SecurityType[] SupportedSecurityTypes = new SecurityType[] { SecurityType.None, SecurityType.VncAuthentication };
        public static readonly VncEncoding[] SupportedEncodings = new VncEncoding[] { VncEncoding.ZRLE, VncEncoding.Raw };

        public Task Start()
        {
            return Task.Run(Loop);
        }

        public void Stop()
        {
            CancelSource.Cancel();
        }

        public async Task Attach(IVncHandler handler)
        {
            await Lock.WaitAsync();
            try
            {
                Handlers.Add(handler);
                ushort x = 0;
                ushort y = 0;
                ushort width = FramebufferWidth;
                ushort height = FramebufferHeight;
                if (Section != null)
                {
                    x = Section.X;
                    y = Section.Y;
                    width = Section.Width;
                    height = Section.Height;
                }
                SendFramebufferUpdateRequest(x, y, width, height, false);
                handler.ResolutionUpdateHandle(width, height);
            }
            finally
            {
                Lock.Release();
            }
        }

        public async Task Detach(IVncHandler handler)
        {
            await Lock.WaitAsync();
            try
            {
                Handlers.Remove(handler);
            }
            finally
            {
                Lock.Release();
            }
        }

        public Connection(TcpClient client, Pipe pipe, ServerInitMessage serverInitMessage, MonitorSnippet section)
        {
            Tcp = client;
            IncomingPacketsPipe = pipe;
            FramebufferWidth = serverInitMessage.FramebufferWidth;
            FramebufferHeight = serverInitMessage.FramebufferHeight;
            PixelFormat = serverInitMessage.PixelFormat;
            Name = serverInitMessage.Name;
            Section = section;
        }

        // 发送鼠标事件
        public void SendPointerEvent(ushort localX, ushort localY, byte buttonMask)
        {
            //var (x, y) = ConvertLocalToRemoteCoordinates(localX, localY);
            var (x, y) = (localX, localY);
            // 消息格式：1字节类型 + 1字节按钮掩码 + 2字节x坐标 + 2字节y坐标 (共6字节)
            var buffer = new byte[6];
            buffer[0] = (byte)VncClientMessageType.PointerEvent;
            buffer[1] = buttonMask; // 按钮掩码：bit0=左键, bit1=中键, bit2=右键
            BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(2), x);
            BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(4), y);

            try
            {
                Tcp.Client.Send(buffer);
            }
            catch (Exception e)
            {
                throw new VncConnectionException("发送鼠标事件失败", e);
            }
        }

        // 发送键盘事件
        public void SendKeyEvent(uint keySym, bool isPressed)
        {
            // 消息格式：1字节类型 + 1字节按下标志 + 4字节KeySym (共8字节)
            var buffer = new byte[8];
            buffer[0] = (byte)VncClientMessageType.KeyEvent;
            buffer[1] = (byte)(isPressed ? 1 : 0); // 1=按下, 0=释放
            buffer[2] = 0x00;
            buffer[3] = 0x00;
            BinaryPrimitives.WriteUInt32BigEndian(buffer.AsSpan(4, 4), keySym);

            try
            {
                Tcp.Client.Send(buffer);
            }
            catch (Exception e)
            {
                throw new VncConnectionException("发送键盘事件失败", e);
            }
        }

        private int SendFramebufferUpdateRequest(ushort x, ushort y, ushort width, ushort height, bool incremental)
        {
            var buf = new byte[10];
            buf[0] = (byte)VncClientMessageType.FramebufferUpdateRequest;
            buf[1] = (byte)(incremental ? 1 : 0);
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(2, 2), x);
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(4, 2), y);
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(6, 2), width);
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(8, 2), height);
            try
            {
                return Tcp.Client.Send(buf); //TODO ensure all bytes are sent
            }
            catch (Exception e)
            {
                throw new VncConnectionException("WriteFramebufferUpdateRequest failed", e);
            }
        }

        private async Task<int> ParseFramebufferUpdateHeader(CancellationToken token)
        {
            ReadResult result = await IncomingPacketsPipe.Reader.ReadMinBytesAsync(3, token);
            var rectanglesCount = BinaryPrimitives.ReadUInt16BigEndian(result.Buffer.Slice(1, 2).ToArray());
            IncomingPacketsPipe.Reader.AdvanceTo(result.Buffer.GetPosition(3));
            return rectanglesCount;
        }

        private async Task<(RectangleHeader, byte[])> ParseRectangle(PixelFormat format, CancellationToken token)
        {
            ReadResult result = await IncomingPacketsPipe.Reader.ReadMinBytesAsync(12, token);
            var header = ParseRectangleHeader(result.Buffer.Slice(0, 12).ToArray());
            IncomingPacketsPipe.Reader.AdvanceTo(result.Buffer.GetPosition(12));

            switch (header.Encoding)
            {
                case VncEncoding.Raw:
                    return (header, await RawEncoding.Parse(IncomingPacketsPipe.Reader, header, format, token));
                case VncEncoding.ZRLE:
                    return (header, await ZRLEEncoding.Parse(IncomingPacketsPipe.Reader, header, format, token));
                default:
                    return (header, await RawEncoding.Parse(IncomingPacketsPipe.Reader, header, format, token));
            }
        }

        private RectangleHeader ParseRectangleHeader(ReadOnlySpan<byte> span)
        {
            return new RectangleHeader(
                BinaryPrimitives.ReadUInt16BigEndian(span.Slice(0, 2)),
                BinaryPrimitives.ReadUInt16BigEndian(span.Slice(2, 2)),
                BinaryPrimitives.ReadUInt16BigEndian(span.Slice(4, 2)),
                BinaryPrimitives.ReadUInt16BigEndian(span.Slice(6, 2)),
                BinaryPrimitives.ReadInt32BigEndian(span.Slice(8, 4))
            );
        }

        private async Task Loop()
        {
            try
            {
                ushort x = 0;
                ushort y = 0;
                ushort width = FramebufferWidth;
                ushort height = FramebufferHeight;
                if (Section != null)
                {
                    x = Section.X;
                    y = Section.Y;
                    width = Section.Width;
                    height = Section.Height;
                }
                OnResolutionUpdate(width, height);
                var stopWatch = new Stopwatch();
                SendFramebufferUpdateRequest(x, y, width, height, false);
                while (!CancelSource.IsCancellationRequested)
                {
                    stopWatch.Restart();
                    var messageType = (VncServerMessageType)await IncomingPacketsPipe.Reader.ReadByteAsync(CancelSource.Token);
                    switch (messageType)
                    {
                        case VncServerMessageType.FramebufferUpdate:
                            SendFramebufferUpdateRequest(x, y, width, height, true);
                            var rectanglesCount = await ParseFramebufferUpdateHeader(CancelSource.Token);
                            var rectangles = new (RectangleHeader, byte[])[rectanglesCount];
                            for (var i = 0; i < rectanglesCount; ++i)
                            {
                                rectangles[i] = await ParseRectangle(PixelFormat, CancelSource.Token);
                            }
                            OnFramebufferUpdate(rectangles);
                            foreach (var rect in rectangles)
                            {
                                ArrayPool<byte>.Shared.Return(rect.Item2);
                            }
                            break;
                        case VncServerMessageType.Bell:
                            Debug.WriteLine($"BELL");
                            break;
                        case VncServerMessageType.ServerCutText:
                            await ParseServerCutText();
                            break;
                        case VncServerMessageType.SetColorMapEntries:
                            throw new NotImplementedException();
                        default:
                            throw new InvalidDataException();
                    }
                }
            }
            catch (TaskCanceledException) { }
        }

        private async Task ParseServerCutText()
        {
            ReadResult result = await IncomingPacketsPipe.Reader.ReadMinBytesAsync(7, CancelSource.Token);
            var length = BinaryPrimitives.ReadUInt32BigEndian(result.Buffer.Slice(3, 4).ToArray());
            IncomingPacketsPipe.Reader.AdvanceTo(result.Buffer.GetPosition(7));
            long remaining = length;
            StringBuilder builder = new StringBuilder();
            while (remaining > 0)
            {
                result = await IncomingPacketsPipe.Reader.ReadAsync(CancelSource.Token);
                long read = 0;
                foreach (var segment in result.Buffer)
                {
                    if (remaining > segment.Length)
                    {
                        builder.Append(Encoding.ASCII.GetString(segment.Span.ToArray()));
                        read += segment.Length;
                        remaining -= segment.Length;
                    }
                    else
                    {
                        builder.Append(Encoding.ASCII.GetString(segment.Span.Slice(0, (int)remaining).ToArray()));
                        read += remaining;
                        remaining -= remaining;
                        break;
                    }
                }
                IncomingPacketsPipe.Reader.AdvanceTo(result.Buffer.GetPosition(read));
                if (remaining > 0 && result.IsCompleted)
                    throw new VncConnectionException();
            }
            Debug.WriteLine($"ParseServerCutText {builder.ToString()}");
        }

        private void OnResolutionUpdate(ushort framebufferWidth, ushort framebufferHeight)
        {
            Lock.WaitAsync();
            try
            {
                foreach (var handler in Handlers)
                {
                    try
                    {
                        handler.ResolutionUpdateHandle(framebufferWidth, framebufferHeight);
                    }
                    catch (Exception e)
                    {
                        Debug.WriteLine($"{e.Message}\n{e.StackTrace}");
                    }
                }
            }
            finally
            {
                Lock.Release();
            }
        }

        private void OnFramebufferUpdate(IEnumerable<(RectangleHeader, byte[])> rectangles)
        {
            Lock.Wait();
            try
            {
                foreach (var handler in Handlers)
                {
                    try
                    {
                        handler.FramebufferUpdateHandle(rectangles);
                    }
                    catch (Exception e)
                    {
                        Debug.WriteLine($"{e.Message}\n{e.StackTrace}");
                    }
                }
            }
            finally
            {
                Lock.Release();
            }
        }

        public static async Task<Connection> ConnectAsync(string host, int port, string password, IEnumerable<SecurityType> securityTypes, MonitorSnippet section, CancellationToken token)
        {
            var tcpClient = new TcpClient
            {
                NoDelay = true
            };
            await tcpClient.ConnectAsync(host, port);
            var incomingPacketsPipe = new Pipe();
            var incomingPacketsPipeWriterTask = Task.Run(() => WriteToRfbPipeAsync(tcpClient.Client, incomingPacketsPipe.Writer));

            // Protocol Version
            var version = await ParseProtocolVersionAsync(incomingPacketsPipe.Reader, token);
            await SendProtocolVersionAsync(tcpClient.Client, token);

            // Security Types
            var theirSecurityTypes = await ParseSecurityTypesAsync(incomingPacketsPipe.Reader, token);
            if (theirSecurityTypes.Length == 0)
                throw new NoSecurityTypesException();
            if (theirSecurityTypes[0] == 0)
                //TODO read msg
                throw new RejectException();
            var securityType = SelectSecurityType(securityTypes, theirSecurityTypes);
            await SendSecurityTypeAsync(tcpClient.Client, securityType, token);

            if (securityType == SecurityType.None)
            {
                var securityResult = await ParseSecurityResultAsync(incomingPacketsPipe.Reader, token);
                if (securityResult != 0)
                    //TODO read msg
                    throw new RejectException();
            }
            else if (securityType == SecurityType.VncAuthentication)
            {
                if (password == null)
                    throw new SecurityTypesMismatchException();
                var challenge = await ParseSecurityChallengeAsync(incomingPacketsPipe.Reader, token);
                await SendSecurityResponseAsync(tcpClient.Client, EncryptHelper.EncryptChallenge(password, challenge), token);
                var securityResult = await ParseSecurityResultAsync(incomingPacketsPipe.Reader, token);
                if (securityResult != 0)
                    //TODO read msg
                    throw new RejectException();
            }

            // Finish initializing protocol with host
            await SendClientInitAsync(tcpClient.Client, true, token);
            var serverInitMessage = await ParseServerInitAsync(incomingPacketsPipe.Reader, token);
            Debug.WriteLine(serverInitMessage);
            await SendSetEncodingsMessageAsync(tcpClient.Client, SupportedEncodings);

            var connection = new Connection(tcpClient, incomingPacketsPipe, serverInitMessage, section);
            return connection;
        }


        private static readonly byte[][] SupportedServerProtocolVersions = new byte[][]
        {
            Encoding.ASCII.GetBytes("RFB 003.008\n")
        };

        private static async Task<VncVersion> ParseProtocolVersionAsync(PipeReader reader, CancellationToken token)
        {
            var result = await reader.ReadMinBytesAsync(12, token);
            bool versionOk = false;
            foreach (var supportedVersion in SupportedServerProtocolVersions)
            {
                if (result.Buffer.ForceGetReadOnlySpan(12).Slice(0, 12).ToArray().SequenceEqual(supportedVersion))
                {
                    versionOk = true;
                    break;
                }
            }
            if (!versionOk)
                throw new ProtocolVersionMismatchException();
            reader.AdvanceTo(result.Buffer.GetPosition(12));
            return VncVersion.v3_8;
        }

        private static ValueTask<int> SendProtocolVersionAsync(Socket socket, CancellationToken token)
        {
            return socket.SendValueTaskAsync(Encoding.ASCII.GetBytes($"RFB 003.008\n"), SocketFlags.None, token);
        }

        private static async Task<SecurityType[]> ParseSecurityTypesAsync(PipeReader reader, CancellationToken token)
        {
            SecurityType[] types;
            var typesLength = await reader.ReadByteAsync(token);
            if (typesLength == 0)
                throw new NoSecurityTypesException();
            types = new SecurityType[typesLength];

            for (var i = 0; i < typesLength; ++i)
            {
                types[i] = (SecurityType)await reader.ReadByteAsync(token);
            }
            return types;
        }

        private static SecurityType SelectSecurityType(IEnumerable<SecurityType> ourTypes, IEnumerable<SecurityType> theirTypes)
        {
            foreach (var theirType in theirTypes)
            {
                foreach (var ourType in ourTypes)
                {
                    if (theirType == ourType)
                    {
                        return theirType;
                    }
                }
            }
            throw new SecurityTypesMismatchException();
        }

        private static ValueTask<int> SendSecurityTypeAsync(Socket socket, SecurityType securityType, CancellationToken token)
        {
            return socket.SendValueTaskAsync(new byte[] { (byte)securityType }, SocketFlags.None, token);
        }

        private static Task<uint> ParseSecurityResultAsync(PipeReader reader, CancellationToken token)
        {
            return reader.ReadU32BEAsync(token);
        }

        private static Task<byte[]> ParseSecurityChallengeAsync(PipeReader reader, CancellationToken token)
        {
            return reader.ReadBytesAsync(16, token);
        }

        private static ValueTask<int> SendSecurityResponseAsync(Socket socket, byte[] response, CancellationToken token)
        {
            return socket.SendValueTaskAsync(response, SocketFlags.None, token); //TODO ensure everything is sent
        }

        private static ValueTask<int> SendClientInitAsync(Socket socket, bool shared, CancellationToken token)
        {
            return socket.SendValueTaskAsync(new byte[] { (byte)(shared ? 1 : 0) }, SocketFlags.None, token); //TODO ensure everything is sent
        }

        private static async Task<ServerInitMessage> ParseServerInitAsync(PipeReader reader, CancellationToken token)
        {
            var result = await reader.ReadMinBytesAsync(24, token);
            var messageBytes = result.Buffer.Slice(0, 24).ToArray();
            reader.AdvanceTo(result.Buffer.GetPosition(24));
            var nameLength = BinaryPrimitives.ReadUInt32BigEndian(messageBytes.AsSpan(20, 4));
            var nameBytes = await reader.ReadBytesAsync((int)nameLength, token);
            return new ServerInitMessage(
                BinaryPrimitives.ReadUInt16BigEndian(messageBytes.AsSpan(0, 2)),
                BinaryPrimitives.ReadUInt16BigEndian(messageBytes.AsSpan(2, 2)),
                new PixelFormat()
                {
                    BitsPerPixel = messageBytes[4],
                    Depth = messageBytes[5],
                    BigEndianFlag = messageBytes[6],
                    TrueColorFlag = messageBytes[7],
                    RedMax = BinaryPrimitives.ReadUInt16BigEndian(messageBytes.AsSpan(8, 2)),
                    GreenMax = BinaryPrimitives.ReadUInt16BigEndian(messageBytes.AsSpan(10, 2)),
                    BlueMax = BinaryPrimitives.ReadUInt16BigEndian(messageBytes.AsSpan(12, 2)),
                    RedShift = messageBytes[14],
                    GreenShift = messageBytes[15],
                    BlueShift = messageBytes[16]
                },
                Encoding.UTF8.GetString(nameBytes));
        }

        private static Task SendSetEncodingsMessageAsync(Socket socket, IList<VncEncoding> encodings)
        {
            // 构建消息缓冲区
            byte[] buf = new byte[encodings.Count * 4 + 4];
            buf[0] = (byte)VncClientMessageType.SetEncodings;
            buf[1] = 0x00;
            BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(2, 2), (ushort)encodings.Count);

            for (int i = 0; i < encodings.Count; i++)
            {
                BinaryPrimitives.WriteInt32BigEndian(buf.AsSpan(4 + 4 * i, 4), (int)encodings[i]);
            }

            // 使用 SocketAsyncEventArgs 实现异步发送
            var args = new SocketAsyncEventArgs();
            args.SetBuffer(buf, 0, buf.Length);
            var tcs = new TaskCompletionSource<bool>();

            args.Completed += (sender, e) =>
            {
                if (e.SocketError == SocketError.Success)
                    tcs.SetResult(true);
                else
                    tcs.SetException(new SocketException((int)e.SocketError));
            };

            // 发起异步操作（若同步完成则直接处理结果）
            bool isPending = socket.SendAsync(args);
            if (!isPending)
            {
                if (args.SocketError != SocketError.Success)
                    tcs.SetException(new SocketException((int)args.SocketError));
                else
                    tcs.SetResult(true);
            }

            return tcs.Task;
        }

        private static async Task WriteToRfbPipeAsync(Socket socket, PipeWriter writer)
        {
            // 租赁缓冲区和 SocketAsyncEventArgs（复用以减少分配）
            var buffer = ArrayPool<byte>.Shared.Rent(256 * 1024);
            var args = new SocketAsyncEventArgs();
            args.SetBuffer(buffer, 0, buffer.Length);
            var tcs = new TaskCompletionSource<int>();

            // 注册异步操作完成回调
            args.Completed += (sender, e) =>
            {
                if (e.SocketError == SocketError.Success)
                    tcs.SetResult(e.BytesTransferred);
                else
                    tcs.SetException(new SocketException((int)e.SocketError));
            };

            try
            {
                while (true)
                {
                    // 重置任务源和缓冲区
                    tcs = new TaskCompletionSource<int>();
                    args.SetBuffer(0, buffer.Length);

                    // 发起异步接收（若同步完成则直接获取结果）
                    bool isPending = socket.ReceiveAsync(args);
                    int bytesRead = isPending ? await tcs.Task : args.BytesTransferred;

                    if (bytesRead == 0)
                        break; // 连接关闭

                    // 将读取的数据写入管道
                    writer.Write(buffer.AsSpan(0, bytesRead));
                    FlushResult result = await writer.FlushAsync();

                    if (result.IsCompleted)
                    {
                        Debug.WriteLine("WriteToRfbPipeAsync stopping - reader is gone");
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine($"WriteToPipeAsync failed: {e}\n{e.StackTrace}");
            }
            finally
            {
                // 清理资源
                args.Dispose();
                ArrayPool<byte>.Shared.Return(buffer);
                writer.Complete();
            }

            Debug.WriteLine("WriteToRfbPipeAsync finished");
        }
    }
}
