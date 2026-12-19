using System.Text.RegularExpressions;
using TinyPost.App.Shared.ViewModels;
using Xunit;

namespace TinyPost.App.Shared.Tests;

public sealed class ImportExportTests
{
    private const string BackupConfirmMessage =
        "将导入备份中的集合和环境，不会删除现有数据。完整数据库请用「恢复」。继续？";

    private const string RestoreConfirmMessage =
        "恢复将用备份覆盖当前全部本地数据（集合、环境、历史、设置），且不能撤销。确定继续？";

    [Fact]
    public async Task ExportImportCollection_PortableBackupBackupAndRestore()
    {
        await using var h = await TestHarness.CreateAsync();
        await h.CreateCollectionAsync("导出集");
        await h.SaveNewRequestAsync("请求A", "http://example.test/a", configure: editor =>
        {
            editor.ExtractorRows[0].Path = "$.data.token";
            editor.ExtractorRows[0].Variable = "token";
        });

        // A-07 导出集合（先取消，再保存）
        var collectionNode = h.Vm.Collections.First(c => c.Name == "导出集");
        h.FileDialog.SaveResults.Enqueue(null);
        collectionNode.ExportCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已取消导出", "取消导出提示");
        await h.WaitForIdleAsync();

        var collectionPath = Path.Combine(h.Root, "collection.json");
        h.FileDialog.SaveResults.Enqueue(collectionPath);
        collectionNode.ExportCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => File.Exists(collectionPath), "集合导出文件未生成");
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "集合已导出", "集合导出提示");
        await h.WaitForIdleAsync();
        var collectionJson = await File.ReadAllTextAsync(collectionPath);
        Assert.Contains("\"kind\": \"tinypost.collection\"", collectionJson);
        Assert.Contains("\"name\": \"导出集\"", collectionJson);
        Assert.Contains("请求A", collectionJson);
        Assert.Equal("导出集.json", h.FileDialog.SaveRequests[^1]?.SuggestedFileName);
        Assert.Contains(h.FileDialog.SaveRequests[^1]!.Filters!, f => f.Extensions.Contains("json"));

        // 删除集合并重新导入（A-45）
        collectionNode = h.Vm.Collections.First(c => c.Name == "导出集");
        collectionNode.DeleteCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "删除确认未打开");
        h.Vm.Confirm.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.Count == 0, "集合未删除");
        await h.WaitForIdleAsync();

        h.FileDialog.OpenResults.Enqueue(collectionPath);
        h.Vm.ImportFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.Any(c => c.Name == "导出集"), "集合未导入");
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已导入 1 个请求", "导入集合提示");
        await h.WaitForIdleAsync();
        Assert.Contains(h.Vm.Collections.First(c => c.Name == "导出集").Requests, r => r.Name == "请求A");
        Assert.Equal("JSON 文件", h.FileDialog.OpenRequests[^1]?.Filters?[0].Name);

        // 解析错误：非法 JSON 不写库
        var invalidPath = Path.Combine(h.Root, "invalid.json");
        await File.WriteAllTextAsync(invalidPath, "not json");
        h.FileDialog.OpenResults.Enqueue(invalidPath);
        h.Vm.ImportFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "不是有效的 JSON 文件", "非法 JSON 提示");
        await h.WaitForIdleAsync();

        // A-45 便携备份 JSON 合并（必须二次确认，主按钮语义）
        var backupJsonPath = Path.Combine(h.Root, "portable-backup.json");
        var backupJson = """
        {
          "version": 1,
          "kind": "tinypost.backup",
          "collections": [
            {
              "name": "备份集",
              "requests": [
                {
                  "name": "备份请求",
                  "method": "GET",
                  "url": "http://example.test/b",
                  "headers": [],
                  "body": "",
                  "auth": { "type": "none" },
                  "query": [],
                  "bodyMode": "raw",
                  "formFields": [],
                  "urlencodedFields": [],
                  "extractors": [],
                  "runEnabled": true
                }
              ]
            }
          ],
          "environments": [
            {
              "name": "备份环境",
              "variables": [ { "key": "k", "value": "v" } ],
              "isActive": true,
              "tls": { "certPath": "", "keyPath": "", "caPath": "" },
              "cookies": { "enabled": true, "items": [] }
            }
          ],
          "settings": { "timeoutMs": 45000, "insecure": true, "followRedirects": false }
        }
        """;
        await File.WriteAllTextAsync(backupJsonPath, backupJson);

        h.FileDialog.OpenResults.Enqueue(backupJsonPath);
        h.Vm.ImportFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "备份合并确认未打开");
        Assert.Equal(BackupConfirmMessage, h.Vm.Confirm.Message);
        Assert.Equal("继续", h.Vm.Confirm.ConfirmLabel);
        Assert.False(h.Vm.Confirm.IsDanger);
        h.Vm.Confirm.CancelCommand.Execute(null);
        await h.WaitForIdleAsync();
        Assert.DoesNotContain(h.Vm.Collections, c => c.Name == "备份集");

        h.FileDialog.OpenResults.Enqueue(backupJsonPath);
        h.Vm.ImportFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "备份合并确认未打开");
        h.Vm.Confirm.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(
            () => h.Vm.Collections.Any(c => c.Name == "备份集") && h.Vm.Environments.Any(e => e.Name == "备份环境"),
            "备份内容未导入");
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已导入备份中的集合和环境", "备份合并提示");
        await h.WaitForIdleAsync();
        Assert.Equal(45, h.Vm.TimeoutSeconds);
        Assert.True(h.Vm.Insecure);
        Assert.False(h.Vm.FollowRedirects);
        var settings = await h.Core.Settings.GetAsync();
        Assert.Equal(45000, settings.TimeoutMs);
        Assert.True(settings.Insecure);
        Assert.False(settings.FollowRedirects);
        Assert.Contains(h.Vm.Environments, e => e.Name == "备份环境" && e.IsActive);
        Assert.Contains(h.Vm.Collections.First(c => c.Name == "备份集").Requests, r => r.Name == "备份请求");

        // A-46 备份数据库（取消与保存）
        h.FileDialog.SaveResults.Enqueue(null);
        h.Vm.BackupCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已取消备份", "取消备份提示");
        await h.WaitForIdleAsync();

        var backupDbPath = Path.Combine(h.Root, "backup.db");
        h.FileDialog.SaveResults.Enqueue(backupDbPath);
        h.Vm.BackupCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => File.Exists(backupDbPath), "数据库备份文件未生成");
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已备份全部数据", "备份提示");
        await h.WaitForIdleAsync();
        var backupOption = h.FileDialog.SaveRequests[^1]!;
        Assert.Matches(new Regex(@"^tinypost-backup-\d{4}-\d{2}-\d{2}-\d{2}-\d{2}-\d{2}\.db$"), backupOption.SuggestedFileName ?? "");
        Assert.Equal("TinyPost Backup", backupOption.Filters?[0].Name);

        // 备份后新增数据，再验证恢复
        await h.CreateCollectionAsync("备份后新增");
        Assert.Contains(h.Vm.Collections, c => c.Name == "备份后新增");

        // A-47 恢复（确认取消不调用 Core；文件对话框取消提示；确认恢复后全量重载）
        var openCountBefore = h.FileDialog.OpenRequests.Count;
        h.Vm.RestoreCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "恢复确认未打开");
        Assert.Equal(RestoreConfirmMessage, h.Vm.Confirm.Message);
        Assert.Equal("恢复", h.Vm.Confirm.ConfirmLabel);
        Assert.True(h.Vm.Confirm.IsDanger);
        h.Vm.Confirm.CancelCommand.Execute(null);
        await h.WaitForIdleAsync();
        Assert.Equal(openCountBefore, h.FileDialog.OpenRequests.Count);

        h.FileDialog.OpenResults.Enqueue(null);
        h.Vm.RestoreCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "恢复确认未打开");
        h.Vm.Confirm.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已取消恢复", "取消恢复提示");
        await h.WaitForIdleAsync();
        Assert.Contains(h.Vm.Collections, c => c.Name == "备份后新增");

        h.FileDialog.OpenResults.Enqueue(backupDbPath);
        h.Vm.RestoreCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "恢复确认未打开");
        h.Vm.Confirm.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已从备份恢复", "恢复提示", 10000);
        await h.WaitForIdleAsync();
        Assert.DoesNotContain(h.Vm.Collections, c => c.Name == "备份后新增");
        Assert.Contains(h.Vm.Collections, c => c.Name == "备份集");
        Assert.Contains(h.Vm.Environments, e => e.Name == "备份环境" && e.IsActive);
        Assert.Equal(45, h.Vm.TimeoutSeconds);
        Assert.Equal("{{baseUrl}}/api/health", h.Vm.Editor.Url);
        Assert.False(h.Vm.Editor.IsBound);
        Assert.True(h.Vm.Response.ShowEmptyState);
        Assert.False(h.Vm.RunPanel.IsVisible);
    }

    [Fact]
    public async Task Import_PostmanEnvironmentAndInvalidCurlFlowMessages()
    {
        await using var h = await TestHarness.CreateAsync();
        var envPath = Path.Combine(h.Root, "postman-env.json");
        await File.WriteAllTextAsync(envPath, """
        {
          "id": "abc",
          "name": "Postman 测试环境",
          "values": [
            { "key": "host", "value": "pm.example.test", "enabled": true },
            { "key": "disabledKey", "value": "x", "enabled": false }
          ]
        }
        """);
        h.FileDialog.OpenResults.Enqueue(envPath);
        h.Vm.ImportFileCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Environments.Any(e => e.Name == "Postman 测试环境"), "Postman Environment 未导入");
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已导入环境「Postman 测试环境」", "环境导入提示");
        await h.WaitForIdleAsync();
        var environments = await h.Core.Environments.ListAsync();
        var imported = environments.First(e => e.Name == "Postman 测试环境");
        Assert.Contains(imported.Variables, v => v.Key == "host" && v.Value == "pm.example.test");
        Assert.DoesNotContain(imported.Variables, v => v.Key == "disabledKey");
        Assert.False(imported.IsActive);
    }
}
