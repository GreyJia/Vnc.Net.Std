using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Vnc.Net.Std
{
    internal static class SocketExtension
    {
        /// <summary>
        /// 异步发送数据（封装 SocketAsyncEventArgs 模式）
        /// </summary>
        public static Task<int> SendAsync(this Socket socket, byte[] buffer, SocketFlags flags, CancellationToken token)
        {
            return socket.SendAsync(buffer, 0, buffer.Length, flags, token);
        }
        public static ValueTask<int> SendValueTaskAsync(this Socket socket, byte[] buffer, SocketFlags flags, CancellationToken token)
        {
            return new ValueTask<int>(SendAsync(socket, buffer, flags, token));
        }
        /// <summary>
        /// 异步发送数据（指定偏移量和长度）
        /// </summary>
        public static Task<int> SendAsync(this Socket socket, byte[] buffer, int offset, int count, SocketFlags flags, CancellationToken token)
        {
            if (socket == null) throw new ArgumentNullException(nameof(socket));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset + count > buffer.Length)
                throw new ArgumentOutOfRangeException();

            // 初始化事件参数
            var args = new SocketAsyncEventArgs
            {
                SocketFlags = flags
            };
            args.SetBuffer(buffer, offset, count);
            var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            // 注册取消回调
            var cancellationRegistration = token.Register(() =>
            {
                tcs.TrySetCanceled(token);
            }, useSynchronizationContext: false);

            // 完成回调处理
            args.Completed += (sender, e) =>
            {
                try
                {
                    cancellationRegistration.Dispose(); // 释放取消注册
                    if (e.SocketError == SocketError.Success)
                    {
                        tcs.TrySetResult(e.BytesTransferred);
                    }
                    else
                    {
                        tcs.TrySetException(new SocketException((int)e.SocketError));
                    }
                }
                finally
                {
                    args.Dispose(); // 释放事件参数
                }
            };

            // 发起异步操作
            bool isPending = socket.SendAsync(args);
            if (!isPending)
            {
                // 操作同步完成，直接处理结果
                if (tcs.Task.IsCanceled)
                    return tcs.Task;

                if (args.SocketError == SocketError.Success)
                    tcs.SetResult(args.BytesTransferred);
                else
                    tcs.SetException(new SocketException((int)args.SocketError));
            }

            return tcs.Task;
        }

        /// <summary>
        /// 异步接收数据（封装 SocketAsyncEventArgs 模式）
        /// </summary>
        public static Task<int> ReceiveAsync(this Socket socket, byte[] buffer, SocketFlags flags, CancellationToken token)
        {
            return socket.ReceiveAsync(buffer, 0, buffer.Length, flags, token);
        }

        /// <summary>
        /// 异步接收数据（指定偏移量和长度）
        /// </summary>
        public static Task<int> ReceiveAsync(this Socket socket, byte[] buffer, int offset, int count, SocketFlags flags, CancellationToken token)
        {
            if (socket == null) throw new ArgumentNullException(nameof(socket));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset + count > buffer.Length)
                throw new ArgumentOutOfRangeException();

            var args = new SocketAsyncEventArgs
            {
                SocketFlags = flags
            };
            args.SetBuffer(buffer, offset, count);
            var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            // 取消逻辑
            var cancellationRegistration = token.Register(() =>
            {
                tcs.TrySetCanceled(token);
            }, useSynchronizationContext: false);

            // 完成回调
            args.Completed += (sender, e) =>
            {
                try
                {
                    cancellationRegistration.Dispose();
                    if (e.SocketError == SocketError.Success)
                    {
                        tcs.TrySetResult(e.BytesTransferred);
                    }
                    else
                    {
                        tcs.TrySetException(new SocketException((int)e.SocketError));
                    }
                }
                finally
                {
                    args.Dispose();
                }
            };

            // 发起操作
            bool isPending = socket.ReceiveAsync(args);
            if (!isPending)
            {
                // 操作同步完成，直接处理结果
                if (tcs.Task.IsCanceled)
                    return tcs.Task;

                if (args.SocketError == SocketError.Success)
                    tcs.SetResult(args.BytesTransferred);
                else
                    tcs.SetException(new SocketException((int)args.SocketError));
            }

            return tcs.Task;
        }
    }
}
