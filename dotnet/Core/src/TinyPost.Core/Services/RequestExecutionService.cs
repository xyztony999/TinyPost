using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Services;

/// <summary>单请求执行编排实现：渲染/准备 → 发送 → 历史 → Cookie/提取回写（TP-BR-04/05/07/09）。</summary>
internal sealed class RequestExecutionService : IRequestExecutionService
{
    private readonly IHttpService _http;
    private readonly EnvironmentService _environments;
    private readonly SettingsService _settings;
    private readonly HistoryService _history;

    public RequestExecutionService(
        IHttpService http,
        EnvironmentService environments,
        SettingsService settings,
        HistoryService history)
    {
        _http = http;
        _environments = environments;
        _settings = settings;
        _history = history;
    }

    public async Task<HttpRequestPayload> PrepareAsync(PrepareRequestInput input, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        cancellationToken.ThrowIfCancellationRequested();
        input ??= new PrepareRequestInput();
        var definition = input.Definition ?? new RequestDefinition();
        var meta = definition.Meta ?? RequestMeta.Default;
        var env = await _environments.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        var settings = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);

        var variables = VariableRenderer.ToMap(env?.Variables);
        var jar = env?.Cookies ?? CookieJarCodec.Empty();
        var method = definition.Method.ToString();
        var skipBody = method == "GET" || method == "HEAD";

        if (!skipBody && meta.BodyMode == BodyMode.FormData)
        {
            foreach (var field in meta.FormFields ?? Array.Empty<FormField>())
            {
                if (field == null || !field.Enabled || string.IsNullOrWhiteSpace(field.Key)) continue;
                if (field.Type == FormFieldType.File && VariableRenderer.Render(field.Value ?? "", variables).Trim().Length == 0)
                {
                    throw new TinyPostException(ErrorCodes.RequestFormFileRequired, $"请为「{field.Key}」选择文件");
                }
            }
        }

        var cleanedHeaders = (definition.Headers ?? Array.Empty<HeaderItem>())
            .Where(header => header != null && !string.IsNullOrWhiteSpace(header.Key) && header.Enabled)
            .ToList();
        var resolvedUrl = VariableRenderer.Render((definition.Url ?? "").Trim(), variables);
        var resolvedHeaders = cleanedHeaders
            .Select(header => new HeaderItem(
                VariableRenderer.Render(header.Key, variables),
                VariableRenderer.Render(header.Value ?? "", variables),
                true))
            .ToList();
        IReadOnlyList<HeaderItem> finalHeaders = AuthApplier.Apply(
            resolvedHeaders,
            definition.Auth ?? new AuthConfig(),
            variables);
        if (jar.Enabled && !finalHeaders.Any(header => string.Equals((header.Key ?? "").ToLowerInvariant(), "cookie", StringComparison.Ordinal)))
        {
            var cookie = CookieJarCodec.BuildCookieHeader(jar, resolvedUrl);
            if (cookie.Length > 0)
            {
                finalHeaders = finalHeaders.Append(new HeaderItem("Cookie", cookie, true)).ToList();
            }
        }

        var sendMultipart = !skipBody && meta.BodyMode == BodyMode.FormData;
        var sendUrlEncoded = !skipBody && meta.BodyMode == BodyMode.UrlEncoded;
        string? encodedBody = null;
        if (sendUrlEncoded)
        {
            var fields = (meta.UrlEncodedFields ?? Array.Empty<UrlEncodedField>())
                .Where(field => field != null && field.Enabled &&
                                (!string.IsNullOrWhiteSpace(field.Key) || !string.IsNullOrWhiteSpace(field.Value)))
                .Select(field => new UrlEncodedField(
                    VariableRenderer.Render(field.Key ?? "", variables),
                    VariableRenderer.Render(field.Value ?? "", variables),
                    true))
                .ToList();
            encodedBody = UrlEncodedBuilder.Encode(fields);
        }

