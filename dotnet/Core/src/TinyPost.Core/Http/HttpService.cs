using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Http;

/// <summary>HTTP 传输引擎实现：总 deadline、手动重定向链（最多 10 跳）、TLS、按 requestId 取消、Set-Cookie 事件、二进制缓存。</summary>
internal sealed class HttpService : IHttpService
{
    private const int MaxRedirects = 10;
    private const string DefaultRequestId = "default";

    private readonly Database? _database;

    public HttpService(Database? database = null)
    {
        _database = database;
    }

    private static readonly HashSet<int> RedirectCodes = new() { 301, 302, 303, 307, 308 };

    private static readonly Dictionary<int, string> StandardStatusText = new()
    {
        [100] = "Continue",
        [101] = "Switching Protocols",
        [200] = "OK",
        [201] = "Created",
        [202] = "Accepted",
        [204] = "No Content",
        [206] = "Partial Content",
        [301] = "Moved Permanently",
        [302] = "Found",
        [303] = "See Other",
        [304] = "Not Modified",
        [307] = "Temporary Redirect",
        [308] = "Permanent Redirect",
        [400] = "Bad Request",
        [401] = "Unauthorized",
        [403] = "Forbidden",
        [404] = "Not Found",
        [405] = "Method Not Allowed",
        [408] = "Request Timeout",
        [409] = "Conflict",
        [410] = "Gone",
        [413] = "Payload Too Large",
        [415] = "Unsupported Media Type",
        [422] = "Unprocessable Entity",
        [429] = "Too Many Requests",
        [500] = "Internal Server Error",
        [501] = "Not Implemented",
        [502] = "Bad Gateway",
        [503] = "Service Unavailable",
        [504] = "Gateway Timeout",
    };

    private readonly object _sync = new();
    private readonly Dictionary<string, InflightSlot> _inflight = new(StringComparer.Ordinal);
    private readonly List<string> _inflightOrder = new();
    private readonly Dictionary<string, byte[]> _binaries = new(StringComparer.Ordinal);

    private sealed class InflightSlot
    {
        public bool Cancelled;
        public CancellationTokenSource Cts { get; } = new();
    }

    private sealed record TlsMaterial(X509Certificate2 Cert, X509Certificate2Collection? Ca);

    public bool Cancel(string? requestId = null)
    {
        InflightSlot? slot;
        lock (_sync)
        {
            var target = !string.IsNullOrEmpty(requestId)
                ? requestId
                : (_inflightOrder.Count > 0 ? _inflightOrder[^1] : null);
            if (target == null || !_inflight.TryGetValue(target, out slot)) return false;
            slot.Cancelled = true;
            _inflight.Remove(target);
            _inflightOrder.Remove(target);
        }
        try
        {
            slot.Cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 请求已结束
        }
        return true;
    }

    public async Task<HttpResponsePayload> SendAsync(HttpRequestPayload payload, CancellationToken cancellationToken = default)
    {
        _database?.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        payload ??= new HttpRequestPayload();
        var requestId = string.IsNullOrEmpty(payload.RequestId) ? DefaultRequestId : payload.RequestId;
        var slot = new InflightSlot();
        lock (_sync)
        {
            if (_inflight.TryGetValue(requestId, out var previous))
            {
                previous.Cancelled = true;
                try
                {
                    previous.Cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // 请求已结束
                }
            }
            _inflight[requestId] = slot;
            _inflightOrder.Remove(requestId);
            _inflightOrder.Add(requestId);
            _binaries.Remove(requestId);
        }

        try
        {
            var rawUrl = (payload.Url ?? "").Trim();
            if (rawUrl.Length == 0)
            {
                throw new TinyPostException(ErrorCodes.RequestUrlRequired, "请填写请求 URL");
            }
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var initialUri))
            {
                throw new TinyPostException(ErrorCodes.RequestUrlInvalid, "URL 无效");
            }

