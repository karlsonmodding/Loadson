using System;
using System.IO;
using System.Net;
using System.Threading;

namespace LoadsonInternal
{
    // Called on worker threads after Unity has initialized its native TLS provider.
    internal static class Https
    {
        internal static byte[] Download(string url, int limit, CancellationToken cancellation, int timeout = 30000)
        {
            cancellation.ThrowIfCancellationRequested();
            var uri = new Uri(url, UriKind.Absolute);
            if (uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.Port <= 0)
                throw new ArgumentException("Expected an HTTPS URL without embedded credentials.", nameof(url));

            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.AllowAutoRedirect = false;
            request.Timeout = request.ReadWriteTimeout = timeout;
            using (cancellation.Register(request.Abort))
            {
                try
                {
                    using (var response = (HttpWebResponse)request.GetResponse())
                    {
                        if (response.StatusCode != HttpStatusCode.OK)
                            throw new WebException("Unexpected HTTP status: " + response.StatusCode);
                        if (response.ContentLength > limit)
                            throw new InvalidDataException("Download exceeds size limit.");
                        using (var input = response.GetResponseStream())
                        using (var output = new MemoryStream())
                        {
                            var buffer = new byte[16384];
                            int count;
                            while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                            {
                                cancellation.ThrowIfCancellationRequested();
                                if (output.Length + count > limit)
                                    throw new InvalidDataException("Download exceeds size limit.");
                                output.Write(buffer, 0, count);
                            }
                            cancellation.ThrowIfCancellationRequested();
                            return output.ToArray();
                        }
                    }
                }
                catch (WebException ex)
                {
                    ex.Response?.Close();
                    cancellation.ThrowIfCancellationRequested();
                    throw;
                }
            }
        }
    }
}
