#if !LoadsonAPI
using System;
using System.Net;
using System.Runtime.InteropServices;

namespace LoadsonInternal.Net
{
    internal sealed class CurlException : WebException
    {
        internal int Code { get; }
        internal CurlException(int code) : base("libcurl request failed with code " + code)
        {
            Code = code;
        }
    }

    internal static class Curl
    {
        private const string Library = "libcurl.so.4";
        private const int Url = 10002, CustomRequest = 10036, HttpHeader = 10023;
        private const int NoSignal = 99, TimeoutMs = 155, WriteFunction = 20011;
        private const int PostFieldSize = 60, CopyPostFields = 10165;
        private const int VerifyPeer = 64, VerifyHost = 81, FollowLocation = 52;
        private const int ResponseCode = 0x200002;
        private static readonly object initLock = new object();
        private static bool initialized;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate UIntPtr WriteCallback(IntPtr data, UIntPtr size, UIntPtr count, IntPtr context);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int curl_global_init(IntPtr flags);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr curl_easy_init();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void curl_easy_cleanup(IntPtr handle);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr curl_slist_append(IntPtr list, string value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void curl_slist_free_all(IntPtr list);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int curl_easy_perform(IntPtr handle);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int curl_easy_getinfo(IntPtr handle, int info, out IntPtr value);
        // Linux C long and pointers have the same size on both supported architectures.
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int curl_easy_setopt(IntPtr handle, int option, IntPtr value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int curl_easy_setopt(IntPtr handle, int option, string value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int curl_easy_setopt(IntPtr handle, int option, byte[] value);

        private static void Check(int result)
        {
            if (result != 0) throw new CurlException(result);
        }

        internal static int Send(Request input)
        {
            // A failed native load must be retryable after installing libcurl.
            lock (initLock)
            {
                if (!initialized)
                {
                    Check(curl_global_init((IntPtr)3));
                    initialized = true;
                }
            }
            IntPtr handle = curl_easy_init();
            if (handle == IntPtr.Zero) throw new WebException("Could not initialize libcurl.");
            IntPtr headers = IntPtr.Zero;
            WriteCallback write = null;
            try
            {
                Check(curl_easy_setopt(handle, Url, input.Url.AbsoluteUri));
                Check(curl_easy_setopt(handle, NoSignal, (IntPtr)1));
                Check(curl_easy_setopt(handle, TimeoutMs, (IntPtr)input.Timeout));
                Check(curl_easy_setopt(handle, VerifyPeer, (IntPtr)1));
                Check(curl_easy_setopt(handle, VerifyHost, (IntPtr)2));
                Check(curl_easy_setopt(handle, FollowLocation, IntPtr.Zero));

                foreach (string header in input.Headers)
                {
                    IntPtr next = curl_slist_append(headers, header);
                    if (next == IntPtr.Zero) throw new OutOfMemoryException();
                    headers = next;
                }
                Check(curl_easy_setopt(handle, HttpHeader, headers));
                if (input.Body != null)
                {
                    Check(curl_easy_setopt(handle, PostFieldSize, (IntPtr)input.Body.Length));
                    Check(curl_easy_setopt(handle, CopyPostFields, input.Body.Length == 0 ? new byte[1] : input.Body));
                }
                Check(curl_easy_setopt(handle, CustomRequest, input.Method));

                Exception failure = null;
                byte[] buffer = new byte[16384];
                write = (data, size, count, context) =>
                {
                    try
                    {
                        int length = checked((int)(size.ToUInt64() * count.ToUInt64()));
                        if (length > buffer.Length) buffer = new byte[length];
                        Marshal.Copy(data, buffer, 0, length);
                        input.Write(buffer, length);
                        return (UIntPtr)length;
                    }
                    catch (Exception ex)
                    {
                        // Never unwind a managed exception through libcurl.
                        failure = ex;
                        return UIntPtr.Zero;
                    }
                };
                Check(curl_easy_setopt(handle, WriteFunction, Marshal.GetFunctionPointerForDelegate(write)));
                int result = curl_easy_perform(handle);
                if (failure != null) throw failure;
                Check(result);
                Check(curl_easy_getinfo(handle, ResponseCode, out IntPtr status));
                return status.ToInt32();
            }
            finally
            {
                curl_easy_cleanup(handle);
                curl_slist_free_all(headers);
                GC.KeepAlive(write);
            }
        }
    }
}
#endif
