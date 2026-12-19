using TinyPost.App.Shared.ViewModels;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.App.Shared.Tests;

public sealed class ExecutionTests
{
    [Fact]
    public async Task Send_RecordsHistoryExtractsAndMergesCookies_BackfillAndClearHistory()
    {
        await using var server = new LocalHttpServer((context, index) =>
        {
            LocalHttpServer.Write(
                context,
                "{\"data\":{\"token\":\"tkn-1\"}}",
                "application/json",
                200,
                ("Set-Cookie", "session=abc; Path=/"));
            return Task.CompletedTask;
        });
        await using var h = await TestHarness.CreateAsync();

        h.Vm.Editor.Url = server.BaseUrl + "/api";
        h.Vm.Editor.ExtractorRows[0].Path = "$.data.token";
        h.Vm.Editor.ExtractorRows[0].Variable = "token";

        await h.Vm.SendAsync();

        Assert.True(h.Vm.Response.HasResponse);
        Assert.Equal(200, h.Vm.Response.Payload!.Status);
        Assert.Equal("200", h.Vm.Response.StatusBadgeText);
        Assert.StartsWith("200", h.Vm.Response.StatusLine);
        Assert.Contains("\"token\"", h.Vm.Response.BodyText);
        Assert.Equal("0/0", h.Vm.Response.SearchMatchText);
        Assert.True(h.Vm.Response.HasExtractionHits);
        Assert.Single(h.Vm.Response.ExtractionHits);
        Assert.Equal("已写入 token = tkn-1", h.Vm.Response.ExtractionHits[0].Text);

        var env = await h.Core.Environments.GetActiveAsync();
        Assert.NotNull(env);
        Assert.Contains(env!.Variables, v => v.Key == "token" && v.Value == "tkn-1");
        Assert.Contains(env.Cookies.Items, c => c.Name == "session" && c.Value == "abc");

        await TestHarness.WaitUntilAsync(() => h.Vm.History.Count == 1, "历史列表未刷新");
        Assert.Equal(server.BaseUrl + "/api", h.Vm.History[0].Url);
        Assert.Equal("200", h.Vm.History[0].StatusText);
        Assert.Equal("成功", h.Vm.History[0].StatusLabel);
        Assert.Equal("GET", h.Vm.History[0].MethodLabel);

        // A-43 回填到编辑器与响应快照
        h.Vm.Editor.Url = "http://draft.invalid/";
        h.Vm.History[0].OpenCommand.Execute(null);
        Assert.Equal(server.BaseUrl + "/api", h.Vm.Editor.Url);
        Assert.False(h.Vm.Editor.IsBound);
        Assert.True(h.Vm.Response.HasResponse);
        Assert.Equal("200", h.Vm.Response.StatusLine);
        Assert.Contains("\"token\"", h.Vm.Response.BodyText);

        // A-24 响应搜索
        h.Vm.Response.SearchQuery = "token";
        Assert.Equal("1/1", h.Vm.Response.SearchMatchText);
        Assert.True(h.Vm.Response.HasSearchMatches);
        Assert.Equal(0, h.Vm.Response.HighlightCurrentIndex);
        Assert.Contains("行", h.Vm.Response.SearchPositionText);
        h.Vm.Response.SearchQuery = "zzz";
        Assert.Equal("0/0", h.Vm.Response.SearchMatchText);
        h.Vm.Response.SearchQuery = "";

        // A-42 历史搜索
        h.Vm.SelectedSidebarTabIndex = 1;
        Assert.Equal("搜索历史", h.Vm.SidebarSearchPlaceholder);
        h.Vm.SidebarSearch = "api";
        Assert.Single(h.Vm.History);
        h.Vm.SidebarSearch = "zzz";
        Assert.Empty(h.Vm.History);
        Assert.True(h.Vm.ShowHistoryNoMatch);
        h.Vm.SidebarSearch = "";
        Assert.Single(h.Vm.History);

        // A-44 清空历史（先取消再确认）
        h.Vm.ClearHistoryCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "清空历史确认未打开");
        Assert.Equal("清空全部历史记录？", h.Vm.Confirm.Message);
        Assert.Equal("清空", h.Vm.Confirm.ConfirmLabel);
        Assert.True(h.Vm.Confirm.IsDanger);
        h.Vm.Confirm.CancelCommand.Execute(null);
        await h.WaitForIdleAsync();
        Assert.Single(h.Vm.History);

