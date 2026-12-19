using System.Net;
using System.Net.Sockets;
using System.Text;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Http;

public class HttpServiceTests
{
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("等待回环请求超时");
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task 基本GET_过滤请求头_解析文本响应()
    {
        await using var server = new LoopbackHttpServer(_ => new ServerResponse
        {
            Status = 200,
            Headers = { ("Content-Type", "application/json; charset=utf-8"), ("X-Test", "1") },
            Body = Encoding.UTF8.GetBytes("{\"ok\":true}"),
        });
        await using var ctx = await TestCore.CreateAsync();
        var response = await ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Method = "GET",
            Url = server.BaseUrl + "/hello?x=1",
            Headers = new[]
            {
                new HeaderItem("Accept", "application/json"),
                new HeaderItem("X-Off", "no", false),
                new HeaderItem("", "skip"),
            },
            TimeoutMs = 5000,
            RequestId = "r1",
        });
        Assert.Equal(200, response.Status);
        Assert.Equal("OK", response.StatusText);
        Assert.Equal("{\"ok\":true}", response.Body);
        Assert.False(response.Binary);
        Assert.Equal(11, response.SizeBytes);
        Assert.Equal("application/json; charset=utf-8", response.Headers["content-type"]);
        Assert.Equal("1", response.Headers["x-test"]);
        Assert.Equal("application/json; charset=utf-8", response.ContentType);
        Assert.Equal(server.BaseUrl + "/hello?x=1", response.Url);
        Assert.Null(response.Error);
        Assert.Null(response.Redirects);
        Assert.Null(response.SetCookies);
        var recorded = server.Snapshot().Single();
        Assert.Equal("GET", recorded.Method);
        Assert.Equal("/hello?x=1", recorded.Target);
        Assert.Equal("application/json", recorded.Headers["Accept"]);
        Assert.False(recorded.Headers.ContainsKey("X-Off"));
        Assert.False(recorded.Headers.ContainsKey("Content-Length"));
    }

    [Fact]
    public async Task 二进制响应识别与另存_新发送清除缓存()
    {
        await using var server = new LoopbackHttpServer(req => new ServerResponse
        {
            Status = 200,
            Headers = { ("Content-Type", req.Path == "/bin" ? "application/octet-stream" : "text/plain") },
            Body = req.Path == "/bin" ? new byte[] { 0, 255, 1, 2 } : Encoding.UTF8.GetBytes("hello"),
        });
        await using var ctx = await TestCore.CreateAsync();
        var binary = await ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/bin", RequestId = "bin1" });
        Assert.True(binary.Binary);
        Assert.Equal("", binary.Body);
        Assert.Equal(4, binary.SizeBytes);
        Assert.Equal("application/octet-stream", binary.ContentType);

        var path = ctx.TempFile("out.bin");
        Assert.True(await ctx.Core.Http.SaveBinaryResponseAsync("bin1", path));
        Assert.Equal(new byte[] { 0, 255, 1, 2 }, await File.ReadAllBytesAsync(path));
        Assert.False(await ctx.Core.Http.SaveBinaryResponseAsync("missing", path));

        var text = await ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/txt", RequestId = "bin1" });
        Assert.False(text.Binary);
        Assert.Equal("hello", text.Body);
        Assert.False(await ctx.Core.Http.SaveBinaryResponseAsync("bin1", path));
    }

    [Fact]
    public async Task SetCookie事件与302将POST转为GET()
    {
        await using var server = new LoopbackHttpServer(req => req.Path switch
        {
            "/start" => new ServerResponse
            {
                Status = 302,
                Reason = "Found",
                Headers = { ("Location", "/final"), ("Set-Cookie", "sid=1; Path=/") },
            },
            "/final" => new ServerResponse
            {
                Status = 200,
                Headers = { ("Content-Type", "text/plain") },
                Body = Encoding.UTF8.GetBytes("done"),
            },
            _ => new ServerResponse { Status = 404, Reason = "Not Found" },
        });
        await using var ctx = await TestCore.CreateAsync();
        var response = await ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Method = "POST",
            Url = server.BaseUrl + "/start",
            Body = "a=1",
            RequestId = "redir1",
        });
        Assert.Equal(200, response.Status);
        Assert.Equal("done", response.Body);
        Assert.Single(response.Redirects!);
        Assert.Equal(302, response.Redirects![0].Status);
        Assert.EndsWith("/start", response.Redirects[0].Url);
        Assert.EndsWith("/final", response.Redirects[0].Location);
        Assert.Single(response.SetCookies!);
        Assert.EndsWith("/start", response.SetCookies![0].Url);
        Assert.Equal("sid=1; Path=/", response.SetCookies[0].Line);
        var requests = server.Snapshot();
        Assert.Equal(2, requests.Count);
        Assert.Equal("POST", requests[0].Method);
        Assert.Equal("a=1", requests[0].BodyText);
        Assert.Equal("GET", requests[1].Method);
        Assert.Empty(requests[1].Body);
    }

    [Fact]
    public async Task 重定向303转GET_307保留方法与body_不跟随重定向与最多10跳()
    {
        await using var server = new LoopbackHttpServer(req => req.Path switch
        {
            "/r303" => new ServerResponse { Status = 303, Headers = { ("Location", "/echo") } },
            "/r307" => new ServerResponse { Status = 307, Headers = { ("Location", "/echo") } },
            "/loop" => new ServerResponse { Status = 302, Headers = { ("Location", "/loop") } },
            "/echo" => new ServerResponse
            {
                Status = 200,
                Headers = { ("Content-Type", "text/plain") },
                Body = Encoding.UTF8.GetBytes("echo"),
            },
            _ => new ServerResponse { Status = 404 },
        });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Http.SendAsync(new HttpRequestPayload { Method = "POST", Url = server.BaseUrl + "/r303", Body = "x", RequestId = "a" });
        var after303 = server.Snapshot().Last();
        Assert.Equal("GET", after303.Method);
        Assert.Empty(after303.Body);

        await ctx.Core.Http.SendAsync(new HttpRequestPayload { Method = "POST", Url = server.BaseUrl + "/r307", Body = "keep", RequestId = "b" });
        var after307 = server.Snapshot().Last();
        Assert.Equal("POST", after307.Method);
        Assert.Equal("keep", after307.BodyText);

        var noFollow = await ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Method = "GET",
            Url = server.BaseUrl + "/r303",
            FollowRedirects = false,
            RequestId = "c",
        });
        Assert.Equal(303, noFollow.Status);
        Assert.Null(noFollow.Redirects);
        Assert.Equal("/echo", noFollow.Headers["location"]);

        var before = server.Snapshot().Count;
        var loop = await ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/loop", RequestId = "d" });
        Assert.Equal(302, loop.Status);
        Assert.Equal(10, loop.Redirects!.Count);
        Assert.Equal(11, server.Snapshot().Count - before);
    }

    [Fact]
    public async Task 请求超时与取消_同requestId重发取消旧请求()
    {
        await using var server = new LoopbackHttpServer(req => req.Path == "/slow"
            ? new ServerResponse { Delay = TimeSpan.FromSeconds(4), SuppressResponse = true }
            : new ServerResponse { Status = 200, Body = Encoding.UTF8.GetBytes("fast") });
        await using var ctx = await TestCore.CreateAsync();

        var timeout = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/slow", TimeoutMs = 1000, RequestId = "t" }));
        Assert.Equal(ErrorCodes.HttpTimeout, timeout.Code);
        Assert.Equal("请求超时", timeout.Message);

        var before1 = server.Snapshot().Count(r => r.Path == "/slow");
        var slowTask = ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/slow", TimeoutMs = 10000, RequestId = "cancel1" });
        await WaitUntilAsync(() => server.Snapshot().Count(r => r.Path == "/slow") > before1);
        Assert.True(ctx.Core.Http.Cancel("cancel1"));
        Assert.False(ctx.Core.Http.Cancel("cancel1"));
        Assert.False(ctx.Core.Http.Cancel("unknown"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => slowTask);

        var before2 = server.Snapshot().Count(r => r.Path == "/slow");
        var slowTask2 = ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/slow", TimeoutMs = 10000, RequestId = "same" });
        await WaitUntilAsync(() => server.Snapshot().Count(r => r.Path == "/slow") > before2);
        var fast = await ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/fast", RequestId = "same" });
        Assert.Equal("fast", fast.Body);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => slowTask2);

        using var cts = new CancellationTokenSource();
        var before3 = server.Snapshot().Count(r => r.Path == "/slow");
        var tokenTask = ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/slow", TimeoutMs = 10000, RequestId = "tok" }, cts.Token);
        await WaitUntilAsync(() => server.Snapshot().Count(r => r.Path == "/slow") > before3);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tokenTask);
    }

    [Fact]
    public async Task 校验错误_连接失败_文件与TLS错误()
    {
        await using var server = new LoopbackHttpServer(_ => new ServerResponse { Status = 200, Body = Encoding.UTF8.GetBytes("ok") });
        await using var ctx = await TestCore.CreateAsync();
        var http = ctx.Core.Http;

        Assert.Equal(ErrorCodes.RequestUrlRequired, (await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            http.SendAsync(new HttpRequestPayload { Url = "   " }))).Code);
        Assert.Equal(ErrorCodes.RequestUrlInvalid, (await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            http.SendAsync(new HttpRequestPayload { Url = "not a url" }))).Code);

        Assert.Equal(ErrorCodes.RequestMultipartFieldNameEmpty, (await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            http.SendAsync(new HttpRequestPayload
            {
                Method = "POST",
                Url = server.BaseUrl,
                Multipart = new[] { new MultipartPartPayload("  ", Text: "x") },
            }))).Code);
        var missingFile = await Assert.ThrowsAnyAsync<TinyPostException>(() => http.SendAsync(new HttpRequestPayload
        {
            Method = "POST",
            Url = server.BaseUrl,
            Multipart = new[] { new MultipartPartPayload("file", FilePath: Path.Combine(ctx.RootDirectory, "nope.bin")) },
        }));
        Assert.Equal(ErrorCodes.RequestMultipartFileNotFound, missingFile.Code);
        Assert.Contains("文件不存在", missingFile.Message);

        var tlsHttp = await Assert.ThrowsAnyAsync<TinyPostException>(() => http.SendAsync(new HttpRequestPayload
        {
            Url = server.BaseUrl,
            Tls = new TlsRequestConfig(CertPath: "c.pem", KeyPath: "k.pem"),
        }));
        Assert.Equal(ErrorCodes.TlsHttpsOnly, tlsHttp.Code);
        Assert.Equal("客户端证书仅适用于 https", tlsHttp.Message);

        var keyRequired = await Assert.ThrowsAnyAsync<TinyPostException>(() => http.SendAsync(new HttpRequestPayload
        {
            Url = "https://127.0.0.1:1/x",
            Tls = new TlsRequestConfig(CertPath: "c.pem"),
        }));
        Assert.Equal(ErrorCodes.TlsCertKeyRequired, keyRequired.Code);

        var certMissing = await Assert.ThrowsAnyAsync<TinyPostException>(() => http.SendAsync(new HttpRequestPayload
        {
            Url = "https://127.0.0.1:1/x",
            Tls = new TlsRequestConfig(CertPath: ctx.TempFile("none.crt"), KeyPath: "k.pem"),
        }));
        Assert.Equal(ErrorCodes.TlsCertNotFound, certMissing.Code);

        var dummyCert = ctx.TempFile("dummy.crt");
        var dummyKey = ctx.TempFile("dummy.key");
        await File.WriteAllTextAsync(dummyCert, "not a cert");
        await File.WriteAllTextAsync(dummyKey, "not a key");
        var loadFailed = await Assert.ThrowsAnyAsync<TinyPostException>(() => http.SendAsync(new HttpRequestPayload
        {
            Url = "https://127.0.0.1:1/x",
            Tls = new TlsRequestConfig(CertPath: dummyCert, KeyPath: dummyKey, Passphrase: "supersecret"),
        }));
        Assert.Equal(ErrorCodes.TlsLoadFailed, loadFailed.Code);
        Assert.DoesNotContain("supersecret", loadFailed.Message);
        Assert.Contains("证书或私钥加载失败", loadFailed.Message);

        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var unusedPort = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var failed = await Assert.ThrowsAnyAsync<TinyPostException>(() => http.SendAsync(new HttpRequestPayload
        {
            Url = $"http://127.0.0.1:{unusedPort}/unreachable",
            TimeoutMs = 3000,
        }));
        Assert.Equal(ErrorCodes.HttpRequestFailed, failed.Code);
        Assert.StartsWith("请求失败: ", failed.Message);
        Assert.False(new HttpRequestPayload().Insecure);
    }

    [Fact]
    public async Task HTTPS_insecure开关与客户端证书()
    {
        await using var server = new LoopbackHttpsServer();
        await using var ctx = await TestCore.CreateAsync();
        var strict = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Url = server.BaseUrl + "/x",
            RequestId = "https1",
            TimeoutMs = 5000,
        }));
        Assert.Equal(ErrorCodes.HttpRequestFailed, strict.Code);

        var insecureOk = await ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Url = server.BaseUrl + "/x",
            Insecure = true,
            RequestId = "https2",
            TimeoutMs = 5000,
        });
        Assert.Equal(200, insecureOk.Status);
        Assert.Equal("secure-ok", insecureOk.Body);
        Assert.False(new HttpRequestPayload().Insecure);

        await using var mtlsServer = new LoopbackHttpsServer(requireClientCertificate: true);
        var certPath = ctx.TempFile("client.crt");
        var keyPath = ctx.TempFile("client.key");
        LoopbackHttpsServer.WriteClientCertificateFiles(certPath, keyPath);
        var mtls = await ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Url = mtlsServer.BaseUrl + "/m",
            Insecure = true,
            Tls = new TlsRequestConfig(certPath, keyPath),
            RequestId = "https3",
            TimeoutMs = 5000,
        });
        Assert.Equal(200, mtls.Status);
        Assert.Equal("secure-ok", mtls.Body);
        Assert.True(mtlsServer.SawClientCertificate);
    }

    [Fact]
    public async Task 重定向Location无效与multipart_urlencoded发送()
    {
        await using var server = new LoopbackHttpServer(req => req.Path switch
        {
            "/bad" => new ServerResponse { Status = 302, Headers = { ("Location", "http://[::1") } },
            _ => new ServerResponse { Status = 200, Headers = { ("Content-Type", "text/plain") }, Body = Encoding.UTF8.GetBytes("ok") },
        });
        await using var ctx = await TestCore.CreateAsync();
        var badLocation = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.Http.SendAsync(new HttpRequestPayload { Url = server.BaseUrl + "/bad" }));
        Assert.Equal(ErrorCodes.HttpRedirectLocationInvalid, badLocation.Code);

        var file = ctx.TempFile("upload.txt");
        await File.WriteAllTextAsync(file, "file-content");
        var multipart = await ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Method = "POST",
            Url = server.BaseUrl + "/upload",
            Headers = new[] { new HeaderItem("Content-Type", "text/plain") },
            Multipart = new[]
            {
                new MultipartPartPayload("title", Text: "你好"),
                new MultipartPartPayload("file", FilePath: file, FileName: "a.txt", ContentType: "text/plain"),
            },
            RequestId = "mp",
        });
        Assert.Equal(200, multipart.Status);
        var mpRequest = server.Snapshot().Last();
        Assert.StartsWith("multipart/form-data; boundary=", mpRequest.Headers["Content-Type"]);
        var bodyText = mpRequest.BodyText;
        Assert.Contains("name=\"title\"", bodyText);
        Assert.Contains("你好", bodyText);
        Assert.Contains("filename=\"a.txt\"", bodyText);
        Assert.Contains("file-content", bodyText);

        await ctx.Core.Http.SendAsync(new HttpRequestPayload
        {
            Method = "POST",
            Url = server.BaseUrl + "/form",
            Body = "a=1&b=2",
            UrlEncoded = true,
            Headers = new[]
            {
                new HeaderItem("Content-Type", "text/plain"),
                new HeaderItem("Content-Length", "999"),
            },
            RequestId = "form",
        });
        var formRequest = server.Snapshot().Last();
        Assert.Equal("application/x-www-form-urlencoded", formRequest.Headers["Content-Type"]);
        Assert.Equal("7", formRequest.Headers["Content-Length"]);
        Assert.Equal("a=1&b=2", formRequest.BodyText);
    }
}
