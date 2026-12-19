using System.Text;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class RequestExecutionServiceTests
{
    [Fact]
    public async Task 发送成功_写历史_合并Cookie_提取写回并供后续请求使用()
    {
        await using var server = new LoopbackHttpServer(req =>
        {
            if (req.Path == "/login")
            {
                return new ServerResponse
                {
                    Status = 200,
                    Headers = { ("Content-Type", "application/json"), ("Set-Cookie", "sid=1; Path=/") },
                    Body = Encoding.UTF8.GetBytes("{\"token\":\"abc\"}"),
                };
            }
            return new ServerResponse
            {
                Status = 200,
                Headers = { ("Content-Type", "application/json") },
                Body = Encoding.UTF8.GetBytes("{\"ok\":true}"),
            };
        });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", server.BaseUrl), new VariableItem("token", "") },
            MakeActive = true,
        });

        var definition = new RequestDefinition
        {
            Method = HttpMethod.POST,
            Url = "{{baseUrl}}/login",
            Headers = new[] { new HeaderItem("Content-Type", "application/json", true) },
            Body = "{\"user\":\"ann\"}",
            Auth = new AuthConfig(),
            Query = new[] { new QueryItem("mode", "test") },
            Meta = new RequestMeta
            {
                BodyMode = BodyMode.Raw,
                Extractors = new[] { new ExtractRule("$.token", "token", true) },
                RunEnabled = true,
            },
        };
        var result = await ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = definition,
            RequestId = "composer",
        });
        Assert.Equal(200, result.Response.Status);
        Assert.Equal("{\"token\":\"abc\"}", result.Response.Body);
        Assert.Equal(1, result.History.Id);
        Assert.Equal("{{baseUrl}}/login", result.History.Url);
        Assert.Single(result.ExtractionHits);
        Assert.True(result.ExtractionHits[0].Ok);
        Assert.Equal("abc", result.ExtractionHits[0].Value);
        Assert.NotNull(result.UpdatedEnvironment);
        Assert.Equal("abc", result.UpdatedEnvironment!.Variables.Single(v => v.Key == "token").Value);
        Assert.Equal("sid", result.UpdatedEnvironment.Cookies.Items.Single().Name);
        Assert.Equal("1", result.UpdatedEnvironment.Cookies.Items.Single().Value);

        var history = await ctx.Core.History.ListAsync();
        Assert.Single(history);
        Assert.Equal(result.History.Id, history[0].Id);
        Assert.Equal("sid=1; Path=/", history[0].ResponseHeaders.ContainsKey("set-cookie") ? history[0].ResponseHeaders["set-cookie"] : null);
        Assert.Equal("mode", history[0].Query[0].Key);

        // 第二次请求使用提取后的 token 与 Cookie
        var second = await ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.GET,
                Url = "{{baseUrl}}/data",
                Auth = new AuthConfig { Type = AuthType.Bearer, BearerToken = "{{token}}" },
            },
            RequestId = "composer",
        });
        Assert.Equal(200, second.Response.Status);
        var dataRequest = server.Snapshot().Single(req => req.Path == "/data");
        Assert.Equal("Bearer abc", dataRequest.Headers["Authorization"]);
        Assert.Equal("sid=1", dataRequest.Headers["Cookie"]);
    }

    [Fact]
    public async Task 非2xx不提取_二进制不提取_历史存二进制占位()
    {
        await using var server = new LoopbackHttpServer(req => req.Path switch
        {
            "/deny" => new ServerResponse
            {
                Status = 401,
                Reason = "Unauthorized",
                Headers = { ("Content-Type", "application/json"), ("Set-Cookie", "sid=2; Path=/") },
                Body = Encoding.UTF8.GetBytes("{\"token\":\"nope\"}"),
            },
            "/bin" => new ServerResponse
            {
                Status = 200,
                Headers = { ("Content-Type", "application/octet-stream") },
                Body = new byte[] { 1, 2, 3, 4, 5 },
            },
            _ => new ServerResponse { Status = 200 },
        });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("token", "keep"), new VariableItem("baseUrl", server.BaseUrl) },
            Cookies = new CookieJar(true, new[] { new StoredCookie("sid", "1", "127.0.0.1", "/") }),
            MakeActive = true,
        });
        var deny = await ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.POST,
                Url = "{{baseUrl}}/deny",
                Meta = new RequestMeta { Extractors = new[] { new ExtractRule("$.token", "token", true) } },
            },
        });
        Assert.Equal(401, deny.Response.Status);
        Assert.Empty(deny.ExtractionHits);
        Assert.Equal(HistoryStatus.ClientError, deny.History.StatusKind);
        Assert.NotNull(deny.UpdatedEnvironment);
        Assert.Equal("keep", deny.UpdatedEnvironment!.Variables.Single(v => v.Key == "token").Value);
        Assert.Equal("2", deny.UpdatedEnvironment.Cookies.Items.Single(c => c.Name == "sid").Value);

        var bin = await ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.GET,
                Url = "{{baseUrl}}/bin",
                Meta = new RequestMeta { Extractors = new[] { new ExtractRule("$.token", "token", true) } },
            },
        });
        Assert.True(bin.Response.Binary);
        Assert.Empty(bin.Response.Body);
        Assert.Empty(bin.ExtractionHits);
        Assert.Null(bin.UpdatedEnvironment);
        Assert.Equal("[二进制响应 application/octet-stream，5 字节]", bin.History.ResponseBody);
        Assert.Contains(await ctx.Core.History.ListAsync(), entry => entry.Id == bin.History.Id && entry.ResponseBody == "[二进制响应 application/octet-stream，5 字节]");
    }

    [Fact]
    public async Task 无激活环境_提取命中记没有活动环境_历史仍写入()
    {
        await using var server = new LoopbackHttpServer(_ => new ServerResponse
        {
            Status = 200,
            Headers = { ("Content-Type", "application/json") },
            Body = Encoding.UTF8.GetBytes("{\"token\":\"abc\"}"),
        });
        await using var ctx = await TestCore.CreateAsync();
        Assert.Null(await ctx.Core.Environments.GetActiveAsync());
        var result = await ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.GET,
                Url = server.BaseUrl + "/ok",
                Meta = new RequestMeta { Extractors = new[] { new ExtractRule("$.token", "token", true) } },
            },
        });
        Assert.Null(result.UpdatedEnvironment);
        Assert.Single(result.ExtractionHits);
        Assert.False(result.ExtractionHits[0].Ok);
        Assert.Equal("没有活动环境", result.ExtractionHits[0].Error);
        Assert.Single(await ctx.Core.History.ListAsync());
    }

    [Fact]
    public async Task 校验失败与取消不写历史不改环境()
    {
        await using var server = new LoopbackHttpServer(req => req.Path == "/slow"
            ? new ServerResponse { Delay = TimeSpan.FromSeconds(3), SuppressResponse = true }
            : new ServerResponse { Status = 200, Body = Encoding.UTF8.GetBytes("ok") });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("token", "keep") },
            MakeActive = true,
        });
        var required = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition { Method = HttpMethod.GET, Url = " " },
        }));
        Assert.Equal(ErrorCodes.RequestUrlRequired, required.Code);
        var invalid = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition { Method = HttpMethod.GET, Url = "nope" },
        }));
        Assert.Equal(ErrorCodes.RequestUrlInvalid, invalid.Code);
        var fileRequired = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition
            {
                Method = HttpMethod.POST,
                Url = server.BaseUrl + "/form",
                Meta = new RequestMeta
                {
                    BodyMode = BodyMode.FormData,
                    FormFields = new[] { new FormField("file", FormFieldType.File, "", null, null, true) },
                },
            },
        }));
        Assert.Equal(ErrorCodes.RequestFormFileRequired, fileRequired.Code);
        Assert.Empty(await ctx.Core.History.ListAsync());

        using var cts = new CancellationTokenSource();
        var task = ctx.Core.Requests.SendAsync(new SendRequestInput
        {
            Definition = new RequestDefinition { Method = HttpMethod.GET, Url = server.BaseUrl + "/slow" },
            RequestId = "composer",
        }, cts.Token);
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!server.Snapshot().Any(r => r.Path == "/slow"))
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException();
            await Task.Delay(10);
        }
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Empty(await ctx.Core.History.ListAsync());
        var active = await ctx.Core.Environments.GetActiveAsync();
        Assert.Equal("keep", active!.Variables.Single(v => v.Key == "token").Value);
    }

    [Fact]
    public async Task 手动提取写入激活环境_无环境与规则错误写入hit()
    {
        await using var ctx = await TestCore.CreateAsync();
        var environments = await ctx.Core.Environments.EnsureDefaultEnvironmentAsync();
        var hits = await ctx.Core.Requests.ExtractToActiveEnvironmentAsync(new ExtractionInput
        {
            ResponseBody = "{\"data\":{\"token\":\"xyz\"}}",
            Rules = new[]
            {
                new ExtractRule("$.data.token", "token", true),
                new ExtractRule("$.missing", "missing", true),
                new ExtractRule("$.data.token", "off", false),
            },
        });
        Assert.Equal(2, hits.Count);
        Assert.True(hits[0].Ok);
        Assert.Equal("xyz", hits[0].Value);
        Assert.False(hits[1].Ok);
        Assert.Contains("属性不存在", hits[1].Error);
        var active = await ctx.Core.Environments.GetActiveAsync();
        Assert.Equal("xyz", active!.Variables.Single(v => v.Key == "token").Value);

        var invalidJson = await ctx.Core.Requests.ExtractToActiveEnvironmentAsync(new ExtractionInput
        {
            ResponseBody = "not-json",
            Rules = new[] { new ExtractRule("$.a", "a", true) },
        });
        Assert.Equal("响应不是合法 JSON", invalidJson.Single().Error);

        await using var noEnv = await TestCore.CreateAsync();
        var noEnvHits = await noEnv.Core.Requests.ExtractToActiveEnvironmentAsync(new ExtractionInput
        {
            ResponseBody = "{\"a\":1}",
            Rules = new[] { new ExtractRule("$.a", "a", true) },
        });
        Assert.False(noEnvHits.Single().Ok);
        Assert.Equal("没有活动环境", noEnvHits.Single().Error);
        Assert.Null(await noEnv.Core.Environments.GetActiveAsync());
        Assert.Single(environments);
    }
}