            var method = string.IsNullOrWhiteSpace(payload.Method) ? "GET" : payload.Method.Trim().ToUpperInvariant();
            var headers = BuildHeaderMap(payload.Headers);
            var body = Encoding.UTF8.GetBytes(payload.Body ?? "");
            var isHttps = string.Equals(initialUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

            if (payload.Multipart != null && payload.Multipart.Count > 0 && method != "GET" && method != "HEAD")
            {
                var built = LoadMultipart(payload.Multipart);
                headers = ApplyHeader(headers, "Content-Type", built.ContentType);
                body = built.Body;
            }
            else if (payload.UrlEncoded && method != "GET" && method != "HEAD")
            {
                headers = ApplyHeader(headers, "Content-Type", "application/x-www-form-urlencoded");
                body = Encoding.UTF8.GetBytes(payload.Body ?? "");
            }

            var tlsMaterial = LoadTls(payload.Tls, isHttps);
            var timeoutMs = payload.TimeoutMs == 0 ? 60000 : Math.Max(1000, payload.TimeoutMs);
            var followRedirects = payload.FollowRedirects;
            var insecure = payload.Insecure;
            var started = Stopwatch.StartNew();
            var redirects = new List<RedirectHop>();
            var setCookies = new List<SetCookieEvent>();

            using var timeoutCts = new CancellationTokenSource(timeoutMs);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, slot.Cts.Token, timeoutCts.Token);
            var token = linkedCts.Token;

            using var handler = CreateHandler(insecure, tlsMaterial, payload.TimeoutMs == 0 ? 60000 : payload.TimeoutMs);
            using var client = new HttpClient(handler, disposeHandler: false);

