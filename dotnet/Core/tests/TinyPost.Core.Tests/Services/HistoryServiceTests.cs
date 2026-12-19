using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class HistoryServiceTests
{
    private static HistoryAppendInput Input(HttpResponsePayload response, HttpMethod method = HttpMethod.POST) =>
        new(
            method,
            "http://127.0.0.1/login",
            new[] { new HeaderItem("Accept", "application/json") },
            "{\"a\":1}",
            new AuthConfig { Type = AuthType.Bearer, BearerToken = "t" },
            new[] { new QueryItem("q", "1") },
            new RequestMeta { BodyMode = BodyMode.Raw },
            response);

    [Fact]
    public async Task 追加历史_列表倒序_限制条数_清空()
    {
        await using var ctx = await TestCore.CreateAsync();
        var history = ctx.Core.History;
        var firstId = await history.AppendAsync(Input(new HttpResponsePayload
        {
            Status = 200,
            StatusText = "OK",
            Headers = new Dictionary<string, string> { ["content-type"] = "application/json" },
            Body = "{\"ok\":true}",
            DurationMs = 12,
        }));
        var binary = await history.AppendAsync(Input(new HttpResponsePayload
        {
            Status = 500,
            Headers = new Dictionary<string, string>(),
            Body = "",
            DurationMs = 30,
            Binary = true,
            ContentType = "application/pdf",
            SizeBytes = 12,
        }));
        var list = await history.ListAsync();
        Assert.Equal(2, list.Count);
        Assert.Equal(binary, list[0].Id);
        Assert.Equal(HistoryStatus.ServerError, list[0].StatusKind);
        Assert.Equal("[二进制响应 application/pdf，12 字节]", list[0].ResponseBody);
        Assert.Equal(500, list[0].Status);
        Assert.Equal(firstId, list[1].Id);
        Assert.Equal(HistoryStatus.Success, list[1].StatusKind);
        Assert.Equal("application/json", list[1].ResponseHeaders["content-type"]);
        Assert.Equal(AuthType.Bearer, list[1].Auth.Type);
        Assert.Equal("q", list[1].Query[0].Key);
        Assert.Equal(12, list[1].DurationMs);
        Assert.Equal(HttpMethod.POST, list[1].Method);
        Assert.NotEmpty(list[1].CreatedAt);

        Assert.Single(await history.ListAsync(1));
        Assert.Empty(await history.ListAsync(0));
        await history.ClearAsync();
        Assert.Empty(await history.ListAsync());
    }

    [Fact]
    public async Task 旧库空status派生失败且只支持插入()
    {
        await using var ctx = await TestCore.CreateAsync();
        using (var connection = new SqliteConnection($"Data Source={ctx.DatabasePath};Mode=ReadWriteCreate;Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                "INSERT INTO request_history (method, url, status, created_at) VALUES ('GET', 'http://old', NULL, '2025-01-01 00:00:00')";
            command.ExecuteNonQuery();
        }
        var entry = (await ctx.Core.History.ListAsync()).Single();
        Assert.Null(entry.Status);
        Assert.Equal(HistoryStatus.Failed, entry.StatusKind);
        Assert.Equal("2025-01-01 00:00:00", entry.CreatedAt);
        Assert.Equal(AuthType.None, entry.Auth.Type);
    }
}