        List<MultipartPartPayload>? multipart = null;
        if (sendMultipart)
        {
            var parts = new List<MultipartPartPayload>();
            foreach (var field in meta.FormFields ?? Array.Empty<FormField>())
            {
                if (field == null || !field.Enabled || string.IsNullOrWhiteSpace(field.Key)) continue;
                var isFile = field.Type == FormFieldType.File;
                parts.Add(new MultipartPartPayload(
                    VariableRenderer.Render(field.Key ?? "", variables),
                    isFile ? null : VariableRenderer.Render(field.Value ?? "", variables),
                    isFile ? VariableRenderer.Render(field.Value ?? "", variables) : null,
                    !string.IsNullOrEmpty(field.FileName) ? VariableRenderer.Render(field.FileName, variables) : field.FileName,
                    !string.IsNullOrEmpty(field.ContentType) ? VariableRenderer.Render(field.ContentType, variables) : field.ContentType));
            }
            if (parts.Count > 0) multipart = parts;
        }

        string? body;
        if (skipBody || sendMultipart) body = null;
        else if (sendUrlEncoded) body = encodedBody;
        else body = VariableRenderer.Render(definition.Body ?? "", variables);

        if (string.IsNullOrWhiteSpace(resolvedUrl))
        {
            throw new TinyPostException(ErrorCodes.RequestUrlRequired, "请填写请求 URL");
        }
        if (!Uri.TryCreate(resolvedUrl, UriKind.Absolute, out _))
        {
            throw new TinyPostException(ErrorCodes.RequestUrlInvalid, "URL 无效");
        }

