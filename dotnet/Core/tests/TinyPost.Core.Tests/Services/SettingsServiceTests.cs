using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class SettingsServiceTests
{
    [Fact]
    public async Task 默认设置与保存读取()
    {
        await using var ctx = await TestCore.CreateAsync();
        var settings = ctx.Core.Settings;
        Assert.Equal(new AppSettings(60000, false, true), await settings.GetAsync());
        await settings.SaveAsync(new AppSettings(5000, true, false));
        Assert.Equal(new AppSettings(5000, true, false), await settings.GetAsync());
        await settings.SaveAsync(new AppSettings(300000, false, true));
        Assert.Equal(new AppSettings(300000, false, true), await settings.GetAsync());
    }

    [Fact]
    public async Task 超时范围校验与非法值回退默认()
    {
        await using var ctx = await TestCore.CreateAsync();
        var low = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Settings.SaveAsync(new AppSettings(999)));
        Assert.Equal(ErrorCodes.SettingsTimeoutInvalid, low.Code);
        var high = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Settings.SaveAsync(new AppSettings(300001)));
        Assert.Equal(ErrorCodes.SettingsTimeoutInvalid, high.Code);

        using (var connection = new SqliteConnection($"Data Source={ctx.DatabasePath};Mode=ReadWriteCreate;Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                "INSERT OR REPLACE INTO settings (key, value) VALUES ('timeoutMs','abc'),('insecure','1'),('followRedirects','0')";
            command.ExecuteNonQuery();
        }
        var read = await ctx.Core.Settings.GetAsync();
        Assert.Equal(60000, read.TimeoutMs);
        Assert.True(read.Insecure);
        Assert.False(read.FollowRedirects);

        using (var connection = new SqliteConnection($"Data Source={ctx.DatabasePath};Mode=ReadWriteCreate;Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE settings SET value = '1000' WHERE key = 'timeoutMs'";
            command.ExecuteNonQuery();
            command.CommandText = "DELETE FROM settings WHERE key = 'followRedirects'";
            command.ExecuteNonQuery();
        }
        var read2 = await ctx.Core.Settings.GetAsync();
        Assert.Equal(1000, read2.TimeoutMs);
        Assert.True(read2.FollowRedirects);
    }
}
