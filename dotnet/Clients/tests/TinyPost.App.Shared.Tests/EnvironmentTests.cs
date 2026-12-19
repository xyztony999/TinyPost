using TinyPost.App.Shared.ViewModels;
using Xunit;

namespace TinyPost.App.Shared.Tests;

public sealed class EnvironmentTests
{
    [Fact]
    public async Task EnvironmentEditor_CreateSaveExportSwitchDeleteAndLastGuard()
    {
        await using var h = await TestHarness.CreateAsync();

        // A-34 新建环境草稿
        h.Vm.NewEnvironmentCommand.Execute(null);
        Assert.Equal(ActiveModal.EnvEditor, h.Vm.Modal);
        var editor = h.Vm.EnvEditor;
        Assert.True(editor.IsNew);
        Assert.Equal("新建环境", editor.Title);
        Assert.Equal("新环境", editor.Name);
        Assert.Contains(editor.Variables, v => v.Key == "baseUrl" && v.Value == "http://127.0.0.1:8080");
        Assert.Contains(editor.Variables, v => v.Key == "token" && v.Value == "");
        Assert.Single(editor.Cookies);
        Assert.True(editor.CookiesEnabled);
        Assert.Equal("", editor.CertPath);

        // A-38 变量编辑（末行自动补空行）
        editor.Name = "预发";
        var newVariable = editor.Variables[^1];
        Assert.True(newVariable.IsEmpty);
        newVariable.Key = "host";
        newVariable.Value = "pre.example.test";
        Assert.Contains(editor.Variables, v => v.Key == "host" && v.Value == "pre.example.test");
        Assert.True(editor.Variables[^1].IsEmpty);
        Assert.Equal(4, editor.Variables.Count);

        // A-39 Cookie 罐开关
        editor.CookiesEnabled = false;

        // A-40 选择证书 / 私钥 / CA 与内存口令
        editor.Passphrase = "secret";
        h.FileDialog.OpenResults.Enqueue(Path.Combine(h.Root, "cert.pem"));
        editor.PickCertCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => editor.CertPath.EndsWith("cert.pem"), "未选择证书");
        Assert.Contains(h.FileDialog.OpenRequests[^1]!.Filters!, f => f.Name == "证书" && f.Extensions.Contains("pem"));

