# Loadson.Net

Build with `dotnet build Loadson.Net -c LoadsonAPI` for mod references and `dotnet build Loadson.Net -c Release` for the runtime. Both produce `Loadson.Net.dll` and XML docs under their respective `bin` folders. Only the Release DLL belongs in `Internal/Loadson deps`. Keep the reference DLL out of mod packages.

New ModBuilder projects reference the API DLL automatically. Existing projects can copy the reference from `loadsonapi/Loadson.Net.dll` into their `lib` folder and add the reference with Copy Local disabled.

```csharp
using (var client = new LoadsonAPI.HttpClient())
{
    client.Headers["Accept"] = "application/json";
    var result = await client.SendAsync("GET", url, cancellationToken: token);
    if (result.StatusCode == 200)
        return System.Text.Encoding.UTF8.GetString(result.Data);

    throw new System.Net.WebException("HTTP " + result.StatusCode);
}
```

- The client uses WinHTTP on Windows and requires `libcurl.so.4` and a configured CA store on Linux. It does not change Mono's certificate settings or intercept existing WebClient calls.
- When a Linux player starts Loadson, the launcher checks libcurl and makes an unauthenticated HTTPS request to the public GitHub update file list. If the check fails, the player can retry or continue offline. Package commands are only copied on request.
- Check `LoadsonAPI.HttpClient.IsOffline` before starting online features. Choosing **Continue offline** makes new Loadson.Net requests fail with `WebExceptionStatus.RequestCanceled` for this session. Enabled mods still load. Other network clients are unaffected.
- HTTPS only. Redirects are returned as 3xx responses. Use a separate client for a different host, especially for CDN downloads.
- `Send` and `SendAsync` return the status and response bytes. The download and upload helpers throw on non-2xx responses. Pass encoded form or multipart bytes and the corresponding Content-Type header for uploads.
- Responses are buffered in memory. Keep the upload buffer unchanged until completion. Progress callbacks run on the transfer thread. Cancellation is cooperative and may wait for native I/O. WinHTTP applies the timeout per operation, libcurl to the transfer as a whole.

## Smoke test

From a Visual Studio Developer Command Prompt at the repo root, after building both configurations, run

```bat
csc /out:Loadson.Net\bin\Release\Smoke.exe /reference:Loadson.Net\bin\LoadsonAPI\Loadson.Net.dll Loadson.Net\Tests\Smoke.cs
Loadson.Net\bin\Release\Smoke.exe
```

On Linux run the same executable with Mono. The test contacts GitHub and badssl.com. Use `--missing-curl` on a Linux system without libcurl to check the dependency error instead.
