#if !LoadsonAPI
using Microsoft.Win32.SafeHandles;
using System;
using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;

namespace LoadsonInternal.Net
{
    internal static class WinHttp
    {
        private const string Library = "winhttp.dll";
        private const int Secure = 0x00800000;
        private const int EscapeDisable = 0x40;
        private const int DisableFeature = 63;
        private const int DisableCookies = 1, DisableRedirects = 2, DisableAuthentication = 4;
        private const int QueryStatusCode = 19, QueryNumber = 0x20000000;

        private sealed class Handle : SafeHandleZeroOrMinusOneIsInvalid
        {
            public Handle() : base(true) { }
            protected override bool ReleaseHandle() => WinHttpCloseHandle(handle);
        }

        [DllImport(Library, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern Handle WinHttpOpen(string agent, int access, string proxy, string bypass, int flags);
        [DllImport(Library, SetLastError = true)]
        private static extern bool WinHttpSetTimeouts(Handle session, int resolve, int connect, int send, int receive);
        [DllImport(Library, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern Handle WinHttpConnect(Handle session, string server, ushort port, int reserved);
        [DllImport(Library, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern Handle WinHttpOpenRequest(Handle connection, string method, string path,
            string version, string referer, IntPtr acceptTypes, int flags);
        [DllImport(Library, SetLastError = true)]
        private static extern bool WinHttpSetOption(Handle request, int option, ref int value, int length);
        [DllImport(Library, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern bool WinHttpSendRequest(Handle request, string headers, int headerLength,
            IntPtr body, int length, int total, IntPtr context);
        [DllImport(Library, SetLastError = true)]
        private static extern bool WinHttpReceiveResponse(Handle request, IntPtr reserved);
        [DllImport(Library, SetLastError = true)]
        private static extern bool WinHttpQueryHeaders(Handle request, int query, IntPtr name,
            out int status, ref int size, IntPtr index);
        [DllImport(Library, SetLastError = true)]
        private static extern bool WinHttpReadData(Handle request, [Out] byte[] buffer, int size, out int read);
        [DllImport(Library)]
        private static extern bool WinHttpCloseHandle(IntPtr handle);

        private static void Check(bool success)
        {
            if (!success)
                throw new WebException("WinHTTP request failed.", new Win32Exception(Marshal.GetLastWin32Error()));
        }

        internal static int Send(Request input)
        {
            using (var session = WinHttpOpen("Loadson.Net", 0, null, null, 0))
            {
                Check(!session.IsInvalid);
                int ms = input.Timeout;
                Check(WinHttpSetTimeouts(session, ms, ms, ms, ms));
                using (var connection = WinHttpConnect(session, input.Url.IdnHost, (ushort)input.Url.Port, 0))
                {
                    Check(!connection.IsInvalid);
                    using (var request = WinHttpOpenRequest(connection, input.Method, input.Url.PathAndQuery,
                        null, null, IntPtr.Zero, Secure | EscapeDisable))
                    {
                        Check(!request.IsInvalid);
                        return Transfer(request, input);
                    }
                }
            }
        }

        private static int Transfer(Handle request, Request input)
        {
            int disabled = DisableCookies | DisableRedirects | DisableAuthentication;
            Check(WinHttpSetOption(request, DisableFeature, ref disabled, sizeof(int)));
            string headers = string.Join("\r\n", input.Headers);
            int length = input.Body?.Length ?? 0;
            // WinHTTP may reuse the buffer until WinHttpReceiveResponse completes.
            var pin = default(GCHandle);
            try
            {
                if (length > 0) pin = GCHandle.Alloc(input.Body, GCHandleType.Pinned);
                Check(WinHttpSendRequest(request, headers, headers.Length,
                    pin.IsAllocated ? pin.AddrOfPinnedObject() : IntPtr.Zero, length, length, IntPtr.Zero));
                Check(WinHttpReceiveResponse(request, IntPtr.Zero));
            }
            finally
            {
                if (pin.IsAllocated) pin.Free();
            }

            int size = sizeof(int);
            Check(WinHttpQueryHeaders(request, QueryStatusCode | QueryNumber, IntPtr.Zero,
                out int status, ref size, IntPtr.Zero));
            byte[] buffer = new byte[16384];
            while (true)
            {
                input.Cancellation.ThrowIfCancellationRequested();
                Check(WinHttpReadData(request, buffer, buffer.Length, out int read));
                if (read == 0) return status;
                input.Write(buffer, read);
            }
        }
    }
}
#endif
