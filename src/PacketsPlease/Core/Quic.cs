using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    /// <summary>
    /// Opens an address over HTTP/3, that is over UDP, with the client built into Windows 11.
    /// Browsers prefer this way for YouTube, so a site may work for a person while TCP connections to it are silent.
    /// Windows 10 cannot do it: the answer there is always "no".
    /// </summary>
    static class Quic
    {
        const int EnableProtocol = 133, ProtocolRequired = 145, StatusNumber = 0x20000013, Secure = 0x800000, NoProxy = 1;

        public static Task<bool> OpenAsync(Target target, TimeSpan limit) =>
            Task.Factory.StartNew(() => Open(target, (int)Math.Max(500, Math.Min(4000, limit.TotalMilliseconds))), TaskCreationOptions.LongRunning);

        static bool Open(Target target, int wait)
        {
            IntPtr session = IntPtr.Zero, server = IntPtr.Zero, request = IntPtr.Zero;
            try
            {
                int http3 = 2, yes = 1;
                session = WinHttpOpen("Mozilla/5.0 (Windows NT 10.0; Win64; x64)", NoProxy, null, null, 0);
                if (session == IntPtr.Zero || !WinHttpSetOption(session, EnableProtocol, ref http3, 4) || !WinHttpSetTimeouts(session, wait, wait, wait, wait)) return false;
                server = WinHttpConnect(session, target.Host, 443, 0);
                if (server == IntPtr.Zero) return false;
                request = WinHttpOpenRequest(server, "GET", target.Path, null, null, IntPtr.Zero, Secure);
                // without this Windows would quietly fall back to TCP
                if (request == IntPtr.Zero || !WinHttpSetOption(request, ProtocolRequired, ref yes, 4)) return false;
                if (!WinHttpSendRequest(request, IntPtr.Zero, 0, IntPtr.Zero, 0, 0, IntPtr.Zero) || !WinHttpReceiveResponse(request, IntPtr.Zero)) return false;

                int status, size = 4, total = 0;
                if (!WinHttpQueryHeaders(request, StatusNumber, IntPtr.Zero, out status, ref size, IntPtr.Zero)) return false;
                var buffer = new byte[16384];
                while (total < target.Bytes)
                {
                    if (!WinHttpReadData(request, buffer, buffer.Length, out var read)) return false;
                    if (read == 0) return status != 200;
                    total += read;
                }
                return true;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { return false; }
            finally
            {
                foreach (var handle in new[] { request, server, session }) if (handle != IntPtr.Zero) WinHttpCloseHandle(handle);
            }
        }

        [DllImport("winhttp.dll", CharSet = CharSet.Unicode)] static extern IntPtr WinHttpOpen(string agent, int access, string proxy, string bypass, int flags);
        [DllImport("winhttp.dll", CharSet = CharSet.Unicode)] static extern IntPtr WinHttpConnect(IntPtr session, string host, ushort port, int reserved);
        [DllImport("winhttp.dll", CharSet = CharSet.Unicode)] static extern IntPtr WinHttpOpenRequest(IntPtr server, string verb, string path, string version, string referrer, IntPtr types, int flags);
        [DllImport("winhttp.dll")] static extern bool WinHttpSetOption(IntPtr handle, int option, ref int value, int size);
        [DllImport("winhttp.dll")] static extern bool WinHttpSetTimeouts(IntPtr handle, int resolve, int connect, int send, int receive);
        [DllImport("winhttp.dll")] static extern bool WinHttpSendRequest(IntPtr request, IntPtr headers, int headersLength, IntPtr body, int bodyLength, int total, IntPtr context);
        [DllImport("winhttp.dll")] static extern bool WinHttpReceiveResponse(IntPtr request, IntPtr reserved);
        [DllImport("winhttp.dll")] static extern bool WinHttpQueryHeaders(IntPtr request, int what, IntPtr name, out int value, ref int size, IntPtr index);
        [DllImport("winhttp.dll")] static extern bool WinHttpReadData(IntPtr request, byte[] buffer, int size, out int read);
        [DllImport("winhttp.dll")] static extern bool WinHttpCloseHandle(IntPtr handle);
    }
}
