using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using TinyPost.App.Shared.Platform;
using TinyPost.App.Shared.ViewModels;
using TinyPost.Core;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit.Sdk;

namespace TinyPost.App.Shared.Tests;

public sealed class FakeFileDialogService : IFileDialogService
{
    public Queue<string?> OpenResults { get; } = new();

    public Queue<string?> SaveResults { get; } = new();

    public List<OpenFileDialogOptions?> OpenRequests { get; } = new();

    public List<SaveFileDialogOptions?> SaveRequests { get; } = new();

    public Task<string?> OpenFileAsync(OpenFileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        OpenRequests.Add(options);
        return Task.FromResult(OpenResults.Count > 0 ? OpenResults.Dequeue() : null);
    }

    public Task<string?> SaveFileAsync(SaveFileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        SaveRequests.Add(options);
        return Task.FromResult(SaveResults.Count > 0 ? SaveResults.Dequeue() : null);
    }
}

public sealed class FakeClipboardService : IClipboardService
{
    public string? LastText { get; private set; }

    public bool Fail { get; set; }

    public Task SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        if (Fail) throw new InvalidOperationException("clipboard unavailable");
        LastText = text;
        return Task.CompletedTask;
    }
}

public sealed class TestHarness : IAsyncDisposable
{
    private TestHarness(string root, string databasePath, ITinyPostCore core)
    {
        Root = root;
        DatabasePath = databasePath;
        Core = core;
        Vm = new MainViewModel(core, FileDialog, Clipboard);
    }

    public string Root { get; }

    public string DatabasePath { get; }

    public FakeFileDialogService FileDialog { get; } = new();

    public FakeClipboardService Clipboard { get; } = new();

    public ITinyPostCore Core { get; }

    public MainViewModel Vm { get; }

    public static async Task<TestHarness> CreateAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "tinypost-client-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var databasePath = Path.Combine(root, "tinypost.db");
        var core = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = databasePath });
        var harness = new TestHarness(root, databasePath, core);
        await harness.Vm.InitializeAsync();
        if (!harness.Vm.IsInitialized)
        {
            throw new InvalidOperationException("初始化失败：" + harness.Vm.StartupError);
        }
        return harness;
    }

    public async Task<long> CreateCollectionAsync(string name)
    {
        Vm.CreateCollectionCommand.Execute(null);
        await WaitUntilAsync(() => Vm.Modal == ActiveModal.Prompt, "新建集合输入框未打开");
        Vm.Prompt.InputValue = name;
        Vm.Prompt.ConfirmCommand.Execute(null);
        await WaitUntilAsync(() => Vm.Collections.Any(c => c.Name == name), $"集合「{name}」未创建");
        await WaitForIdleAsync();
        return Vm.Collections.First(c => c.Name == name).Id;
    }

    public async Task<SavedRequest> SaveNewRequestAsync(
        string name,
        string url,
        HttpMethod method = HttpMethod.GET,
        Action<RequestEditorViewModel>? configure = null,
        int collectionIndex = 0)
    {
        Vm.Editor.ResetToInitialDraft();
        Vm.Editor.Method = method;
        Vm.Editor.Url = url;
        configure?.Invoke(Vm.Editor);
        Vm.SaveAsCommand.Execute(null);
        await WaitUntilAsync(() => Vm.Modal == ActiveModal.Prompt, "另存为弹窗未打开");
        Vm.Prompt.InputValue = name;
        Vm.Prompt.SelectedChoiceIndex = collectionIndex;
        Vm.Prompt.ConfirmCommand.Execute(null);
        await WaitUntilAsync(
            () => Vm.Collections.SelectMany(c => c.Requests).Any(r => r.Name == name) && Vm.Editor.BoundName == name,
            $"请求「{name}」未保存");
        await WaitForIdleAsync();
        var list = await Core.Collections.ListRequestsAsync(null);
        return list.First(r => r.Name == name);
    }

    public async Task WaitForIdleAsync()
    {
        await WaitUntilAsync(
            () => !Vm.IsMutating && !Vm.IsExecuting && !Vm.IsRestoring && Vm.Modal == ActiveModal.None,
            "ViewModel 未回到空闲态");
    }

    public async Task<AppSettings> WaitForSettingsAsync(Func<AppSettings, bool> predicate, string because)
    {
        AppSettings? result = null;
        await WaitUntilAsync(async () =>
        {
            result = await Core.Settings.GetAsync();
            return predicate(result);
        }, because);
        return result!;
    }

    public static async Task WaitUntilAsync(Func<bool> condition, string because, int timeoutMs = 6000)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.ElapsedMilliseconds > timeoutMs)
            {
                throw new XunitException("等待超时：" + because);
            }
            await Task.Delay(15);
        }
    }

    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string because, int timeoutMs = 6000)
    {
        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            if (await condition()) return;
            if (stopwatch.ElapsedMilliseconds > timeoutMs)
            {
                throw new XunitException("等待超时：" + because);
            }
            await Task.Delay(20);
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await Core.DisposeAsync();
        }
        catch
        {
            // 忽略释放异常
        }
        try
        {
            Directory.Delete(Root, true);
        }
        catch
        {
            // 忽略清理异常
        }
    }
}

public sealed class LocalHttpServer : IAsyncDisposable
{
    private readonly HttpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;
    private int _requestCount;

    public LocalHttpServer(Func<HttpListenerContext, int, Task>? handler = null)
    {
        Handler = handler ?? DefaultHandler;
        Port = GetFreePort();
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Start();
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public int Port { get; }

    public string BaseUrl => $"http://127.0.0.1:{Port}";

    public Func<HttpListenerContext, int, Task> Handler { get; set; }

    public int RequestCount => _requestCount;

    public static Task DefaultHandler(HttpListenerContext context, int index)
    {
        context.Response.StatusCode = 200;
        Write(context, "{\"data\":{\"token\":\"tkn-1\",\"name\":\"tiny\"}}");
        return Task.CompletedTask;
    }

    public static void Write(HttpListenerContext context, string text, string contentType = "application/json", int status = 200, params (string Name, string Value)[] headers)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = contentType;
        foreach (var (name, value) in headers)
        {
            context.Response.Headers[name] = value;
        }
        var bytes = Encoding.UTF8.GetBytes(text);
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
        context.Response.Close();
    }

    public static void WriteBytes(HttpListenerContext context, byte[] bytes, string contentType, int status = 200)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = contentType;
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
        context.Response.Close();
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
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
            var index = Interlocked.Increment(ref _requestCount);
            _ = Task.Run(async () =>
            {
                try
                {
                    await Handler(context, index);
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
            });
        }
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
            await _acceptLoop;
        }
        catch
        {
            // 忽略
        }
        _cts.Dispose();
    }
}
