using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class CollectionServiceTests
{
    [Fact]
    public async Task 集合增删改查与级联删除()
    {
        await using var ctx = await TestCore.CreateAsync();
        var collections = ctx.Core.Collections;
        await Assert.ThrowsAnyAsync<TinyPostException>(() => collections.CreateAsync("  "));
        var first = await collections.CreateAsync(" 第一 ");
        Assert.Equal("第一", first.Name);
        var second = await collections.CreateAsync("第二");
        var list = await collections.ListAsync();
        Assert.Equal(new[] { second.Id, first.Id }, list.Select(item => item.Id).ToArray());

        await Assert.ThrowsAnyAsync<TinyPostException>(() => collections.RenameAsync(first.Id, " "));
        var missing = await Assert.ThrowsAnyAsync<TinyPostException>(() => collections.RenameAsync(404, "x"));
        Assert.Equal(ErrorCodes.CollectionNotFound, missing.Code);
        await collections.RenameAsync(first.Id, " 改名 ");
        Assert.Equal("改名", (await collections.ListAsync()).Single(item => item.Id == first.Id).Name);

        await collections.SaveRequestAsync(new SaveRequestInput { CollectionId = first.Id, Name = "R", Url = "http://a" });
        await collections.DeleteAsync(first.Id);
        Assert.Empty(await collections.ListRequestsAsync(first.Id));
        var deleteMissing = await Assert.ThrowsAnyAsync<TinyPostException>(() => collections.DeleteAsync(first.Id));
        Assert.Equal(ErrorCodes.CollectionNotFound, deleteMissing.Code);
    }

    [Fact]
    public async Task 请求项保存_排序_复制_更新与字段压缩()
    {
        await using var ctx = await TestCore.CreateAsync();
        var collections = ctx.Core.Collections;
        var collection = await collections.CreateAsync("C");
        var saved = ctx.Core.Collections;

        var missingCollection = await Assert.ThrowsAnyAsync<TinyPostException>(() => saved.SaveRequestAsync(new SaveRequestInput { CollectionId = 404, Name = "R" }));
        Assert.Equal(ErrorCodes.CollectionNotFound, missingCollection.Code);
        var nameRequired = await Assert.ThrowsAnyAsync<TinyPostException>(() => saved.SaveRequestAsync(new SaveRequestInput { CollectionId = collection.Id, Name = " " }));
        Assert.Equal(ErrorCodes.RequestItemNameRequired, nameRequired.Code);

        var r1 = await saved.SaveRequestAsync(new SaveRequestInput
        {
            CollectionId = collection.Id,
            Name = " 一 ",
            Method = HttpMethod.POST,
            Url = "http://a",
            Headers = new[] { new HeaderItem("A", "1", true), new HeaderItem("  ", "drop", true), new HeaderItem("Off", "x", false) },
            Body = "body",
            Auth = new AuthConfig { Type = AuthType.Bearer, BearerToken = "t" },
            Query = new[] { new QueryItem("q", "1"), new QueryItem("", "", true), new QueryItem("off", "x", false) },
            Meta = new RequestMeta
            {
                BodyMode = BodyMode.FormData,
                FormFields = new[] { new FormField("f", FormFieldType.File, "/tmp/a", "a", "text/plain", true), new FormField("", FormFieldType.Text, "", null, null, true) },
                Extractors = new[] { new ExtractRule("$.a", "a", true) },
                RunEnabled = false,
            },
        });
        Assert.Equal("一", r1.Name);
        Assert.Equal(0, r1.SortOrder);
        Assert.Equal(2, r1.Headers.Count);
        Assert.Equal(2, r1.Query.Count);
        Assert.Equal(AuthType.Bearer, r1.Auth.Type);
        Assert.Equal(BodyMode.FormData, r1.Meta.BodyMode);
        Assert.Single(r1.Meta.FormFields);
        Assert.False(r1.Meta.RunEnabled);
        Assert.Equal(RunEnabledFlag.Disabled, r1.Meta.RunEnabledFlag);

        var r2 = await saved.SaveRequestAsync(new SaveRequestInput { CollectionId = collection.Id, Name = "二", Url = "http://b" });
        Assert.Equal(1, r2.SortOrder);
        var r3 = await saved.SaveRequestAsync(new SaveRequestInput { CollectionId = collection.Id, Name = "三", Url = "http://c", InsertAfterId = r1.Id });
        Assert.Equal(1, r3.SortOrder);
        var ordered = await saved.ListRequestsAsync(collection.Id);
        Assert.Equal(new[] { r1.Id, r3.Id, r2.Id }, ordered.Select(item => item.Id).ToArray());
        Assert.Equal(new[] { 0, 1, 2 }, ordered.Select(item => item.SortOrder).ToArray());

        // 更新不改变 sort_order
        var updated = await saved.SaveRequestAsync(new SaveRequestInput
        {
            Id = r3.Id,
            CollectionId = collection.Id,
            Name = "三改",
            Method = HttpMethod.DELETE,
            Url = "http://c2",
        });
        Assert.Equal("三改", updated.Name);
        Assert.Equal(HttpMethod.DELETE, updated.Method);
        Assert.Equal(1, updated.SortOrder);
        var updateMissing = await Assert.ThrowsAnyAsync<TinyPostException>(() => saved.SaveRequestAsync(new SaveRequestInput { Id = 404, CollectionId = collection.Id, Name = "x" }));
        Assert.Equal(ErrorCodes.RequestItemNotFound, updateMissing.Code);

        await saved.RenameRequestAsync(r2.Id, " 二改 ");
        Assert.Equal("二改", (await saved.ListRequestsAsync(collection.Id)).Single(item => item.Id == r2.Id).Name);
        await Assert.ThrowsAnyAsync<TinyPostException>(() => saved.RenameRequestAsync(r2.Id, " "));
        var renameMissing = await Assert.ThrowsAnyAsync<TinyPostException>(() => saved.RenameRequestAsync(404, "x"));
        Assert.Equal(ErrorCodes.RequestItemNotFound, renameMissing.Code);
        await saved.DeleteRequestAsync(r3.Id);
        var deleteMissing = await Assert.ThrowsAnyAsync<TinyPostException>(() => saved.DeleteRequestAsync(r3.Id));
        Assert.Equal(ErrorCodes.RequestItemNotFound, deleteMissing.Code);
        var all = await saved.ListRequestsAsync();
        Assert.Equal(new[] { r1.Id, r2.Id }, all.Select(item => item.Id).ToArray());
    }

    [Fact]
    public async Task 重排校验_一致性_空列表无操作_成员完全一致()
    {
        await using var ctx = await TestCore.CreateAsync();
        var collection = await ctx.Core.Collections.CreateAsync("C");
        var a = await ctx.Core.Collections.SaveRequestAsync(new SaveRequestInput { CollectionId = collection.Id, Name = "a", Url = "http://a" });
        var b = await ctx.Core.Collections.SaveRequestAsync(new SaveRequestInput { CollectionId = collection.Id, Name = "b", Url = "http://b" });
        await ctx.Core.Collections.ReorderRequestsAsync(collection.Id, Array.Empty<long>());
        Assert.Equal(new[] { a.Id, b.Id }, (await ctx.Core.Collections.ListRequestsAsync(collection.Id)).Select(x => x.Id).ToArray());

        var mismatch = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Collections.ReorderRequestsAsync(collection.Id, new[] { a.Id }));
        Assert.Equal(ErrorCodes.RequestReorderMismatch, mismatch.Code);
        var duplicate = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Collections.ReorderRequestsAsync(collection.Id, new[] { a.Id, a.Id }));
        Assert.Equal(ErrorCodes.RequestReorderMismatch, duplicate.Code);
        var foreign = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.Collections.ReorderRequestsAsync(collection.Id, new[] { a.Id, 999L }));
        Assert.Equal(ErrorCodes.RequestReorderMismatch, foreign.Code);

        await ctx.Core.Collections.ReorderRequestsAsync(collection.Id, new[] { b.Id, a.Id });
        var ordered = await ctx.Core.Collections.ListRequestsAsync(collection.Id);
        Assert.Equal(new[] { b.Id, a.Id }, ordered.Select(x => x.Id).ToArray());
        Assert.Equal(new[] { 0, 1 }, ordered.Select(x => x.SortOrder).ToArray());
    }

    [Fact]
    public async Task 损坏JSON列回退默认()
    {
        await using var ctx = await TestCore.CreateAsync();
        var collection = await ctx.Core.Collections.CreateAsync("C");
        using (var connection = new SqliteConnection($"Data Source={ctx.DatabasePath};Mode=ReadWriteCreate;Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                "INSERT INTO saved_requests (collection_id, name, method, url, headers, body, auth, query, meta, sort_order) " +
                "VALUES ($cid, '坏', 'GET', 'http://a', '{', '', '{', '{', '{', 0)";
            command.Parameters.AddWithValue("$cid", collection.Id);
            command.ExecuteNonQuery();
        }
        var saved = (await ctx.Core.Collections.ListRequestsAsync(collection.Id)).Single();
        Assert.Empty(saved.Headers);
        Assert.Equal(AuthType.None, saved.Auth.Type);
        Assert.Empty(saved.Query);
        Assert.Equal(BodyMode.Raw, saved.Meta.BodyMode);
        Assert.True(saved.Meta.RunEnabled);
    }
}