            var currentUri = initialUri;
            var currentMethod = method;
            var currentBody = body;
            var hop = 0;
            while (true)
            {
                ThrowIfCancelledOrTimedOut(slot, cancellationToken, timeoutCts, started, timeoutMs);
                using var request = new HttpRequestMessage(new System.Net.Http.HttpMethod(currentMethod), currentUri);
                var sendBody = currentBody.Length > 0 && currentMethod != "GET" && currentMethod != "HEAD";
                if (sendBody)
                {
                    var content = new ByteArrayContent(currentBody);
                    content.Headers.ContentLength = currentBody.Length;
                    request.Content = content;
                }
                ApplyRequestHeaders(request, headers);

                HttpResponseMessage response;
                try
                {
                    response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (slot.Cancelled || cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException("已取消", cancellationToken);
                }
                catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
                {
                    throw new TinyPostException(ErrorCodes.HttpTimeout, "请求超时");
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (HttpRequestException ex)
                {
                    if (slot.Cancelled || cancellationToken.IsCancellationRequested)
                    {
                        throw new OperationCanceledException("已取消", cancellationToken);
                    }
                    throw new TinyPostException(ErrorCodes.HttpRequestFailed, $"请求失败: {ex.Message}", ex);
                }
                catch (IOException ex)
                {
                    if (slot.Cancelled || cancellationToken.IsCancellationRequested)
                    {
                        throw new OperationCanceledException("已取消", cancellationToken);
                    }
                    throw new TinyPostException(ErrorCodes.HttpRequestFailed, $"请求失败: {ex.Message}", ex);
                }

                using (response)
                {
                    var status = (int)response.StatusCode;
                    var hopCookies = GetSetCookieLines(response);
                    var currentUrlString = currentUri.AbsoluteUri;
                    foreach (var line in hopCookies)
                    {
                        setCookies.Add(new SetCookieEvent(currentUrlString, line));
                    }
                    var location = GetFirstHeader(response, "Location");
                    if (followRedirects && RedirectCodes.Contains(status) && !string.IsNullOrEmpty(location) && hop < MaxRedirects)
                    {
                        if (!Uri.TryCreate(currentUri, location, out var nextUri))
                        {
                            throw new TinyPostException(ErrorCodes.HttpRedirectLocationInvalid, "重定向 Location 无效");
                        }
                        redirects.Add(new RedirectHop(status, currentUrlString, nextUri.AbsoluteUri));
                        var nextMethod = HopMethod(status, currentMethod);
                        if (nextMethod == "GET" || nextMethod == "HEAD")
                        {
                            currentBody = Array.Empty<byte>();
                        }
                        currentMethod = nextMethod;
                        currentUri = nextUri;
                        hop += 1;
                        continue;
                    }

                    byte[] bytes;
                    try
                    {
                        bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (slot.Cancelled || cancellationToken.IsCancellationRequested)
                    {
                        throw new OperationCanceledException("已取消", cancellationToken);
                    }
                    catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
                    {
                        throw new TinyPostException(ErrorCodes.HttpTimeout, "请求超时");
                    }
                    catch (HttpRequestException ex)
                    {
                        if (slot.Cancelled || cancellationToken.IsCancellationRequested)
                        {
                            throw new OperationCanceledException("已取消", cancellationToken);
                        }
                        throw new TinyPostException(ErrorCodes.HttpRequestFailed, $"请求失败: {ex.Message}", ex);
                    }
                    catch (IOException ex)
                    {
                        if (slot.Cancelled || cancellationToken.IsCancellationRequested)
                        {
                            throw new OperationCanceledException("已取消", cancellationToken);
                        }
                        throw new TinyPostException(ErrorCodes.HttpRequestFailed, $"请求失败: {ex.Message}", ex);
                    }

                    ThrowIfCancelledOrTimedOut(slot, cancellationToken, timeoutCts, started, timeoutMs);

                    var responseHeaders = BuildResponseHeaders(response, hopCookies);
                    var contentType = responseHeaders.TryGetValue("content-type", out var ct) ? ct : "";
                    var textual = ContentTypeHelper.IsTextContentType(contentType);
                    lock (_sync)
                    {
                        if (textual)
                        {
                            _binaries.Remove(requestId);
                        }
                        else
                        {
                            _binaries[requestId] = bytes.ToArray();
                        }
                    }

                    var statusText = StandardStatusText.TryGetValue(status, out var standard)
                        ? standard
                        : response.ReasonPhrase ?? "";

                    return new HttpResponsePayload
                    {
                        Status = status,
                        StatusText = statusText,
                        Headers = responseHeaders,
                        Body = textual ? Encoding.UTF8.GetString(bytes) : "",
                        DurationMs = started.ElapsedMilliseconds,
                        Error = null,
                        Url = currentUri.AbsoluteUri,
                        SizeBytes = bytes.LongLength,
                        Redirects = redirects.Count > 0 ? redirects : null,
                        Binary = !textual,
                        ContentType = contentType.Length > 0 ? contentType : null,
                        SetCookies = setCookies.Count > 0 ? setCookies : null,
                    };
                }
            }
        }
        finally
        {
            lock (_sync)
            {
                if (_inflight.TryGetValue(requestId, out var current) && ReferenceEquals(current, slot))
                {
                    _inflight.Remove(requestId);
                    _inflightOrder.Remove(requestId);
                }
            }
            slot.Cts.Dispose();
        }
    }

    public async Task<bool> SaveBinaryResponseAsync(string requestId, string destinationPath, CancellationToken cancellationToken = default)
    {
        _database?.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        await Task.CompletedTask;
        var key = string.IsNullOrEmpty(requestId) ? DefaultRequestId : requestId;
        byte[]? bytes;
        lock (_sync)
        {
            _binaries.TryGetValue(key, out bytes);
            if (bytes != null) bytes = bytes.ToArray();
        }
        if (bytes == null) return false;
        try
        {
            await File.WriteAllBytesAsync(destinationPath, bytes, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.FileWriteFailed, $"文件写入失败：{destinationPath}", ex);
        }
    }

    private static void ThrowIfCancelledOrTimedOut(
        InflightSlot slot,
        CancellationToken cancellationToken,
        CancellationTokenSource timeoutCts,
        Stopwatch started,
        int timeoutMs)
    {
        if (slot.Cancelled || cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("已取消", cancellationToken);
        }
        if (timeoutCts.IsCancellationRequested || started.ElapsedMilliseconds >= timeoutMs)
        {
            throw new TinyPostException(ErrorCodes.HttpTimeout, "请求超时");
        }
    }

    private static string HopMethod(int status, string method)
    {
        if (status == 303) return "GET";
        if ((status == 301 || status == 302) && method != "GET" && method != "HEAD") return "GET";
        return method;
    }

    private static Dictionary<string, string> BuildHeaderMap(IReadOnlyList<HeaderItem>? headers)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (headers == null) return map;
        foreach (var header in headers)
        {
            if (header == null) continue;
            var key = (header.Key ?? "").Trim();
            if (key.Length == 0 || !header.Enabled) continue;
            map[key] = header.Value ?? "";
        }
        return map;
    }

