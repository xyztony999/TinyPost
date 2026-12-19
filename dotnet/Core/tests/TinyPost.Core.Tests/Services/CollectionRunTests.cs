using System.Collections.Concurrent;
using System.Text;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class CollectionRunTests
{
    private sealed class RecordingProgress : IProgress<RunProgressEvent>
    {
        public ConcurrentQueue<RunProgressEvent> Events { get; } = new();
        public void Report(RunProgressEvent value) => Events.Enqueue(value);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("等待运行条件超时");
            await Task.Delay(10);
        }
    }

    private static async Task<long> AddRequestAsync(
        TestCore ctx,
        long collectionId,
        string name,
        string url,
        HttpMethod method = HttpMethod.GET,
        RequestMeta? meta = null,
        AuthConfig? auth = null)
    {
        var saved = await ctx.Core.Collections.SaveRequestAsync(new SaveRequestInput
        {
            CollectionId = collectionId,
            Name = name,
            Method = method,
            Url = url,
            Auth = auth,
            Meta = meta ?? RequestMeta.Default,
        });
        return saved.Id;
    }

    [Fact]
    public async Task 串行运行_提取写回供后续使用_过滤不参与_汇总与进度()
    {
        await using var server = new LoopbackHttpServer(req => req.Path switch
        {
            "/login" => new ServerResponse
            {
                Status = 200,
                Headers = { ("Content-Type", "application/json"), ("Set-Cookie", "sid=1; Path=/") },
                Body = Encoding.UTF8.GetBytes("{\"token\":\"abc\"}"),
            },
            "/data" => new ServerResponse
            {
                Status = 200,
                Headers = { ("Content-Type", "application/json") },
                Body = Encoding.UTF8.GetBytes("{\"ok\":true}"),
            },
            _ => new ServerResponse { Status = 500, Reason = "Internal Server Error" },
        });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", server.BaseUrl), new VariableItem("token", "") },
            MakeActive = true,
        });
        var collection = await ctx.Core.Collections.CreateAsync("登录链路");
        await AddRequestAsync(ctx, collection.Id, "登录", "{{baseUrl}}/login", HttpMethod.POST, new RequestMeta
        {
            Extractors = new[] { new ExtractRule("$.token", "token", true) },
            RunEnabled = true,
        });
        await AddRequestAsync(ctx, collection.Id, "取数", "{{baseUrl}}/data", auth: new AuthConfig { Type = AuthType.Bearer, BearerToken = "{{token}}" });
        await AddRequestAsync(ctx, collection.Id, "不参与", "{{baseUrl}}/skip", meta: new RequestMeta { RunEnabled = false });

        var progress = new RecordingProgress();
        var result = await ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = collection.Id }, progress);
        Assert.Equal(CollectionRunStatus.Completed, result.Status);
        Assert.False(result.Cancelled);
        Assert.Equal("已跑完「登录链路」", result.Summary);
        Assert.Equal(2, result.Steps.Count);
        Assert.Equal("登录", result.Steps[0].Name);
        Assert.Equal(RunStepStatus.Succeeded, result.Steps[0].StepStatus);
        Assert.Single(result.Steps[0].ExtractionHits);
        Assert.Equal("abc", result.Steps[0].ExtractionHits[0].Value);
        Assert.Equal(200, result.Steps[0].Status);
        Assert.Equal(RunStepStatus.Succeeded, result.Steps[1].StepStatus);
        Assert.NotNull(result.UpdatedEnvironment);
        Assert.Equal("abc", result.UpdatedEnvironment!.Variables.Single(v => v.Key == "token").Value);
        Assert.Equal("sid", result.UpdatedEnvironment.Cookies.Items.Single().Name);

        var recorded = server.Snapshot();
        Assert.Equal(new[] { "/login", "/data" }, recorded.Select(r => r.Path).ToArray());
        Assert.Equal("Bearer abc", recorded[1].Headers["Authorization"]);
        Assert.Equal("sid=1", recorded[1].Headers["Cookie"]);
        Assert.Equal(2, (await ctx.Core.History.ListAsync()).Count);

        var events = progress.Events.ToList();
        Assert.Contains(events, e => e.IsFinal && e.Status == CollectionRunStatus.Completed);
        Assert.Contains(events, e => !e.IsFinal && e.Step != null && e.Step.StepStatus == RunStepStatus.Sending);
        Assert.Contains(events, e => !e.IsFinal && e.Step != null && e.Step.StepStatus == RunStepStatus.Succeeded);
    }

    [Fact]
    public async Task 非2xx停止且不提取_仍合并Cookie()
    {
        await using var server = new LoopbackHttpServer(_ => new ServerResponse
        {
            Status = 401,
            Reason = "Unauthorized",
            Headers = { ("Content-Type", "application/json"), ("Set-Cookie", "sid=2; Path=/") },
            Body = Encoding.UTF8.GetBytes("{\"token\":\"nope\"}"),
        });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", server.BaseUrl), new VariableItem("token", "keep") },
            MakeActive = true,
        });
        var collection = await ctx.Core.Collections.CreateAsync("C");
        await AddRequestAsync(ctx, collection.Id, "登录", "{{baseUrl}}/login", HttpMethod.POST, new RequestMeta
        {
            Extractors = new[] { new ExtractRule("$.token", "token", true) },
        });
        await AddRequestAsync(ctx, collection.Id, "后续", "{{baseUrl}}/after");
        var result = await ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = collection.Id });
        Assert.Equal(CollectionRunStatus.Stopped, result.Status);
        Assert.False(result.Cancelled);
        Assert.Single(result.Steps);
        Assert.Equal(RunStepStatus.Stopped, result.Steps[0].StepStatus);
        Assert.True(result.Steps[0].Stopped);
        Assert.Equal(401, result.Steps[0].Status);
        Assert.Empty(result.Steps[0].ExtractionHits);
        Assert.Equal("已停止：登录（401）", result.Summary);
        Assert.Single(server.Snapshot());
        var active = await ctx.Core.Environments.GetActiveAsync();
        Assert.Equal("keep", active!.Variables.Single(v => v.Key == "token").Value);
        Assert.Equal("2", active.Cookies.Items.Single().Value);
        Assert.NotNull(result.UpdatedEnvironment);
        Assert.Single(await ctx.Core.History.ListAsync());
    }

    [Fact]
    public async Task 二进制响应停止_步骤异常记入Error并停止()
    {
        await using var server = new LoopbackHttpServer(_ => new ServerResponse
        {
            Status = 200,
            Headers = { ("Content-Type", "application/octet-stream") },
            Body = new byte[] { 1, 2, 3 },
        });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", server.BaseUrl) },
            MakeActive = true,
        });
        var collection = await ctx.Core.Collections.CreateAsync("C");
        await AddRequestAsync(ctx, collection.Id, "下载", "{{baseUrl}}/bin");
        await AddRequestAsync(ctx, collection.Id, "后续", "{{baseUrl}}/after");
        var binaryRun = await ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = collection.Id });
        Assert.Equal(CollectionRunStatus.Stopped, binaryRun.Status);
        Assert.Single(binaryRun.Steps);
        Assert.True(binaryRun.Steps[0].Binary);
        Assert.True(binaryRun.Steps[0].Stopped);
        Assert.Equal(RunStepStatus.Stopped, binaryRun.Steps[0].StepStatus);
        Assert.Equal("已停止：下载（200）", binaryRun.Summary);
        Assert.Single(server.Snapshot());

        var badCollection = await ctx.Core.Collections.CreateAsync("Bad");
        await AddRequestAsync(ctx, badCollection.Id, "坏地址", "{{missing}}/x");
        await AddRequestAsync(ctx, badCollection.Id, "不应执行", "{{baseUrl}}/after");
        var badRun = await ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = badCollection.Id });
        Assert.Equal(CollectionRunStatus.Stopped, badRun.Status);
        Assert.Single(badRun.Steps);
        Assert.Equal(RunStepStatus.Failed, badRun.Steps[0].StepStatus);
        Assert.True(badRun.Steps[0].Stopped);
        Assert.NotNull(badRun.Steps[0].Error);
        Assert.StartsWith("已停止：坏地址（", badRun.Summary);
        Assert.Single(server.Snapshot());
    }

    [Fact]
    public async Task 取消返回Cancelled并保留已完成步骤与变量()
    {
        await using var server = new LoopbackHttpServer(req =>
        {
            if (req.Path == "/slow") return new ServerResponse { Delay = TimeSpan.FromSeconds(5), SuppressResponse = true };
            return new ServerResponse
            {
                Status = 200,
                Headers = { ("Content-Type", "application/json") },
                Body = Encoding.UTF8.GetBytes("{\"token\":\"abc\"}"),
            };
        });
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", server.BaseUrl), new VariableItem("token", "") },
            MakeActive = true,
        });
        var collection = await ctx.Core.Collections.CreateAsync("链路");
        await AddRequestAsync(ctx, collection.Id, "第一步", "{{baseUrl}}/ok", meta: new RequestMeta
        {
            Extractors = new[] { new ExtractRule("$.token", "token", true) },
        });
        await AddRequestAsync(ctx, collection.Id, "第二步", "{{baseUrl}}/slow");
        await AddRequestAsync(ctx, collection.Id, "第三步", "{{baseUrl}}/after");

        using var cts = new CancellationTokenSource();
        var task = ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = collection.Id }, null, cts.Token);
        await WaitUntilAsync(() => server.Snapshot().Any(r => r.Path == "/slow"));
        cts.Cancel();
        var result = await task;
        Assert.Equal(CollectionRunStatus.Cancelled, result.Status);
        Assert.True(result.Cancelled);
        Assert.Equal("已取消「链路」", result.Summary);
        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(RunStepStatus.Succeeded, result.Steps[0].StepStatus);
        Assert.Equal(RunStepStatus.Cancelled, result.Steps[1].StepStatus);
        Assert.Equal("已取消", result.Steps[1].Error);
        Assert.DoesNotContain(server.Snapshot(), r => r.Path == "/after");
        var active = await ctx.Core.Environments.GetActiveAsync();
        Assert.Equal("abc", active!.Variables.Single(v => v.Key == "token").Value);
        Assert.Single(await ctx.Core.History.ListAsync());

        // 已取消的 token 直接返回 Cancelled 结果而非抛异常
        using var preCancelled = new CancellationTokenSource();
        preCancelled.Cancel();
        var cancelledResult = await ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = collection.Id }, null, preCancelled.Token);
        Assert.Equal(CollectionRunStatus.Cancelled, cancelledResult.Status);
        Assert.True(cancelledResult.Cancelled);
        Assert.Empty(cancelledResult.Steps);
    }

    [Fact]
    public async Task 前置校验与单飞守卫()
    {
        await using var server = new LoopbackHttpServer(req => req.Path == "/slow"
            ? new ServerResponse { Delay = TimeSpan.FromSeconds(5), SuppressResponse = true }
            : new ServerResponse { Status = 200, Body = Encoding.UTF8.GetBytes("ok") });
        await using var ctx = await TestCore.CreateAsync();
        var noEnv = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = 1 }));
        Assert.Equal(ErrorCodes.EnvNoActive, noEnv.Code);

        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", server.BaseUrl) },
            MakeActive = true,
        });
        var missing = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = 404 }));
        Assert.Equal(ErrorCodes.CollectionNotFound, missing.Code);

        var empty = await ctx.Core.Collections.CreateAsync("空");
        var emptyError = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = empty.Id }));
        Assert.Equal(ErrorCodes.RunCollectionEmpty, emptyError.Code);

        var noneEnabled = await ctx.Core.Collections.CreateAsync("无参与项");
        await AddRequestAsync(ctx, noneEnabled.Id, "停用", "{{baseUrl}}/ok", meta: new RequestMeta { RunEnabled = false });
        var noRequests = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = noneEnabled.Id }));
        Assert.Equal(ErrorCodes.RunNoRequests, noRequests.Code);

        var slow = await ctx.Core.Collections.CreateAsync("慢");
        await AddRequestAsync(ctx, slow.Id, "慢步骤", "{{baseUrl}}/slow");
        using var cts = new CancellationTokenSource();
        var firstTask = ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = slow.Id }, null, cts.Token);
        await WaitUntilAsync(() => server.Snapshot().Any(r => r.Path == "/slow"));
        var busy = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = slow.Id }));
        Assert.Equal(ErrorCodes.RunAlreadyRunning, busy.Code);
        cts.Cancel();
        var cancelled = await firstTask;
        Assert.Equal(CollectionRunStatus.Cancelled, cancelled.Status);
    }
}
