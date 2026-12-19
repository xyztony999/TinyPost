using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TinyPost.WinUI.E2E;

/// <summary>Windows 客户端 E2E 用的本地 mock 目标系统：/login 发 token + Set-Cookie，/profile 校验 Bearer 与 Cookie。</summary>
public sealed class MockApiServer : IAsyncDisposable
{
    private readonly HttpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private int _loginCalls;
    private int _profileCalls;
    private volatile string? _lastLoginBody;
    private volatile string? _lastProfileAuthorization;
    private volatile string? _lastProfileCookie;

    public MockApiServer()
    {
        Port = GetFreePort();
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Start();
        _loop = Task.Run(AcceptLoopAsync);
    }

    public int Port { get; }

    public string BaseUrl => $"http://127.0.0.1:{Port}";

    public int LoginCalls => Volatile.Read(ref _loginCalls);

    public int ProfileCalls => Volatile.Read(ref _profileCalls);

    public string? LastLoginBody => _lastLoginBody;

    public string? LastProfileAuthorization => _lastProfileAuthorization;

    public string? LastProfileCookie => _lastProfileCookie;

    private static int GetFreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleAsync(context));
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        try
        {
            var path = context.Request.Url?.AbsolutePath ?? "/";
            if (path.Equals("/login", StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Increment(ref _loginCalls);
                using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
                {
                    _lastLoginBody = await reader.ReadToEndAsync();
                }
                Write(context, 200, "{\"token\":\"tok-e2e-123\",\"user\":{\"id\":7,\"name\":\"e2e\"}}", "application/json",
                    ("Set-Cookie", "session=e2e-cookie; Path=/"));
            }
            else if (path.Equals("/profile", StringComparison.OrdinalIgnoreCase))
            {
                _lastProfileAuthorization = context.Request.Headers["Authorization"];
                _lastProfileCookie = context.Request.Headers["Cookie"];
                Interlocked.Increment(ref _profileCalls);
                if (_lastProfileAuthorization == "Bearer tok-e2e-123")
                {
                    Write(context, 200, "{\"id\":7,\"name\":\"e2e\",\"token\":\"tok-e2e-123\"}", "application/json");
                }
                else
                {
                    Write(context, 401, "{\"error\":\"unauthorized\"}", "application/json");
                }
            }
            else
            {
                Write(context, 404, "{\"error\":\"not found\"}", "application/json");
            }
        }
        catch
        {
            try
            {
                context.Response.Abort();
            }
            catch
            {
                // 忽略
            }
        }
    }

    private static void Write(HttpListenerContext context, int status, string body, string contentType, params (string Name, string Value)[] headers)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = contentType;
        foreach (var (name, value) in headers)
        {
            context.Response.Headers[name] = value;
        }
        var bytes = Encoding.UTF8.GetBytes(body);
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
        context.Response.Close();
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try
        {
            _listener.Stop();
            _listener.Close();
        }
        catch
        {
            // 忽略
        }
        try
        {
            await _loop;
        }
        catch
        {
            // 忽略
        }
        _cts.Dispose();
    }
}
