using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
#if !LoadsonAPI
using LoadsonInternal.Net;
using System.Text;
#endif

namespace LoadsonAPI
{
    /// <summary>HTTP status and raw response body, including error responses.</summary>
    public sealed class HttpResponse
    {
#if !LoadsonAPI
        public int StatusCode { get; }
        public byte[] Data { get; }

        internal HttpResponse(int statusCode, byte[] data)
        {
            StatusCode = statusCode;
            Data = data;
        }

        internal byte[] RequireSuccess()
        {
            if (StatusCode < 200 || StatusCode >= 300)
                throw new WebException("HTTP " + StatusCode, WebExceptionStatus.ProtocolError);
            return Data;
        }
#else
        private HttpResponse() { }
        public int StatusCode => default;
        public byte[] Data => default;
#endif
    }

    /// <summary>
    /// HTTPS requests using the system trust store. Redirects are returned to the caller.
    /// Use a separate client for each origin to avoid sharing authorization headers.
    /// </summary>
    public sealed class HttpClient : IDisposable
    {
#if !LoadsonAPI
        private bool disposed;
        private readonly WebHeaderCollection headers = new WebHeaderCollection();
        private int timeout = 30000;
#endif

        /// <summary>True when the player chose to disable Loadson.Net for this session.</summary>
#if !LoadsonAPI
        public static bool IsOffline { get; internal set; }
#else
        public static bool IsOffline => false;
#endif

        /// <summary>Headers copied into each new request.</summary>
        public WebHeaderCollection Headers
        {
            get
            {
#if !LoadsonAPI
                return headers;
#else
                return default;
#endif
            }
        }

        /// <summary>Positive network timeout in milliseconds. Defaults to 30000.</summary>
        public int Timeout
        {
            get
            {
#if !LoadsonAPI
                return timeout;
#else
                return default;
#endif
            }
            set
            {
#if !LoadsonAPI
                if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
                timeout = value;
#endif
            }
        }

        /// <summary>Send an HTTPS request. Progress reports cumulative bytes on the transfer thread.</summary>
        public HttpResponse Send(string method, string url, byte[] body = null,
            Action<long> progress = null, CancellationToken cancellationToken = default)
        {
#if !LoadsonAPI
            return CreateRequest(method, url, body, progress, cancellationToken).Execute();
#else
            return default;
#endif
        }

        /// <summary>Run a request on a worker thread. Cancellation is checked between native operations.</summary>
        public Task<HttpResponse> SendAsync(string method, string url, byte[] body = null,
            Action<long> progress = null, CancellationToken cancellationToken = default)
        {
#if !LoadsonAPI
            var request = CreateRequest(method, url, body, progress, cancellationToken);
            return Task.Run(request.Execute, cancellationToken);
#else
            return default;
#endif
        }

#if !LoadsonAPI
        private Request CreateRequest(string method, string url, byte[] body,
            Action<long> progress, CancellationToken cancellationToken)
        {
            if (disposed) throw new ObjectDisposedException(nameof(HttpClient));
            return new Request(method, url, body, headers, timeout, progress, cancellationToken);
        }
#endif

        /// <summary>Download a successful response as bytes. Throws WebException on non-2xx status.</summary>
        public byte[] DownloadData(string url)
        {
#if !LoadsonAPI
            return Send("GET", url).RequireSuccess();
#else
            return default;
#endif
        }

        /// <summary>Download a successful response as UTF-8 text.</summary>
        public string DownloadString(string url)
        {
#if !LoadsonAPI
            return Encoding.UTF8.GetString(DownloadData(url));
#else
            return default;
#endif
        }

        /// <summary>Upload bytes, including pre-encoded multipart data. Set Content-Type in Headers.</summary>
        public byte[] UploadData(string url, byte[] data)
        {
#if !LoadsonAPI
            return UploadData(url, "POST", data);
#else
            return default;
#endif
        }

        /// <summary>Upload bytes using POST, PUT, PATCH or DELETE.</summary>
        public byte[] UploadData(string url, string method, byte[] data)
        {
#if !LoadsonAPI
            return Send(method, url, data).RequireSuccess();
#else
            return default;
#endif
        }

        /// <summary>POST UTF-8 text and decode the successful response as UTF-8.</summary>
        public string UploadString(string url, string data)
        {
#if !LoadsonAPI
            return UploadString(url, "POST", data);
#else
            return default;
#endif
        }

        /// <summary>Send UTF-8 text using the supplied method.</summary>
        public string UploadString(string url, string method, string data)
        {
#if !LoadsonAPI
            return Encoding.UTF8.GetString(UploadData(url, method, Encoding.UTF8.GetBytes(data)));
#else
            return default;
#endif
        }

        /// <summary>Clear credentials and prevent new requests. In-flight requests can finish.</summary>
        public void Dispose()
        {
#if !LoadsonAPI
            disposed = true;
            headers.Clear();
#endif
        }
    }
}
