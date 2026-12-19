using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TinyPost.Core.Tests;

internal sealed record RecordedRequest(
    string Method,
    string Target,
    string Path,
    IReadOnlyDictionary<string, string> Headers,
    byte[] Body)
{
    public string BodyText => Encoding.UTF8.GetString(Body);
}

internal sealed class ServerResponse
{
    public int Status { get; init; } = 200;
    public string Reason { get; init; } = "OK";
    public List<(string Name, string Value)> Headers { get; init; } = new();
    public byte[] Body { get; init; } = Array.Empty<byte>();
    public TimeSpan? Delay { get; init; }
    public bool SuppressResponse { get; init; }
}

/// <summary>本地回环 TCP HTTP 测试服务器（不使用真实网络；按请求回调响应）。</summary>
internal sealed class LoopbackHttpServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<RecordedRequest, Task<ServerResponse>> _handler;
    private readonly Task _acceptTask;
    private readonly object _sync = new();

    public int Port { get; }
    public string BaseUrl => $"http://127.0.0.1:{Port}";
    public List<RecordedRequest> Requests { get; } = new();

    public LoopbackHttpServer(Func<RecordedRequest, Task<ServerResponse>> handler)
    {
        _handler = handler;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptTask = Task.Run(AcceptLoopAsync);
    }

    public LoopbackHttpServer(Func<RecordedRequest, ServerResponse> handler)
        : this(req => Task.FromResult(handler(req)))
    {
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleClientAsync(client));
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var stream = client.GetStream();
                var buffer = new MemoryStream();
                var chunk = new byte[4096];
                var headerEnd = -1;
                while (headerEnd < 0)
                {
                    var read = await stream.ReadAsync(chunk, _cts.Token).ConfigureAwait(false);
                    if (read <= 0) return;
                    buffer.Write(chunk, 0, read);
                    var data = buffer.ToArray();
                    headerEnd = IndexOf(data, "\r\n\r\n"u8.ToArray());
                    if (headerEnd >= 0) break;
                    if (buffer.Length > 1024 * 1024) return;
                }
                var all = buffer.ToArray();
                var headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
                var lines = headerText.Split("\r\n");
                var requestLine = lines[0].Split(' ');
                if (requestLine.Length < 3) return;
                var method = requestLine[0];
                var target = requestLine[1];
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 1; i < lines.Length; i++)
                {
                    var colon = lines[i].IndexOf(':');
                    if (colon <= 0) continue;
                    var name = lines[i][..colon].Trim();
                    var value = lines[i][(colon + 1)..].Trim();
                    headers[name] = headers.TryGetValue(name, out var existing) ? existing + "," + value : value;
                }
                var contentLength = 0;
                if (headers.TryGetValue("Content-Length", out var lenText)) int.TryParse(lenText, out contentLength);
                var bodyStart = headerEnd + 4;
                var body = new byte[contentLength];
                var have = all.Length - bodyStart;
                if (have > 0)
                {
                    Array.Copy(all, bodyStart, body, 0, Math.Min(have, contentLength));
                }
                while (have < contentLength)
                {
                    var read = await stream.ReadAsync(body.AsMemory(have, contentLength - have), _cts.Token).ConfigureAwait(false);
                    if (read <= 0) break;
                    have += read;
                }
                var path = target;
                var q = target.IndexOf('?');
                if (q >= 0) path = target[..q];
                var request = new RecordedRequest(method, target, path, headers, body);
                lock (_sync)
                {
                    Requests.Add(request);
                }
                var response = await _handler(request).ConfigureAwait(false);
                if (response.Delay.HasValue)
                {
                    try
                    {
                        await Task.Delay(response.Delay.Value, _cts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
                if (response.SuppressResponse) return;
                var sb = new StringBuilder();
                sb.Append($"HTTP/1.1 {response.Status} {response.Reason}\r\n");
                foreach (var (name, value) in response.Headers)
                {
                    sb.Append($"{name}: {value}\r\n");
                }
                sb.Append($"Content-Length: {response.Body.Length}\r\n");
                sb.Append("Connection: close\r\n\r\n");
                var head = Encoding.ASCII.GetBytes(sb.ToString());
                await stream.WriteAsync(head, _cts.Token).ConfigureAwait(false);
                if (response.Body.Length > 0)
                {
                    await stream.WriteAsync(response.Body, _cts.Token).ConfigureAwait(false);
                }
                await stream.FlushAsync(_cts.Token).ConfigureAwait(false);
            }
            catch
            {
                // 测试服务器忽略连接中断
            }
        }
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            var ok = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    ok = false;
                    break;
                }
            }
            if (ok) return i;
        }
        return -1;
    }

    public IReadOnlyList<RecordedRequest> Snapshot()
    {
        lock (_sync)
        {
            return Requests.ToList();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try
        {
            _listener.Stop();
        }
        catch
        {
            // ignore
        }
        try
        {
            await Task.WhenAny(_acceptTask, Task.Delay(1000)).ConfigureAwait(false);
        }
        catch
        {
            // ignore
        }
        _cts.Dispose();
    }
}
