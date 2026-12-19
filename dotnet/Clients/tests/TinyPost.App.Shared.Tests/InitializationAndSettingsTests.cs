using TinyPost.App.Shared.ViewModels;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.App.Shared.Tests;

public sealed class InitializationAndSettingsTests
{
    [Fact]
    public async Task Initialize_LoadsDefaultEnvironmentEditorDraftAndEmptyStates()
    {
        await using var h = await TestHarness.CreateAsync();

        Assert.True(h.Vm.IsInitialized);
        Assert.False(h.Vm.IsStartupErrorVisible);
        Assert.Single(h.Vm.Environments);
        Assert.Equal("本地", h.Vm.Environments[0].Name);
        Assert.True(h.Vm.Environments[0].IsActive);
        Assert.Equal(0, h.Vm.SelectedEnvironmentIndex);

        var env = await h.Core.Environments.GetActiveAsync();
        Assert.NotNull(env);
        Assert.Contains(env!.Variables, v => v.Key == "baseUrl" && v.Value == "http://127.0.0.1:8080");
        Assert.Contains(env.Variables, v => v.Key == "token" && v.Value == "");

        Assert.Equal(HttpMethod.GET, h.Vm.Editor.Method);
        Assert.Equal("{{baseUrl}}/api/health", h.Vm.Editor.Url);
        Assert.Equal("Accept", h.Vm.Editor.HeaderRows[0].Key);
        Assert.Equal("application/json", h.Vm.Editor.HeaderRows[0].Value);
        Assert.True(h.Vm.Editor.HeaderRows[^1].IsEmpty);
        Assert.Equal(0, h.Vm.Editor.QueryRows.Count(r => !r.IsEmpty));
        Assert.Single(h.Vm.Editor.ExtractorRows); // 唯一空行
        Assert.True(h.Vm.Response.ShowEmptyState);
        Assert.False(h.Vm.Response.HasResponse);
        Assert.True(h.Vm.CanSend);
        Assert.True(h.Vm.CanMutate);
        Assert.True(h.Vm.ShowCollectionsEmpty);
        Assert.True(h.Vm.ShowHistoryEmpty);
        Assert.Equal("环境 TLS：未配置 · 超时 60 秒 · 跟随重定向 开 · 允许不安全证书 关", h.Vm.ActiveTlsSummary);
    }

    [Fact]
    public async Task Settings_TimeoutClampFollowRedirectsAndInsecureWarningPersist()
    {
        await using var h = await TestHarness.CreateAsync();

        h.Vm.UpdateTimeoutSecondsFromUi(30);
        await h.WaitForSettingsAsync(s => s.TimeoutMs == 30000, "超时保存为 30 秒");
        await TestHarness.WaitUntilAsync(() => h.Vm.TimeoutSeconds == 30, "超时显示同步");
        await Task.Delay(30);

        h.Vm.UpdateTimeoutSecondsFromUi(500);
        await h.WaitForSettingsAsync(s => s.TimeoutMs == 300000, "超时钳制到 300 秒");
        await TestHarness.WaitUntilAsync(() => h.Vm.TimeoutSeconds == 300, "超时显示钳制");
        await Task.Delay(30);

        h.Vm.FollowRedirects = false;
        await h.WaitForSettingsAsync(s => !s.FollowRedirects && s.TimeoutMs == 300000, "跟随重定向关闭并持久化");
        await TestHarness.WaitUntilAsync(() => !h.Vm.FollowRedirects, "跟随重定向显示同步");
        await Task.Delay(30);

        h.Vm.Insecure = true;
        await h.WaitForSettingsAsync(s => s.Insecure && !s.FollowRedirects, "允许不安全证书开启并持久化");
        await TestHarness.WaitUntilAsync(() => h.Vm.Insecure && h.Vm.IsInsecureWarningVisible, "不安全证书警示条显示");
        Assert.Equal("已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境", h.Vm.InsecureWarningText);
        Assert.Contains("允许不安全证书 开", h.Vm.ActiveTlsSummary);
    }

    [Fact]
    public async Task Initialize_FailureShowsStartupErrorAndDoesNotBlockRetryCommand()
    {
        var root = Path.Combine(Path.GetTempPath(), "tinypost-client-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            // 指向目录本身，SQLite 无法作为数据库文件打开
            var core = TinyPost.Core.TinyPostCoreFactory.Create(new TinyPost.Core.TinyPostCoreOptions { DatabasePath = root });
            var vm = new MainViewModel(core, new FakeFileDialogService(), new FakeClipboardService());
            await vm.InitializeAsync();
            Assert.False(vm.IsInitialized);
            Assert.True(vm.IsStartupErrorVisible);
            Assert.False(string.IsNullOrWhiteSpace(vm.StartupError));
            Assert.True(vm.RetryInitializeCommand.CanExecute(null));
            await core.DisposeAsync();
        }
        finally
        {
            try
            {
                Directory.Delete(root, true);
            }
            catch
            {
                // 忽略
            }
        }
    }
}