        return new HttpRequestPayload
        {
            Method = method,
            Url = resolvedUrl,
            Headers = finalHeaders,
            Body = body,
            Multipart = multipart,
            UrlEncoded = sendUrlEncoded,
            Tls = MergeTls(env?.Tls, input.TlsPassphrase, input.TlsOverride),
            Insecure = settings.Insecure,
            TimeoutMs = settings.TimeoutMs,
            FollowRedirects = settings.FollowRedirects,
            RequestId = input.RequestId ?? "composer",
        };
    }

    public async Task<SendRequestResult> SendAsync(SendRequestInput input, CancellationToken cancellationToken = default)
    {
        input ??= new SendRequestInput();
        var definition = input.Definition ?? new RequestDefinition();
        var payload = await PrepareAsync(new PrepareRequestInput
        {
            Definition = definition,
            TlsPassphrase = input.TlsPassphrase,
            RequestId = input.RequestId,
            TlsOverride = input.TlsOverride,
        }, cancellationToken).ConfigureAwait(false);

        var response = await _http.SendAsync(payload, cancellationToken).ConfigureAwait(false);

        var meta = definition.Meta ?? RequestMeta.Default;
        var historyInput = new HistoryAppendInput(
            definition.Method,
            definition.Url ?? "",
            definition.Headers ?? Array.Empty<HeaderItem>(),
            definition.Body ?? "",
            definition.Auth ?? new AuthConfig(),
            definition.Query ?? Array.Empty<QueryItem>(),
            meta,
            response);
        var history = await _history.AppendEntryAsync(historyInput, cancellationToken).ConfigureAwait(false);

        var activeEnv = await _environments.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        var hits = new List<ExtractionHit>();
        EnvironmentInfo? updatedEnvironment = null;

        if (activeEnv != null)
        {
            var variables = activeEnv.Variables.ToList();
            var jar = activeEnv.Cookies ?? CookieJarCodec.Empty();
            var cookieChanged = false;
            if (jar.Enabled && response.SetCookies != null && response.SetCookies.Count > 0)
            {
                jar = CookieJarCodec.MergeSetCookies(jar, response.SetCookies);
                cookieChanged = true;
            }

            var extractors = meta.Extractors ?? Array.Empty<ExtractRule>();
            var extractionSucceeded = false;
            var success2xx = response.Status >= 200 && response.Status < 300;
            if (success2xx && !response.Binary && extractors.Count > 0)
            {
                var rawHits = JsonPathEvaluator.ExtractByRules(response.Body, extractors);
                hits.AddRange(rawHits);
                foreach (var hit in rawHits)
                {
                    if (!hit.Ok || hit.Value == null) continue;
                    var index = variables.FindIndex(item => item.Key == hit.Variable);
                    if (index >= 0) variables[index] = new VariableItem(hit.Variable, hit.Value);
                    else variables.Add(new VariableItem(hit.Variable, hit.Value));
                    extractionSucceeded = true;
                }
            }

            if (cookieChanged || extractionSucceeded)
            {
                updatedEnvironment = await _environments.UpdateExecutionContextAsync(
                    activeEnv.Id,
                    variables,
                    cookieChanged ? jar : null,
                    CancellationToken.None).ConfigureAwait(false);
            }
        }
        else
        {
            var extractors = meta.Extractors ?? Array.Empty<ExtractRule>();
            if (extractors.Count > 0 && response.Status >= 200 && response.Status < 300 && !response.Binary)
            {
                var rawHits = JsonPathEvaluator.ExtractByRules(response.Body, extractors);
                hits.AddRange(rawHits.Select(hit => new ExtractionHit(hit.Variable, hit.Path, false, null, "没有活动环境")));
            }
        }

        return new SendRequestResult(response, history, hits, updatedEnvironment);
    }

    public async Task<IReadOnlyList<ExtractionHit>> ExtractToActiveEnvironmentAsync(ExtractionInput input, CancellationToken cancellationToken = default)
    {
        input ??= new ExtractionInput();
        var activeEnv = await _environments.GetActiveAsync(cancellationToken).ConfigureAwait(false);
        var rawHits = JsonPathEvaluator.ExtractByRules(input.ResponseBody, input.Rules);
        if (activeEnv == null)
        {
            return rawHits
                .Select(hit => new ExtractionHit(hit.Variable, hit.Path, false, null, "没有活动环境"))
                .ToList();
        }

        var variables = activeEnv.Variables.ToList();
        var changed = false;
        foreach (var hit in rawHits)
        {
            if (!hit.Ok || hit.Value == null) continue;
            var index = variables.FindIndex(item => item.Key == hit.Variable);
            if (index >= 0) variables[index] = new VariableItem(hit.Variable, hit.Value);
            else variables.Add(new VariableItem(hit.Variable, hit.Value));
            changed = true;
        }
        if (changed)
        {
            await _environments.UpdateExecutionContextAsync(activeEnv.Id, variables, null, cancellationToken).ConfigureAwait(false);
        }
        return rawHits;
    }

    private static TlsRequestConfig? MergeTls(TlsConfig? envTls, string? passphrase, TlsRequestConfig? tlsOverride)
    {
        var certPath = envTls?.CertPath ?? "";
        var keyPath = envTls?.KeyPath ?? "";
        var caPath = envTls?.CaPath ?? "";
        var effectivePassphrase = passphrase;
        if (tlsOverride != null)
        {
            if (!string.IsNullOrEmpty(tlsOverride.CertPath)) certPath = tlsOverride.CertPath;
            if (!string.IsNullOrEmpty(tlsOverride.KeyPath)) keyPath = tlsOverride.KeyPath;
            if (!string.IsNullOrEmpty(tlsOverride.CaPath)) caPath = tlsOverride.CaPath;
            if (!string.IsNullOrEmpty(tlsOverride.Passphrase)) effectivePassphrase = tlsOverride.Passphrase;
        }
        if (string.IsNullOrWhiteSpace(certPath) &&
            string.IsNullOrWhiteSpace(keyPath) &&
            string.IsNullOrWhiteSpace(caPath) &&
            string.IsNullOrEmpty(effectivePassphrase))
        {
            return null;
        }
        return new TlsRequestConfig(certPath, keyPath, caPath, effectivePassphrase);
    }
}
