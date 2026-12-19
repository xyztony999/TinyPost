using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class EnvironmentServiceTests
{
    [Fact]
    public async Task 默认环境创建_幂等且带默认变量与激活()
    {
        await using var ctx = await TestCore.CreateAsync();
        Assert.Null(await ctx.Core.Environments.GetActiveAsync());
        var envs = await ctx.Core.Environments.EnsureDefaultEnvironmentAsync();
        Assert.Single(envs);
        var local = envs[0];
        Assert.Equal("本地", local.Name);
        Assert.True(local.IsActive);
        Assert.Equal(EnvironmentStatus.Active, local.Status);
        Assert.Equal(new[] { new VariableItem("baseUrl", "http://127.0.0.1:8080"), new VariableItem("token", "") }, local.Variables.ToArray());
        Assert.Equal(new TlsConfig("", "", ""), local.Tls);
        Assert.True(local.Cookies.Enabled);
        Assert.Empty(local.Cookies.Items);
        var again = await ctx.Core.Environments.EnsureDefaultEnvironmentAsync();
        Assert.Single(again);
    }

    [Fact]
    public async Task 环境保存_校验_重名_唯一激活_删除守卫与接替()
    {
        await using var ctx = await TestCore.CreateAsync();
        await ctx.Core.Environments.EnsureDefaultEnvironmentAsync();
        await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput { Name = "  " }));
        var dup = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput { Name = "本地" }));
        Assert.Equal(ErrorCodes.EnvNameDuplicate, dup.Code);

        var devId = await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = " Dev ",
            Variables = new[] { new VariableItem(" k ", " v "), new VariableItem("", "drop") },
            Tls = new TlsConfig("c", "k", "ca"),
            Cookies = new CookieJar(true, new[] { new StoredCookie("sid", "1", "example.com") }),
            MakeActive = true,
        });
        var envs = await ctx.Core.Environments.ListAsync();
        Assert.Equal(2, envs.Count);
        Assert.Single(envs, env => env.IsActive);
        var dev = envs.Single(env => env.Id == devId);
        Assert.Equal("Dev", dev.Name);
        Assert.Equal(new[] { new VariableItem("k", " v ") }, dev.Variables.ToArray());
        Assert.Equal(new TlsConfig("c", "k", "ca"), dev.Tls);
        Assert.Single(dev.Cookies.Items);

        // 更新时 Cookies=null 保持原值
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Id = devId,
            Name = "Dev2",
            Variables = new[] { new VariableItem("k", "2") },
            Cookies = null,
            MakeActive = false,
        });
        var updated = (await ctx.Core.Environments.ListAsync()).Single(env => env.Id == devId);
        Assert.Equal("Dev2", updated.Name);
        Assert.Single(updated.Cookies.Items);

        // SetActive
        var localId = envs.Single(env => env.Name == "本地").Id;
        await ctx.Core.Environments.SetActiveAsync(localId);
        Assert.Equal(localId, (await ctx.Core.Environments.GetActiveAsync())!.Id);
        var notFound = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Environments.SetActiveAsync(999));
        Assert.Equal(ErrorCodes.EnvNotFound, notFound.Code);

        var deleteMissing = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Environments.DeleteAsync(999));
        Assert.Equal(ErrorCodes.EnvNotFound, deleteMissing.Code);

        // 删除激活环境后自动接替
        await ctx.Core.Environments.DeleteAsync(localId);
        var remaining = await ctx.Core.Environments.ListAsync();
        Assert.Single(remaining);
        Assert.True(remaining[0].IsActive);
        var guard = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Environments.DeleteAsync(remaining[0].Id));
        Assert.Equal(ErrorCodes.EnvLastGuard, guard.Code);
    }

    [Fact]
    public async Task 变量渲染_Cookie罐读写与环境不存在()
    {
        await using var ctx = await TestCore.CreateAsync();
        var environments = await ctx.Core.Environments.EnsureDefaultEnvironmentAsync();
        var id = environments[0].Id;
        Assert.Equal(
            "http://127.0.0.1:8080/{{missing}}",
            await ctx.Core.Environments.RenderTemplateAsync("{{baseUrl}}/{{missing}}"));
        var jar = new CookieJar(true, new[]
        {
            new StoredCookie("a", "1", "example.com"),
            new StoredCookie("  ", "drop", "example.com"),
        });
        var saved = await ctx.Core.Environments.SaveCookieJarAsync(id, jar);
        Assert.Single(saved.Cookies.Items);
        Assert.Equal("a", saved.Cookies.Items[0].Name);
        var fetched = await ctx.Core.Environments.GetCookieJarAsync(id);
        Assert.Equal("1", fetched.Items[0].Value);
        var missing = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Environments.GetCookieJarAsync(404));
        Assert.Equal(ErrorCodes.EnvNotFound, missing.Code);
        var missingSave = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Environments.SaveCookieJarAsync(404, jar));
        Assert.Equal(ErrorCodes.EnvNotFound, missingSave.Code);
    }

    [Fact]
    public async Task 损坏JSON列回退默认()
    {
        await using var ctx = await TestCore.CreateAsync();
        using (var connection = new SqliteConnection($"Data Source={ctx.DatabasePath};Mode=ReadWriteCreate;Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                "INSERT INTO environments (name, variables, is_active, tls, cookies) VALUES ('坏数据', 'not-json', 1, '{', '{')";
            command.ExecuteNonQuery();
        }
        var active = await ctx.Core.Environments.GetActiveAsync();
        Assert.NotNull(active);
        Assert.Empty(active!.Variables);
        Assert.Equal(new TlsConfig("", "", ""), active.Tls);
        Assert.True(active.Cookies.Enabled);
        Assert.Empty(active.Cookies.Items);
    }
}