    private static Dictionary<string, string> ApplyHeader(Dictionary<string, string> headers, string key, string value)
    {
        var next = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in headers)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) continue;
            next[pair.Key] = pair.Value;
        }
        next["Content-Type"] = value;
        return next;
    }

    private static void ApplyRequestHeaders(HttpRequestMessage request, Dictionary<string, string> headers)
    {
        foreach (var pair in headers)
        {
            if (string.Equals(pair.Key, "content-length", StringComparison.OrdinalIgnoreCase)) continue;
            if (request.Headers.TryAddWithoutValidation(pair.Key, pair.Value)) continue;
            request.Content ??= new ByteArrayContent(Array.Empty<byte>());
            request.Content.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
        }
    }

    private static byte[] ReadAllBytes(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static (byte[] Body, string ContentType) LoadMultipart(IReadOnlyList<MultipartPartPayload> parts)
    {
        var builderParts = new List<MultipartPart>();
        foreach (var part in parts)
        {
            var name = (part.Name ?? "").Trim();
            if (name.Length == 0)
            {
                throw new TinyPostException(ErrorCodes.RequestMultipartFieldNameEmpty, "multipart 字段名为空");
            }
            if (!string.IsNullOrEmpty(part.FilePath))
            {
                if (!File.Exists(part.FilePath))
                {
                    throw new TinyPostException(ErrorCodes.RequestMultipartFileNotFound, $"文件不存在：{part.FilePath}");
                }
                byte[] data;
                try
                {
                    data = ReadAllBytes(part.FilePath);
                }
                catch (Exception ex)
                {
                    throw new TinyPostException(ErrorCodes.RequestMultipartFileNotFound, $"文件不存在：{part.FilePath}", ex);
                }
                var fileName = string.IsNullOrEmpty(part.FileName) ? Path.GetFileName(part.FilePath) : part.FileName;
                var contentType = string.IsNullOrEmpty(part.ContentType) ? "application/octet-stream" : part.ContentType;
                builderParts.Add(new MultipartPart(name, data, fileName, contentType));
            }
            else
            {
                builderParts.Add(new MultipartPart(name, Encoding.UTF8.GetBytes(part.Text ?? "")));
            }
        }
        var built = MultipartBuilder.Build(builderParts);
        return (built.Body, built.ContentType);
    }

    private static TlsMaterial? LoadTls(TlsRequestConfig? tls, bool isHttps)
    {
        if (tls == null) return null;
        var certPath = (tls.CertPath ?? "").Trim();
        var keyPath = (tls.KeyPath ?? "").Trim();
        var caPath = (tls.CaPath ?? "").Trim();
        if (certPath.Length == 0 && keyPath.Length == 0 && caPath.Length == 0 && string.IsNullOrEmpty(tls.Passphrase))
        {
            return null;
        }
        if (!isHttps)
        {
            throw new TinyPostException(ErrorCodes.TlsHttpsOnly, "客户端证书仅适用于 https");
        }
        if (certPath.Length == 0 || keyPath.Length == 0)
        {
            throw new TinyPostException(ErrorCodes.TlsCertKeyRequired, "客户端证书需要同时选择 cert 与 key");
        }
        if (!File.Exists(certPath))
        {
            throw new TinyPostException(ErrorCodes.TlsCertNotFound, $"证书文件不存在：{certPath}");
        }
        if (!File.Exists(keyPath))
        {
            throw new TinyPostException(ErrorCodes.TlsKeyNotFound, $"私钥文件不存在：{keyPath}");
        }
        if (caPath.Length > 0 && !File.Exists(caPath))
        {
            throw new TinyPostException(ErrorCodes.TlsCaNotFound, $"CA 文件不存在：{caPath}");
        }

        X509Certificate2 cert;
        try
        {
            var passphrase = tls.Passphrase?.Trim();
            var certPem = "";
            try
            {
                certPem = File.ReadAllText(certPath);
            }
            catch
            {
                // 非文本证书文件（如 PFX）
            }
            X509Certificate2 loaded;
            if (certPem.Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(passphrase))
                {
                    try
                    {
                        loaded = X509Certificate2.CreateFromEncryptedPemFile(certPath, passphrase, keyPath);
                    }
                    catch (CryptographicException)
                    {
                        loaded = X509Certificate2.CreateFromPemFile(certPath, keyPath);
                    }
                }
                else
                {
                    loaded = X509Certificate2.CreateFromPemFile(certPath, keyPath);
                }
            }
            else
            {
                loaded = new X509Certificate2(certPath, passphrase, X509KeyStorageFlags.Exportable);
            }
            cert = NormalizeClientCertificate(loaded);
            if (!ReferenceEquals(cert, loaded)) loaded.Dispose();
        }
        catch (Exception ex)
        {
            throw new TinyPostException(
                ErrorCodes.TlsLoadFailed,
                "证书或私钥加载失败：请检查证书与私钥是否匹配、格式是否受支持、口令是否正确",
                ex);
        }

        X509Certificate2Collection? caCollection = null;
        if (caPath.Length > 0)
        {
            try
            {
                caCollection = new X509Certificate2Collection();
                var caText = File.ReadAllText(caPath);
                if (caText.Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal))
                {
                    caCollection.ImportFromPem(caText);
                }
                else
                {
                    caCollection.Add(new X509Certificate2(caPath));
                }
            }
            catch (Exception ex)
            {
                throw new TinyPostException(
                    ErrorCodes.TlsLoadFailed,
                    "证书或私钥加载失败：请检查证书与私钥是否匹配、格式是否受支持、口令是否正确",
                    ex);
            }
        }
        return new TlsMaterial(cert, caCollection);
    }

    private static X509Certificate2 NormalizeClientCertificate(X509Certificate2 certificate)
    {
        if (!certificate.HasPrivateKey) return certificate;
        try
        {
            // PEM 加载的私钥是临时密钥，Windows Schannel 客户端认证需要持久化/可导出密钥容器
            var pfx = certificate.Export(X509ContentType.Pkcs12);
            return new X509Certificate2(
                pfx,
                (string?)null,
                X509KeyStorageFlags.Exportable | X509KeyStorageFlags.UserKeySet);
        }
        catch
        {
            return certificate;
        }
    }

    private static SocketsHttpHandler CreateHandler(bool insecure, TlsMaterial? tls, int timeoutMs)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromMilliseconds(Math.Max(1000, timeoutMs)),
        };
        if (tls != null)
        {
            handler.SslOptions.ClientCertificates = new X509CertificateCollection { tls.Cert };
        }
        if (insecure)
        {
            handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true;
        }
        else if (tls?.Ca != null)
        {
            var ca = tls.Ca;
            handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
            {
                if (certificate == null) return false;
                if ((errors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0) return false;
                try
                {
                    using var serverCert = new X509Certificate2(certificate);
                    using var chain = new X509Chain();
                    chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                    chain.ChainPolicy.CustomTrustStore.AddRange(ca);
                    chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                    return chain.Build(serverCert);
                }
                catch
                {
                    return false;
                }
            };
        }
        return handler;
    }

    private static List<string> GetSetCookieLines(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return values.ToList();
        }
        return new List<string>();
    }

    private static string? GetFirstHeader(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values))
        {
            return values.FirstOrDefault();
        }
        return null;
    }

    private static IReadOnlyDictionary<string, string> BuildResponseHeaders(HttpResponseMessage response, List<string> hopCookies)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        void Add(string name, IEnumerable<string> values)
        {
            var key = name.ToLowerInvariant();
            if (key == "set-cookie")
            {
                result[key] = string.Join("\n", hopCookies);
                return;
            }
            result[key] = string.Join(", ", values);
        }
        foreach (var header in response.Headers)
        {
            Add(header.Key, header.Value);
        }
        foreach (var header in response.Content.Headers)
        {
            Add(header.Key, header.Value);
        }
        return result;
    }
}