        h.Vm.ClearHistoryCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "清空历史确认未打开");
        h.Vm.Confirm.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.History.Count == 0, "历史未清空");
        await h.WaitForIdleAsync();
        Assert.Empty(await h.Core.History.ListAsync(50));
        Assert.True(h.Vm.ShowHistoryEmpty);
    }

    [Fact]
    public async Task Send_EmptyUrlShowsCoreMessageAndWritesNoHistory()
    {
        await using var h = await TestHarness.CreateAsync();
        h.Vm.Editor.Url = "";
        await h.Vm.SendAsync();
        Assert.False(h.Vm.Response.HasResponse);
        Assert.True(h.Vm.Response.HasError);
        Assert.Equal("请填写请求 URL", h.Vm.Response.ErrorText);
        Assert.Empty(await h.Core.History.ListAsync(50));
        Assert.Empty(h.Vm.History);
        Assert.False(h.Vm.IsSending);
        Assert.False(h.Vm.Response.ShowEmptyState);
    }

    [Fact]
    public async Task Send_CancelKeepsPreviousResponseAndDoesNotRefreshHistory()
    {
        await using var server = new LocalHttpServer(async (context, index) =>
        {
            if (index == 1)
            {
                LocalHttpServer.Write(context, "{\"ok\":true}");
                return;
            }
            await Task.Delay(5000);
            LocalHttpServer.Write(context, "{\"late\":true}");
        });
        await using var h = await TestHarness.CreateAsync();

        h.Vm.Editor.Url = server.BaseUrl + "/first";
        await h.Vm.SendAsync();
        Assert.True(h.Vm.Response.HasResponse);
        var firstBody = h.Vm.Response.BodyText;

        h.Vm.Editor.Url = server.BaseUrl + "/second";
        var sendTask = h.Vm.SendAsync();
        await TestHarness.WaitUntilAsync(() => h.Vm.IsSending && server.RequestCount >= 2, "进入发送中");
        Assert.True(h.Vm.ShowCancelButton);
        Assert.False(h.Vm.ShowSendButton);
        h.Vm.CancelSendCommand.Execute(null);
        await sendTask;

        Assert.False(h.Vm.IsSending);
        Assert.True(h.Vm.ShowSendButton);
        Assert.True(h.Vm.Response.HasCancelNotice);
        Assert.Equal("已取消", h.Vm.Response.CancelNotice);
        Assert.True(h.Vm.Response.HasResponse);
        Assert.Equal(firstBody, h.Vm.Response.BodyText);
        Assert.Single(await h.Core.History.ListAsync(50));
        Assert.Single(h.Vm.History);
    }

    [Fact]
    public async Task SaveResponse_TextAndBinaryResponses()
    {
        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        await using var server = new LocalHttpServer((context, index) =>
        {
            if (index == 1)
            {
                LocalHttpServer.Write(context, "{\"hello\":\"world\"}", "application/json");
            }
            else
            {
                LocalHttpServer.WriteBytes(context, pngBytes, "image/png");
            }
            return Task.CompletedTask;
        });
        await using var h = await TestHarness.CreateAsync();

        // 文本响应
        h.Vm.Editor.Url = server.BaseUrl + "/text";
        await h.Vm.SendAsync();
        Assert.True(h.Vm.Response.HasResponse);
        Assert.False(h.Vm.Response.IsBinary);
        Assert.True(h.Vm.Response.CanSearch);
        Assert.Equal("存文件", h.Vm.Response.SaveButtonLabel);
        var textPath = Path.Combine(h.Root, "response.json");
        h.FileDialog.SaveResults.Enqueue(textPath);
        h.Vm.SaveResponseFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => File.Exists(textPath), "文本响应未保存");
        await h.WaitForIdleAsync();
        Assert.Contains("\"hello\"", await File.ReadAllTextAsync(textPath));
        Assert.Equal("已保存到文件", h.Vm.ToastMessage);
        var saveOption = h.FileDialog.SaveRequests[^1];
        Assert.EndsWith(".json", saveOption?.SuggestedFileName);

        // 二进制响应：不进入文本渲染，仅另存（TP-BR-09）
        h.Vm.Editor.Url = server.BaseUrl + "/image";
        await h.Vm.SendAsync();
        Assert.True(h.Vm.Response.HasResponse);
        Assert.True(h.Vm.Response.IsBinary);
        Assert.Equal("", h.Vm.Response.BodyText);
        Assert.Equal("image/png", h.Vm.Response.BinaryMediaType);
        Assert.False(h.Vm.Response.CanSearch);
        Assert.False(h.Vm.Response.CanExtract);
        Assert.Equal("保存原始响应", h.Vm.Response.SaveButtonLabel);
        Assert.NotEqual("—", h.Vm.Response.BinarySizeText);

        var binaryPath = Path.Combine(h.Root, "response.png");
        h.FileDialog.SaveResults.Enqueue(binaryPath);
        h.Vm.SaveResponseFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => File.Exists(binaryPath), "二进制响应未保存");
        await h.WaitForIdleAsync();
        Assert.Equal(pngBytes, await File.ReadAllBytesAsync(binaryPath));
        Assert.Equal("已保存原始响应", h.Vm.ToastMessage);
        Assert.EndsWith(".png", h.FileDialog.SaveRequests[^1]?.SuggestedFileName);

        // 取消保存
        h.FileDialog.SaveResults.Enqueue(null);
        h.Vm.SaveResponseFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已取消保存", "取消保存提示");
        await h.WaitForIdleAsync();
    }

    [Fact]
    public async Task RunCollection_ExecutesStepsShowsExtractionAndStopsOnFailure()
    {
        await using var server = new LocalHttpServer((context, index) =>
        {
            if (index == 1)
            {
                LocalHttpServer.Write(context, "{\"data\":{\"token\":\"run-token\"}}", "application/json");
            }
            else
            {
                LocalHttpServer.Write(context, "{\"error\":\"boom\"}", "application/json", 500);
            }
            return Task.CompletedTask;
        });
        await using var h = await TestHarness.CreateAsync();
        await h.CreateCollectionAsync("回放");
        await h.SaveNewRequestAsync("登录", server.BaseUrl + "/login", configure: editor =>
        {
            editor.ExtractorRows[0].Path = "$.data.token";
            editor.ExtractorRows[0].Variable = "token";
        });
        await h.SaveNewRequestAsync("查询", server.BaseUrl + "/query");

        var node = h.Vm.Collections.First(c => c.Name == "回放");
        node.RunCommand.Execute(null);
        await TestHarness.WaitUntilAsync(
            () => !h.Vm.IsRunRunning && h.Vm.RunPanel.IsVisible && h.Vm.RunPanel.Status == CollectionRunStatus.Stopped,
            "集合运行未停止");
        await h.WaitForIdleAsync();

        Assert.Equal(2, h.Vm.RunPanel.Steps.Count);
        var first = h.Vm.RunPanel.Steps[0];
        Assert.Equal(RunStepStatus.Succeeded, first.StepStatus);
        Assert.Equal(200, first.Status);
        Assert.Equal("成功", first.StepStatusLabel);
        Assert.Single(first.ExtractionHits);
        Assert.Equal("已写入 token = run-token", first.ExtractionHits[0].Text);

        var second = h.Vm.RunPanel.Steps[1];
        Assert.Equal(RunStepStatus.Stopped, second.StepStatus);
        Assert.Equal(500, second.Status);
        Assert.True(second.Stopped);
        Assert.Equal("已停止", second.StepStatusLabel);

        Assert.StartsWith("已停止：查询", h.Vm.RunPanel.Summary);
        Assert.Equal(h.Vm.RunPanel.Summary, h.Vm.ToastMessage);
        Assert.False(h.Vm.RunPanel.IsRunning);
        Assert.True(h.Vm.RunPanel.CanClose);
        Assert.Equal(2, (await h.Core.History.ListAsync(50)).Count);
        Assert.Equal(2, h.Vm.History.Count);

        // A-33 提取结果查看
        first.ToggleExtractCommand.Execute(null);
        Assert.True(first.IsExtractExpanded);
        Assert.Equal("收起提取", first.ExtractToggleLabel);
        Assert.False(first.ShowExtractEmpty);
        second.ToggleExtractCommand.Execute(null);
        Assert.True(second.ShowExtractEmpty);

        h.Vm.CloseRunPanelCommand.Execute(null);
        Assert.False(h.Vm.RunPanel.IsVisible);
    }

    [Fact]
    public async Task RunCollection_AbortReturnsCancelledAndKeepsCompletedSteps()
    {
        await using var server = new LocalHttpServer(async (context, index) =>
        {
            if (index == 1)
            {
                LocalHttpServer.Write(context, "{\"step\":1}");
                return;
            }
            await Task.Delay(5000);
            LocalHttpServer.Write(context, "{\"step\":2}");
        });
        await using var h = await TestHarness.CreateAsync();
        await h.CreateCollectionAsync("中止测试");
        await h.SaveNewRequestAsync("第一步", server.BaseUrl + "/one");
        await h.SaveNewRequestAsync("第二步", server.BaseUrl + "/two");

        var node = h.Vm.Collections.First(c => c.Name == "中止测试");
        node.RunCommand.Execute(null);
        await TestHarness.WaitUntilAsync(
            () => h.Vm.RunPanel.Steps.Any(s => s.StepStatus == RunStepStatus.Succeeded) && server.RequestCount >= 2,
            "第一步完成且第二步在途", 8000);
        Assert.True(h.Vm.AbortRunCommand.CanExecute(null));
        h.Vm.AbortRunCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => !h.Vm.IsRunRunning, "运行未中止", 8000);
        await h.WaitForIdleAsync();

        Assert.Equal(CollectionRunStatus.Cancelled, h.Vm.RunPanel.Status);
        Assert.True(h.Vm.RunPanel.Cancelled);
        Assert.Equal("已取消「中止测试」", h.Vm.RunPanel.Summary);
        Assert.Equal(h.Vm.RunPanel.Summary, h.Vm.ToastMessage);
        Assert.Equal(2, h.Vm.RunPanel.Steps.Count);
        Assert.Equal(RunStepStatus.Succeeded, h.Vm.RunPanel.Steps[0].StepStatus);
        Assert.Equal(RunStepStatus.Cancelled, h.Vm.RunPanel.Steps[1].StepStatus);
        Assert.Single(await h.Core.History.ListAsync(50));
    }

    [Fact]
    public async Task RunCollection_PreconditionErrorsShowCoreMessageAndHidePanel()
    {
        await using var h = await TestHarness.CreateAsync();
        await h.CreateCollectionAsync("空集合");
        var node = h.Vm.Collections.First(c => c.Name == "空集合");
        node.RunCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "集合里没有请求", "空集合运行提示");
        await h.WaitForIdleAsync();
        Assert.False(h.Vm.RunPanel.IsVisible);
        Assert.False(h.Vm.IsRunRunning);
    }

    [Fact]
    public async Task ExtractDialog_ManualExtractSuccessAndRuleError()
    {
        await using var server = new LocalHttpServer((context, index) =>
        {
            LocalHttpServer.Write(context, "{\"data\":{\"token\":\"manual-token\"}}");
            return Task.CompletedTask;
        });
        await using var h = await TestHarness.CreateAsync();
        Assert.False(h.Vm.OpenExtractDialogCommand.CanExecute(null));

        h.Vm.Editor.Url = server.BaseUrl + "/api";
        await h.Vm.SendAsync();
        Assert.True(h.Vm.OpenExtractDialogCommand.CanExecute(null));

        h.Vm.OpenExtractDialogCommand.Execute(null);
        Assert.Equal(ActiveModal.Extract, h.Vm.Modal);
        h.Vm.ExtractDialog.Path = "$.data.token";
        h.Vm.ExtractDialog.Variable = "token";
        h.Vm.ExtractDialog.SubmitCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.None, "提取弹窗未关闭");
        await h.WaitForIdleAsync();

        var env = await h.Core.Environments.GetActiveAsync();
        Assert.Contains(env!.Variables, v => v.Key == "token" && v.Value == "manual-token");
        Assert.Single(h.Vm.Response.ExtractionHits);
        Assert.True(h.Vm.Response.ExtractionHits[0].Ok);
        Assert.Equal("已写入 token = manual-token", h.Vm.Response.ExtractionHits[0].Text);
        Assert.Equal("已写入 token", h.Vm.ToastMessage);

        h.Vm.OpenExtractDialogCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Extract, "提取弹窗未打开");
        h.Vm.ExtractDialog.Path = "$.data.nope";
        h.Vm.ExtractDialog.Variable = "missing";
        h.Vm.ExtractDialog.SubmitCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.None, "提取弹窗未关闭");
        await h.WaitForIdleAsync();
        Assert.Single(h.Vm.Response.ExtractionHits);
        Assert.False(h.Vm.Response.ExtractionHits[0].Ok);
        Assert.Contains("属性不存在", h.Vm.Response.ExtractionHits[0].Text);
        var after = await h.Core.Environments.GetActiveAsync();
        Assert.DoesNotContain(after!.Variables, v => v.Key == "missing");
    }

    [Fact]
    public async Task CurlImport_InvalidStaysOpenThenValidBackfillsAndEnablesInsecure()
    {
        await using var h = await TestHarness.CreateAsync();
        h.Vm.Editor.ExtractorRows[0].Path = "$.keep";
        h.Vm.Editor.ExtractorRows[0].Variable = "keep";
        h.Vm.Editor.RunEnabled = false;

        h.Vm.OpenCurlImportCommand.Execute(null);
        Assert.Equal(ActiveModal.CurlImport, h.Vm.Modal);
        h.Vm.CurlImport.Command = "not a curl command";
        h.Vm.CurlImport.SubmitCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.CurlImport.HasError, "解析错误未显示");
        Assert.Equal("请粘贴 curl 命令", h.Vm.CurlImport.ErrorText);
        Assert.Equal(ActiveModal.CurlImport, h.Vm.Modal);

        h.Vm.CurlImport.Command = "curl -k -X POST 'https://example.test/api?x=1' -H 'X-A: b' -H 'Content-Type: application/json' -d '{\"a\":1}'";
        h.Vm.CurlImport.SubmitCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.None, "导入后弹窗未关闭");
        await h.WaitForIdleAsync();

        Assert.Equal(HttpMethod.POST, h.Vm.Editor.Method);
        Assert.Equal("https://example.test/api?x=1", h.Vm.Editor.Url);
        Assert.Equal("{\"a\":1}", h.Vm.Editor.Body);
        Assert.Contains(h.Vm.Editor.HeaderRows, row => row.Key == "X-A" && row.Value == "b");
        Assert.Equal("已导入 cURL，并允许不安全证书", h.Vm.ToastMessage);
        Assert.True(h.Vm.Insecure);
        Assert.True(h.Vm.IsInsecureWarningVisible);
        Assert.Single(h.Vm.Editor.ExtractorRows, row => !row.IsEmpty && row.Path == "$.keep");
        Assert.False(h.Vm.Editor.RunEnabled);
        var settings = await h.Core.Settings.GetAsync();
        Assert.True(settings.Insecure);
        Assert.Equal(RequestEditorViewModel.BodyTab, h.Vm.Editor.SelectedTabIndex);
    }

    [Fact]
    public async Task CopyCurl_UsesActiveEnvironmentVariablesAndReportsClipboardFailure()
    {
        await using var h = await TestHarness.CreateAsync();
        var env = (await h.Core.Environments.GetActiveAsync())!;
        await h.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Id = env.Id,
            Name = env.Name,
            Variables = new[]
            {
                new VariableItem("baseUrl", "http://127.0.0.1:8080"),
                new VariableItem("token", "t1"),
            },
            Tls = env.Tls,
            Cookies = env.Cookies,
            MakeActive = true,
        });

        h.Vm.Editor.Method = HttpMethod.POST;
        h.Vm.Editor.Url = "{{baseUrl}}/api/echo";
        h.Vm.Editor.AuthType = AuthType.Bearer;
        h.Vm.Editor.BearerToken = "{{token}}";
        h.Vm.Editor.Body = "{\"t\":\"{{token}}\"}";

        h.Vm.CopyCurlCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Clipboard.LastText is not null, "未写入剪贴板");
        await h.WaitForIdleAsync();
        var curl = h.Clipboard.LastText!;
        Assert.Contains("curl -X POST", curl);
        Assert.Contains("http://127.0.0.1:8080/api/echo", curl);
        Assert.Contains("Authorization: Bearer t1", curl);
        Assert.Contains("{\"t\":\"t1\"}", curl);
        Assert.Equal("已复制 cURL", h.Vm.ToastMessage);

        h.Clipboard.Fail = true;
        h.Vm.CopyCurlCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "复制失败", "剪贴板失败提示");
        await h.WaitForIdleAsync();
    }
}
