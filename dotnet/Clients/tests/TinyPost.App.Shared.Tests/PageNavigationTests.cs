using TinyPost.App.Shared.ViewModels;
using Xunit;

namespace TinyPost.App.Shared.Tests;

public sealed class PageNavigationTests
{
    [Fact]
    public async Task Pages_NavigateSettingsAboutAndEscapeBackToWorkspace()
    {
        await using var h = await TestHarness.CreateAsync();

        Assert.Equal(AppPage.Workspace, h.Vm.CurrentPage);
        Assert.True(h.Vm.IsWorkspacePage);
        Assert.False(h.Vm.IsSettingsPage);
        Assert.False(h.Vm.IsAboutPage);

        h.Vm.OpenSettingsCommand.Execute(null);
        Assert.Equal(AppPage.Settings, h.Vm.CurrentPage);
        Assert.True(h.Vm.IsSettingsPage);
        Assert.False(h.Vm.IsWorkspacePage);

        h.Vm.BackToWorkspaceCommand.Execute(null);
        Assert.Equal(AppPage.Workspace, h.Vm.CurrentPage);

        h.Vm.OpenAboutCommand.Execute(null);
        Assert.Equal(AppPage.About, h.Vm.CurrentPage);
        Assert.True(h.Vm.IsAboutPage);

        h.Vm.HandleEscape();
        Assert.Equal(AppPage.Workspace, h.Vm.CurrentPage);
    }

    [Fact]
    public async Task Pages_VersionDataPathTimeoutStepAndCopyLink()
    {
        await using var h = await TestHarness.CreateAsync();

        Assert.False(string.IsNullOrWhiteSpace(h.Vm.AppVersion));
        Assert.Equal($"版本 {h.Vm.AppVersion}", h.Vm.AppVersionDisplay);
        Assert.Equal("https://github.com/xyztony999/TinyPost", h.Vm.RepositoryUrl);
        Assert.EndsWith("tinypost.db", h.Vm.DatabasePathDisplay);

        h.Vm.IncreaseTimeoutCommand.Execute(null);
        await h.WaitForSettingsAsync(s => s.TimeoutMs == 61000, "步进超时 +1 秒");
        await TestHarness.WaitUntilAsync(() => h.Vm.TimeoutSeconds == 61, "超时显示 61");

        h.Vm.DecreaseTimeoutCommand.Execute(null);
        await h.WaitForSettingsAsync(s => s.TimeoutMs == 60000, "步进超时 -1 秒");
        await TestHarness.WaitUntilAsync(() => h.Vm.TimeoutSeconds == 60, "超时显示 60");

        h.Vm.ApplyTimeoutText("45");
        await h.WaitForSettingsAsync(s => s.TimeoutMs == 45000, "输入框设置 45 秒");
        await TestHarness.WaitUntilAsync(() => h.Vm.TimeoutSeconds == 45, "超时显示 45");

        h.Vm.ApplyTimeoutText("999");
        await h.WaitForSettingsAsync(s => s.TimeoutMs == 300000, "输入框超时钳制到 300 秒");
        await TestHarness.WaitUntilAsync(() => h.Vm.TimeoutSeconds == 300, "超时显示 300");

        h.Vm.ApplyTimeoutText("abc");
        Assert.Equal(300, h.Vm.TimeoutSeconds);

        h.Vm.CopyRepositoryUrlCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Clipboard.LastText == h.Vm.RepositoryUrl, "复制项目链接");
    }
}
