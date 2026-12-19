using TinyPost.App.Shared.ViewModels;
using Xunit;

namespace TinyPost.App.Shared.Tests;

public sealed class CollectionRequestTests
{
    [Fact]
    public async Task Collections_CreateRenameDeleteWithConfirmation()
    {
        await using var h = await TestHarness.CreateAsync();

        h.Vm.CreateCollectionCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Prompt, "新建集合输入框未打开");
        Assert.Equal("新建集合", h.Vm.Prompt.Title);
        h.Vm.Prompt.InputValue = "登录链";
        h.Vm.Prompt.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.Any(c => c.Name == "登录链"), "集合未创建");
        await h.WaitForIdleAsync();
        Assert.Equal("集合已创建", h.Vm.ToastMessage);
        var node = h.Vm.Collections.First(c => c.Name == "登录链");
        Assert.True(node.IsExpanded);

        node.RenameCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Prompt, "重命名输入框未打开");
        Assert.Equal("登录链", h.Vm.Prompt.InputValue);
        h.Vm.Prompt.InputValue = "认证链";
        h.Vm.Prompt.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.Any(c => c.Name == "认证链"), "集合未重命名");
        await h.WaitForIdleAsync();
        Assert.Equal("集合已重命名", h.Vm.ToastMessage);

        node = h.Vm.Collections.First();
        node.DeleteCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "删除确认未打开");
        Assert.Equal("删除该集合及其全部请求？", h.Vm.Confirm.Message);
        Assert.Equal("删除", h.Vm.Confirm.ConfirmLabel);
        Assert.Equal("取消", h.Vm.Confirm.CancelLabel);
        Assert.True(h.Vm.Confirm.IsDanger);
        h.Vm.Confirm.CancelCommand.Execute(null);
        await h.WaitForIdleAsync();
        Assert.Single(h.Vm.Collections);

        node = h.Vm.Collections.First();
        node.DeleteCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "删除确认未打开");
        h.Vm.Confirm.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.Count == 0, "集合未删除");
        await h.WaitForIdleAsync();
        Assert.Equal("集合已删除", h.Vm.ToastMessage);
        Assert.True(h.Vm.ShowCollectionsEmpty);
    }

    [Fact]
    public async Task Requests_SaveOverwriteLoadRenameDuplicateRunToggleAndDelete()
    {
        await using var h = await TestHarness.CreateAsync();
        await h.CreateCollectionAsync("我的接口");
        var saved = await h.SaveNewRequestAsync("健康检查", "{{baseUrl}}/api/health");

        Assert.True(h.Vm.Editor.IsBound);
        Assert.Equal(saved.Id, h.Vm.Editor.BoundSavedId);
        Assert.Equal("覆盖保存", h.Vm.Editor.SaveButtonLabel);
        Assert.Equal("正在编辑：健康检查 · 我的接口", h.Vm.Editor.BindingSummary);
        Assert.Equal("已保存到集合", h.Vm.ToastMessage);

        // A-10 覆盖保存
        h.Vm.Editor.HeaderRows[0].Value = "application/vnd.tinypost+json";
        h.Vm.SaveCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.ToastMessage == "已覆盖保存", "覆盖保存未完成");
        await h.WaitForIdleAsync();
        var updated = (await h.Core.Collections.ListRequestsAsync(null)).First(r => r.Id == saved.Id);
        Assert.Equal("application/vnd.tinypost+json", updated.Headers.First(x => x.Key == "Accept").Value);

        // A-09 加载请求项到编辑器（清空响应区与草稿）
        h.Vm.Editor.Url = "http://draft.invalid/";
        var node = h.Vm.Collections.First().Requests.First(r => r.Id == saved.Id);
        node.OpenCommand.Execute(null);
        Assert.Equal(saved.Url, h.Vm.Editor.Url);
        Assert.Equal(saved.Id, h.Vm.Editor.BoundSavedId);
        Assert.True(h.Vm.Response.ShowEmptyState);

        // A-12 重命名请求项
        node = h.Vm.Collections.First().Requests.First(r => r.Id == saved.Id);
        node.RenameCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Prompt, "重命名请求输入框未打开");
        Assert.Equal("健康检查", h.Vm.Prompt.InputValue);
        h.Vm.Prompt.InputValue = "健康检查 v2";
        h.Vm.Prompt.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.SelectMany(c => c.Requests).Any(r => r.Name == "健康检查 v2"), "请求未重命名");
        await h.WaitForIdleAsync();
        Assert.Equal("请求已重命名", h.Vm.ToastMessage);
        Assert.Equal("健康检查 v2", h.Vm.Editor.BoundName);

        // A-13 复制请求项
        node = h.Vm.Collections.First().Requests.First(r => r.Id == saved.Id);
        node.DuplicateCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.SelectMany(c => c.Requests).Count() == 2, "请求未复制");
        await h.WaitForIdleAsync();
        Assert.Equal("已复制请求", h.Vm.ToastMessage);
        var duplicated = (await h.Core.Collections.ListRequestsAsync(null)).OrderBy(r => r.SortOrder).ToList();
        Assert.Equal(2, duplicated.Count);
        Assert.Equal(0, duplicated[0].SortOrder);
        Assert.Equal(1, duplicated[1].SortOrder);
        Assert.Equal("健康检查 v2 副本", duplicated[1].Name);
        Assert.Equal(saved.Id, duplicated[0].Id);

        // A-16 请求项行参与运行开关
        var requestNode = h.Vm.Collections.First().Requests.First(r => r.Id == saved.Id);
        requestNode.RunEnabled = false;
        await TestHarness.WaitUntilAsync(
            async () => !(await h.Core.Collections.ListRequestsAsync(null)).First(r => r.Id == saved.Id).Meta.RunEnabled,
            "参与运行开关未持久化");
        await h.WaitForIdleAsync();
        var refreshed = h.Vm.Collections.First().Requests.First(r => r.Id == saved.Id);
        Assert.False(refreshed.RunEnabled);
        Assert.False(h.Vm.Editor.RunEnabled);

        // 编辑器头部参与运行开关（A-16）
        h.Vm.Editor.RunEnabled = true;
        await TestHarness.WaitUntilAsync(
            async () => (await h.Core.Collections.ListRequestsAsync(null)).First(r => r.Id == saved.Id).Meta.RunEnabled,
            "编辑器参与运行开关未持久化");
        await h.WaitForIdleAsync();

        // A-14 删除请求项（确认后解除编辑器绑定）
        var target = h.Vm.Collections.First().Requests.First(r => r.Id == saved.Id);
        target.DeleteCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Modal == ActiveModal.Confirm, "删除请求确认未打开");
        Assert.Equal("删除请求「健康检查 v2」？", h.Vm.Confirm.Message);
        Assert.Equal("删除", h.Vm.Confirm.ConfirmLabel);
        Assert.True(h.Vm.Confirm.IsDanger);
        h.Vm.Confirm.ConfirmCommand.Execute(null);
        await TestHarness.WaitUntilAsync(() => h.Vm.Collections.SelectMany(c => c.Requests).Count() == 1, "请求未删除");
        await h.WaitForIdleAsync();
        Assert.Equal("请求已删除", h.Vm.ToastMessage);
        Assert.False(h.Vm.Editor.IsBound);
        Assert.Single(await h.Core.Collections.ListRequestsAsync(null));
    }

    [Fact]
    public async Task ReorderRequests_PersistsOrderAndBlocksDuringSearch()
    {
        await using var h = await TestHarness.CreateAsync();
        await h.CreateCollectionAsync("排序");
        var r1 = await h.SaveNewRequestAsync("请求一", "http://example.test/1");
        var r2 = await h.SaveNewRequestAsync("请求二", "http://example.test/2");
        var r3 = await h.SaveNewRequestAsync("请求三", "http://example.test/3");

        h.Vm.SidebarSearch = "请求";
        Assert.True(h.Vm.IsSearchActive);
        await h.Vm.MoveRequestAsync(r3.Id, r1.Id);
        await h.WaitForIdleAsync();
        Assert.Equal("清除搜索后再排序", h.Vm.ToastMessage);
        var order = (await h.Core.Collections.ListRequestsAsync(null)).OrderBy(r => r.SortOrder).Select(r => r.Id).ToList();
        Assert.Equal(new[] { r1.Id, r2.Id, r3.Id }, order);

        h.Vm.SidebarSearch = "";
        Assert.False(h.Vm.IsSearchActive);
        await h.Vm.MoveRequestAsync(r3.Id, r1.Id);
        await h.WaitForIdleAsync();
        order = (await h.Core.Collections.ListRequestsAsync(null)).OrderBy(r => r.SortOrder).Select(r => r.Id).ToList();
        Assert.Equal(new[] { r3.Id, r1.Id, r2.Id }, order);
        Assert.Equal(new[] { r3.Id, r1.Id, r2.Id }, h.Vm.Collections.First().Requests.Select(r => r.Id).ToList());
    }

    [Fact]
    public async Task CollectionSearch_EmptyAndNoMatchStates()
    {
        await using var h = await TestHarness.CreateAsync();
        await h.CreateCollectionAsync("订单");
        await h.SaveNewRequestAsync("创建订单", "http://example.test/orders");
        await h.CreateCollectionAsync("用户");
        await h.SaveNewRequestAsync("查询用户", "http://example.test/users");

        h.Vm.SidebarSearch = "不存在的关键字";
        Assert.True(h.Vm.ShowCollectionsNoMatch);
        Assert.DoesNotContain(h.Vm.Collections, c => c.IsVisible);
        Assert.True(h.Vm.IsSearchActive);

        h.Vm.SidebarSearch = "订单";
        var visible = h.Vm.Collections.Where(c => c.IsVisible).ToList();
        Assert.Single(visible);
        Assert.Equal("订单", visible[0].Name);
        Assert.All(visible, c => Assert.True(c.IsExpanded));
        Assert.Single(visible[0].Requests);
        Assert.Equal("创建订单", visible[0].Requests[0].Name);
        Assert.Equal("订单", visible[0].Requests[0].SearchQuery);
        Assert.False(visible[0].CanToggleExpand);
        Assert.True(visible[0].Requests[0].DragDisabled);
        Assert.Equal("清除搜索后再排序", visible[0].Requests[0].DragTooltip);
    }
}
