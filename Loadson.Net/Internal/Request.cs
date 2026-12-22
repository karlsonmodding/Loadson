#if !LoadsonAPI
using LoadsonAPI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;

namespace LoadsonInternal.Net
{
    internal sealed class Request
    {
        internal readonly Uri Url;
        internal readonly string Method;
        internal readonly byte[] Body;
        internal readonly List<string> Headers = new List<string>();
        internal readonly int Timeout;
        internal readonly CancellationToken Cancellation;
        private readonly Action<long> progress;
        private readonly MemoryStream response = new MemoryStream();

        internal Request(string method, string url, byte[] body, WebHeaderCollection headers,
            int timeout, Action<long> progress, CancellationToken cancellation)
        {
            Url = new Uri(url, UriKind.Absolute);
            if (Url.Scheme != Uri.UriSchemeHttps || Url.UserInfo.Length != 0 || Url.Port <= 0)
                throw new ArgumentException("Expected an HTTPS URL without embedded credentials.", nameof(url));

            Method = method?.ToUpperInvariant();
            switch (Method)
            {
                case "GET":
                    if (body != null) throw new ArgumentException("GET cannot have a body.", nameof(body));
                    break;
                case "POST":
                case "PUT":
                case "DELETE":
                case "PATCH":
                    Body = body ?? Array.Empty<byte>();
                    break;
                default:
                    throw new ArgumentException("Unsupported HTTP method.", nameof(method));
            }

            foreach (string key in headers.AllKeys)
            {
                switch (key.ToLowerInvariant())
                {
                    case "host":
                    case "content-length":
                    case "transfer-encoding":
                    case "proxy-authorization":
                        throw new ArgumentException("Reserved header: " + key, nameof(headers));
                }
                string header = key + ": " + headers[key];
                foreach (char c in header)
                    if (c < 32 || c > 126) throw new ArgumentException("Invalid header: " + key, nameof(headers));
                Headers.Add(header);
            }
            if (Body != null && headers["Content-Type"] == null)
                Headers.Add("Content-Type: application/octet-stream");
            Timeout = timeout;
            this.progress = progress;
            Cancellation = cancellation;
        }

        internal void Write(byte[] data, int length)
        {
            Cancellation.ThrowIfCancellationRequested();
            response.Write(data, 0, length);
            progress?.Invoke(response.Length);
        }

        internal HttpResponse Execute()
        {
            using (response)
            {
                Cancellation.ThrowIfCancellationRequested();
                if (HttpClient.IsOffline)
                    throw new WebException("Loadson.Net is offline for this session.", WebExceptionStatus.RequestCanceled);
                int status;
                switch (Environment.OSVersion.Platform)
                {
                    case PlatformID.Win32NT:
                        status = WinHttp.Send(this);
                        break;
                    case PlatformID.Unix:
                        try
                        {
                            status = Curl.Send(this);
                        }
                        catch (DllNotFoundException ex)
                        {
                            throw new PlatformNotSupportedException(
                                "Loadson.Net requires libcurl.so.4 and its dependencies on Linux.", ex);
                        }
                        break;
                    default:
                        throw new PlatformNotSupportedException("Loadson.Net supports Windows and Linux.");
                }
                Cancellation.ThrowIfCancellationRequested();
                return new HttpResponse(status, response.ToArray());
            }
        }
    }
}
#endif