        h.FileDialog.OpenResults.Enqueue(Path.Combine(h.Root, "key.pem"));
        editor.PickKeyCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => editor.KeyPath.EndsWith("key.pem"), "未选择私钥");
        Assert.Contains(h.FileDialog.OpenRequests[^1]!.Filters!, f => f.Name == "私钥" && f.Extensions.Contains("key"));

        h.FileDialog.OpenResults.Enqueue(Path.Combine(h.Root, "ca.crt"));
        editor.PickCaCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => editor.CaPath.EndsWith("ca.crt"), "未选择 CA");
        Assert.Contains(h.FileDialog.OpenRequests[^1]!.Filters!, f => f.Name == "证书");

        // A-35 保存环境（激活）
        editor.SaveCommand.Execute(null);
        await TestHarness.WaitUntilAsync(
            () => h.Vm.Modal == ActiveModal.None && h.Vm.Environments.Any(e => e.Name == "预发"),
            "环境未保存");
        await h.WaitForIdleAsync();
        Assert.Equal("环境已保存", h.Vm.ToastMessage);
        var environments = await h.Core.Environments.ListAsync();
        var pre = environments.First(e => e.Name == "预发");
        Assert.True(pre.IsActive);
        Assert.Contains(pre.Variables, v => v.Key == "host" && v.Value == "pre.example.test");
        Assert.False(pre.Cookies.Enabled);
        Assert.EndsWith("cert.pem", pre.Tls.CertPath);
        Assert.EndsWith("key.pem", pre.Tls.KeyPath);
        Assert.EndsWith("ca.crt", pre.Tls.CaPath);
        Assert.Equal("secret", h.Vm.GetSessionPassphrase(pre.Id));
        Assert.Equal("未激活", h.Vm.Environments.First(e => e.Name == "本地").StatusLabel);
        Assert.Contains("证书已选", h.Vm.ActiveTlsSummary);

        // A-37 环境切换
        var localIndex = h.Vm.Environments.ToList().FindIndex(e => e.Name == "本地");
        h.Vm.SelectedEnvironmentIndex = localIndex;
        await TestHarness.WaitUntilAsync(
            async () => (await h.Core.Environments.GetActiveAsync())?.Name == "本地",
            "环境未切换到本地");
        await TestHarness.WaitUntilAsync(() => h.Vm.Environments.First(e => e.IsActive).Name == "本地", "视图激活状态未刷新");

        var preIndex = h.Vm.Environments.ToList().FindIndex(e => e.Name == "预发");
        h.Vm.SelectedEnvironmentIndex = preIndex;
        await TestHarness.WaitUntilAsync(
            async () => (await h.Core.Environments.GetActiveAsync())?.Name == "预发",
            "环境未切换到预发");
        await TestHarness.WaitUntilAsync(() => h.Vm.Environments.First(e => e.IsActive).Name == "预发", "视图激活状态未刷新");

        // A-34 编辑当前环境 + A-41 导出环境（口令不落库/不导出）
        h.Vm.EditActiveEnvironmentCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.EnvEditor, "编辑环境弹窗未打开");
        Assert.False(editor.IsNew);
        Assert.Equal("编辑环境", editor.Title);
        Assert.Equal("secret", editor.Passphrase);

        var exportPath = Path.Combine(h.Root, "pre-env.json");
        h.FileDialog.SaveResults.Enqueue(exportPath);
        editor.ExportCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => File.Exists(exportPath), "导出环境文件未生成");
        await TestHarness.WaitUntilAsync(() => editor.InfoText == "环境已导出", "环境导出提示未显示");
        var exported = await File.ReadAllTextAsync(exportPath);
        Assert.Contains("\"kind\": \"tinypost.environment\"", exported);
        Assert.Contains("预发", exported);
        Assert.Contains("host", exported);
        Assert.DoesNotContain("secret", exported);
        Assert.Equal("环境已导出", h.Vm.ToastMessage);
        Assert.EndsWith("预发.json", h.FileDialog.SaveRequests[^1]?.SuggestedFileName);

        h.FileDialog.SaveResults.Enqueue(null);
        editor.ExportCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => editor.InfoText == "已取消导出", "取消导出提示未显示");
        editor.CloseCommand.Execute(null);
        await h.WaitForIdleAsync();

        // A-36 删除环境
        h.Vm.EditActiveEnvironmentCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.EnvEditor, "环境弹窗未打开");
        editor.DeleteCommand.Execute(null);
        await TestHarness.WaitUntilAsync(
            () => h.Vm.Modal == ActiveModal.None && h.Vm.Environments.All(e => e.Name != "预发"),
            "环境未删除");
        await h.WaitForIdleAsync();
        Assert.Equal("环境已删除", h.Vm.ToastMessage);
        Assert.Null(h.Vm.GetSessionPassphrase(pre.Id));
        var remaining = await h.Core.Environments.ListAsync();
        Assert.Single(remaining);
        Assert.True(remaining[0].IsActive);

        // A-36 最后环境守卫（无双确认，由 Core 守卫拦截）
        h.Vm.EditActiveEnvironmentCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.EnvEditor, "环境弹窗未打开");
        editor.DeleteCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => editor.HasError, "最后环境守卫未提示");
        Assert.Equal("至少保留一个环境", editor.ErrorText);
        Assert.Equal(ActiveModal.EnvEditor, h.Vm.Modal);
        editor.CloseCommand.Execute(null);
        await h.WaitForIdleAsync();
    }

    [Fact]
    public async Task EnvironmentEditor_RequiredAndDuplicateNameShowInlineError()
    {
        await using var h = await TestHarness.CreateAsync();

        h.Vm.NewEnvironmentCommand.Execute(null);
        h.Vm.EnvEditor.Name = "   ";
        h.Vm.EnvEditor.SaveCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.EnvEditor.HasError, "空名称错误未显示");
        Assert.Equal("请填写环境名称", h.Vm.EnvEditor.ErrorText);
        Assert.Equal(ActiveModal.EnvEditor, h.Vm.Modal);

        h.Vm.EnvEditor.Name = "重名";
        h.Vm.EnvEditor.SaveCommand.Execute(null);
        await TestHarness.WaitUntilAsync(
            () => h.Vm.Modal == ActiveModal.None && h.Vm.Environments.Any(e => e.Name == "重名"),
            "环境未保存");
        await h.WaitForIdleAsync();

        h.Vm.NewEnvironmentCommand.Execute(null);
        h.Vm.EnvEditor.Name = "重名";
        h.Vm.EnvEditor.SaveCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.EnvEditor.HasError, "重名错误未显示");
        Assert.Contains("环境名称已存在", h.Vm.EnvEditor.ErrorText);
        Assert.Equal(ActiveModal.EnvEditor, h.Vm.Modal);
        Assert.Equal("重名", h.Vm.EnvEditor.Name);
        h.Vm.EnvEditor.CloseCommand.Execute(null);
        await h.WaitForIdleAsync();
    }
}
