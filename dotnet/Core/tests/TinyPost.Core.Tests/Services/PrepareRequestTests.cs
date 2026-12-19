using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class PrepareRequestTests
{
    private static RequestDefinition BaseDefinition() => new()
    {
        Method = HttpMethod.POST,
        Url = "{{baseUrl}}/login",
        Headers = new[] { new HeaderItem("Accept", "application/json", true) },
        Body = "",
        Auth = new AuthConfig(),
    };

    [Fact]
    public async Task 替换变量_编码urlencoded_并带上Cookie()
    {
        await using var ctx = await TestCore.CreateAsync();
        var jar = new CookieJar(true, new[]
        {
            new StoredCookie("sid", "abc", "127.0.0.1", "/", null, false, true),
        });
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[]
            {
                new VariableItem("baseUrl", "http://127.0.0.1:8080"),
                new VariableItem("name", "ann"),
            },
            Cookies = jar,
            MakeActive = true,
        });
        var definition = BaseDefinition() with
        {
            Meta = new RequestMeta
            {
                BodyMode = BodyMode.UrlEncoded,
                UrlEncodedFields = new[] { new UrlEncodedField("user", "{{name}}", true) },
            },
        };
        var prepared = await ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = definition,
            RequestId = "test",
        });
        Assert.Equal("http://127.0.0.1:8080/login", prepared.Url);
        Assert.Equal("user=ann", prepared.Body);
        Assert.True(prepared.UrlEncoded);
        Assert.Contains(prepared.Headers, header => header.Key == "Cookie" && header.Value == "sid=abc");
        Assert.Equal("test", prepared.RequestId);
        Assert.False(prepared.Insecure);
        Assert.Equal(60000, prepared.TimeoutMs);
        Assert.True(prepared.FollowRedirects);
    }

    [Fact]
    public async Task 手写Cookie优先_缺文件时不发送()
    {
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", "http://127.0.0.1:8080") },
            Cookies = new CookieJar(true, new[] { new StoredCookie("sid", "abc", "127.0.0.1", "/", null, false, true) }),
            MakeActive = true,
        });
        var withCookie = await ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = BaseDefinition() with
            {
                Headers = new[] { new HeaderItem("Cookie", "hand=1", true) },
            },
        });
        Assert.Equal(
            new[] { new HeaderItem("Cookie", "hand=1", true) },
            withCookie.Headers.Where(header => header.Key.ToLowerInvariant() == "cookie").ToArray());

        var ex = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = BaseDefinition() with
            {
                Meta = new RequestMeta
                {
                    BodyMode = BodyMode.FormData,
                    FormFields = new[] { new FormField("file", FormFieldType.File, "", null, null, true) },
                },
            },
        }));
        Assert.Equal(ErrorCodes.RequestFormFileRequired, ex.Code);
        Assert.Contains("选择文件", ex.Message);
    }

    [Fact]
    public async Task URL校验与认证头渲染()
    {
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("token", "abc") },
            MakeActive = true,
        });
        var required = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = new RequestDefinition { Method = HttpMethod.GET, Url = "  " },
        }));
        Assert.Equal(ErrorCodes.RequestUrlRequired, required.Code);
        var invalid = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = new RequestDefinition { Method = HttpMethod.GET, Url = "{{missing}}/x" },
        }));
        Assert.Equal(ErrorCodes.RequestUrlInvalid, invalid.Code);

        var payload = await ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.GET,
                Url = "http://127.0.0.1/x",
                Auth = new AuthConfig { Type = AuthType.Bearer, BearerToken = "{{token}}" },
                Meta = new RequestMeta
                {
                    BodyMode = BodyMode.FormData,
                    FormFields = new[] { new FormField("file", FormFieldType.File, "", null, null, true) },
                },
            },
        });
        Assert.Contains(payload.Headers, header => header.Key == "Authorization" && header.Value == "Bearer abc");
        Assert.Null(payload.Body);
        Assert.Null(payload.Multipart);
    }

    [Fact]
    public async Task 渲染form_data与raw请求体变量()
    {
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[]
            {
                new VariableItem("baseUrl", "http://127.0.0.1:8080"),
                new VariableItem("note", "hello"),
                new VariableItem("path", "/tmp/a.txt"),
                new VariableItem("fname", "a.txt"),
                new VariableItem("mime", "text/plain"),
                new VariableItem("id", "7"),
            },
            MakeActive = true,
        });
        var prepared = await ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.POST,
                Url = "{{baseUrl}}/upload",
                Meta = new RequestMeta
                {
                    BodyMode = BodyMode.FormData,
                    FormFields = new[]
                    {
                        new FormField("note", FormFieldType.Text, "{{note}}", null, null, true),
                        new FormField("file", FormFieldType.File, "{{path}}", "{{fname}}", "{{mime}}", true),
                        new FormField("", FormFieldType.Text, "drop", null, null, true),
                        new FormField("off", FormFieldType.Text, "drop", null, null, false),
                    },
                },
            },
        });
        Assert.NotNull(prepared.Multipart);
        Assert.Equal(2, prepared.Multipart!.Count);
        Assert.Equal("note", prepared.Multipart[0].Name);
        Assert.Equal("hello", prepared.Multipart[0].Text);
        Assert.Null(prepared.Multipart[0].FilePath);
        Assert.Equal("file", prepared.Multipart[1].Name);
        Assert.Null(prepared.Multipart[1].Text);
        Assert.Equal("/tmp/a.txt", prepared.Multipart[1].FilePath);
        Assert.Equal("a.txt", prepared.Multipart[1].FileName);
        Assert.Equal("text/plain", prepared.Multipart[1].ContentType);
        Assert.Null(prepared.Body);

        var raw = await ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.PUT,
                Url = "{{baseUrl}}/raw",
                Body = "{\"id\":{{id}}}",
                Headers = new[] { new HeaderItem("X-Id", "{{id}}", true) },
            },
        });
        Assert.Equal("{\"id\":7}", raw.Body);
        Assert.False(raw.UrlEncoded);
        Assert.Contains(raw.Headers, header => header.Key == "X-Id" && header.Value == "7");
    }

    [Fact]
    public async Task 请求级TLS覆盖与合并规则()
    {
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = Array.Empty<VariableItem>(),
            Tls = new TlsConfig("/env/cert.pem", "/env/key.pem", ""),
            MakeActive = true,
        });
        var payload = await ctx.Core.Requests.PrepareAsync(new PrepareRequestInput
        {
            Definition = new RequestDefinition { Method = HttpMethod.GET, Url = "https://127.0.0.1/x" },
            TlsPassphrase = "secret",
            TlsOverride = new TlsRequestConfig("/override/cert.pem", null, "/ca.pem", null),
        });
        Assert.NotNull(payload.Tls);
        Assert.Equal("/override/cert.pem", payload.Tls!.CertPath);
        Assert.Equal("/env/key.pem", payload.Tls.KeyPath);
        Assert.Equal("/ca.pem", payload.Tls.CaPath);
        Assert.Equal("secret", payload.Tls.Passphrase);
    }
}
