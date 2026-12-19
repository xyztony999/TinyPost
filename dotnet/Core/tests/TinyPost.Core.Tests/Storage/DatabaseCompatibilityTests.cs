using System.Text.Json;
using Microsoft.Data.Sqlite;
using TinyPost.Core;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Storage;

public class DatabaseCompatibilityTests
{
    private static string TempPath(string fileName)
    {
        var dir = Path.Combine(Path.GetTempPath(), "tinypost-compat-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, fileName);
    }

    [Fact]
    public async Task 旧库可直接打开_补列回填并保留列值()
    {
        var path = TempPath("legacy.db");
        LegacySchema.Create(path, connection =>
        {
            LegacySchema.Exec(connection,
                "INSERT INTO environments (id, name, variables, is_active, created_at) VALUES (1, '旧环境', $vars, 1, '2024-01-01 00:00:00')",
                ("$vars", "[{\"key\":\"k\",\"value\":\"v\"}]"));
            LegacySchema.Exec(connection,
                "INSERT INTO collections (id, name, created_at) VALUES (1, '旧集合', '2024-01-01 00:00:00')");
            LegacySchema.Exec(connection,
                "INSERT INTO collections (id, name, created_at) VALUES (2, '旧集合二', '2024-01-01 00:00:00')");
            foreach (var (id, cid, name) in new[] { (5L, 1L, "A"), (2L, 1L, "B"), (3L, 1L, "C"), (9L, 2L, "D"), (4L, 2L, "E") })
            {
                LegacySchema.Exec(connection,
                    "INSERT INTO saved_requests (id, collection_id, name, method, url, headers, body, created_at) " +
                    "VALUES ($id, $cid, $name, 'GET', 'http://a', '[]', '', '2024-01-01 00:00:00')",
                    ("$id", id), ("$cid", cid), ("$name", name));
            }
            LegacySchema.Exec(connection,
                "INSERT INTO saved_requests (id, collection_id, name, method, url, headers, body, created_at) " +
                "VALUES (7, NULL, 'F', 'POST', 'http://f', '[]', '', '2024-01-01 00:00:00')");
            LegacySchema.Exec(connection,
                "INSERT INTO request_history (id, method, url, request_headers, request_body, status, response_headers, response_body, duration_ms, created_at) " +
                "VALUES (1, 'GET', 'http://old', $headers, 'req', NULL, '{\"x\":\"y\"}', 'resp', NULL, '2024-01-01 00:00:00')",
                ("$headers", "[{\"key\":\"A\",\"value\":\"1\"}]"));
            LegacySchema.Exec(connection,
                "INSERT INTO settings (key, value) VALUES ('timeoutMs','5000'),('insecure','1'),('followRedirects','0')");
        });

        var core = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = path });
        await core.InitializeAsync();
        try
        {
            var env = (await core.Environments.ListAsync()).Single();
            Assert.Equal("旧环境", env.Name);
            Assert.Equal(new[] { new VariableItem("k", "v") }, env.Variables.ToArray());
            Assert.True(env.IsActive);
            Assert.Equal(new TlsConfig("", "", ""), env.Tls);
            Assert.True(env.Cookies.Enabled);
            Assert.Empty(env.Cookies.Items);
            Assert.Equal("2024-01-01 00:00:00", env.CreatedAt);

            var collection = (await core.Collections.ListAsync()).Single(item => item.Id == 1);
            Assert.Equal("旧集合", collection.Name);
            var requests1 = await core.Collections.ListRequestsAsync(1);
            Assert.Equal(new[] { "B", "C", "A" }, requests1.Select(r => r.Name).ToArray());
            Assert.Equal(new[] { 0, 1, 2 }, requests1.Select(r => r.SortOrder).ToArray());
            Assert.Equal(new[] { 2L, 3L, 5L }, requests1.Select(r => r.Id).ToArray());
            Assert.Equal(AuthType.None, requests1[0].Auth.Type);
            Assert.Empty(requests1[0].Query);
            Assert.Equal(BodyMode.Raw, requests1[0].Meta.BodyMode);
            Assert.Equal("2024-01-01 00:00:00", requests1[0].CreatedAt);

            var requests2 = await core.Collections.ListRequestsAsync(2);
            Assert.Equal(new[] { "E", "D" }, requests2.Select(r => r.Name).ToArray());
            Assert.Equal(new[] { 0, 1 }, requests2.Select(r => r.SortOrder).ToArray());
            var all = await core.Collections.ListRequestsAsync();
            Assert.Equal(6, all.Count);
            var loose = all.Single(r => r.Name == "F");
            Assert.Null(loose.CollectionId);
            Assert.Equal(0, loose.SortOrder);

            var history = (await core.History.ListAsync()).Single();
            Assert.Null(history.Status);
            Assert.Equal(HistoryStatus.Failed, history.StatusKind);
            Assert.Equal("A", history.RequestHeaders.Single().Key);
            Assert.Equal("1", history.RequestHeaders.Single().Value);
            Assert.Equal("y", history.ResponseHeaders["x"]);
            Assert.Equal("req", history.RequestBody);
            Assert.Equal("resp", history.ResponseBody);
            Assert.Null(history.DurationMs);
            Assert.Equal(AuthType.None, history.Auth.Type);
            Assert.Empty(history.Query);
            Assert.Equal(BodyMode.Raw, history.Meta.BodyMode);

            var settings = await core.Settings.GetAsync();
            Assert.Equal(5000, settings.TimeoutMs);
            Assert.True(settings.Insecure);
            Assert.False(settings.FollowRedirects);
        }
        finally
        {
            await core.DisposeAsync();
        }

        var savedColumns = LegacySchema.TableInfo(path, "saved_requests").Select(c => c.Name).ToList();
        Assert.Contains("auth", savedColumns);
        Assert.Contains("query", savedColumns);
        Assert.Contains("meta", savedColumns);
        Assert.Contains("sort_order", savedColumns);
        var historyColumns = LegacySchema.TableInfo(path, "request_history").Select(c => c.Name).ToList();
        Assert.Contains("auth", historyColumns);
        Assert.Contains("query", historyColumns);
        Assert.Contains("meta", historyColumns);
        var envColumns = LegacySchema.TableInfo(path, "environments").Select(c => c.Name).ToList();
        Assert.Contains("tls", envColumns);
        Assert.Contains("cookies", envColumns);
    }

    [Fact]
    public async Task 新库DDL含5表与默认值_JSON列camelCase且枚举字面量兼容()
    {
        await using var ctx = await TestCore.CreateAsync();
        var envs = LegacySchema.TableInfo(ctx.DatabasePath, "environments");
        Assert.Equal(new[] { "id", "name", "variables", "is_active", "created_at", "tls", "cookies" }, envs.Select(c => c.Name).ToArray());
        Assert.Equal("'[]'", envs.Single(c => c.Name == "variables").DefaultValue);
        Assert.Equal("'{}'", envs.Single(c => c.Name == "tls").DefaultValue);
        Assert.Equal("'{\"enabled\":true,\"items\":[]}'", envs.Single(c => c.Name == "cookies").DefaultValue);
        Assert.Contains("datetime('now', 'localtime')", envs.Single(c => c.Name == "created_at").DefaultValue);

        var requests = LegacySchema.TableInfo(ctx.DatabasePath, "saved_requests");
        Assert.Equal(
            new[] { "id", "collection_id", "name", "method", "url", "headers", "body", "auth", "query", "created_at", "meta", "sort_order" },
            requests.Select(c => c.Name).ToArray());
        Assert.Equal("'{\"type\":\"none\"}'", requests.Single(c => c.Name == "auth").DefaultValue);
        Assert.Equal("'[]'", requests.Single(c => c.Name == "query").DefaultValue);
        Assert.Equal("'{}'", requests.Single(c => c.Name == "meta").DefaultValue);
        Assert.Equal("0", requests.Single(c => c.Name == "sort_order").DefaultValue);

        var history = LegacySchema.TableInfo(ctx.DatabasePath, "request_history");
        Assert.Equal(
            new[] { "id", "method", "url", "request_headers", "request_body", "status", "response_headers", "response_body", "duration_ms", "created_at", "auth", "query", "meta" },
            history.Select(c => c.Name).ToArray());
        Assert.Equal("'{}'", history.Single(c => c.Name == "response_headers").DefaultValue);
        var collections = LegacySchema.TableInfo(ctx.DatabasePath, "collections").Select(c => c.Name).ToArray();
        Assert.Equal(new[] { "id", "name", "created_at" }, collections);
        var settings = LegacySchema.TableInfo(ctx.DatabasePath, "settings").Select(c => c.Name).ToArray();
        Assert.Equal(new[] { "key", "value" }, settings);

        var collection = await ctx.Core.Collections.CreateAsync("C");
        var saved = await ctx.Core.Collections.SaveRequestAsync(new SaveRequestInput
        {
            CollectionId = collection.Id,
            Name = "R",
            Method = HttpMethod.POST,
            Url = "http://a",
            Headers = new[] { new HeaderItem("Accept", "application/json", true) },
            Body = "raw-body",
            Auth = new AuthConfig { Type = AuthType.Bearer, BearerToken = "tok" },
            Query = new[] { new QueryItem("q", "1", true) },
            Meta = new RequestMeta
            {
                BodyMode = BodyMode.FormData,
                FormFields = new[] { new FormField("file", FormFieldType.File, "/a", "a", "text/plain", true) },
                Extractors = new[] { new ExtractRule("$.a", "a", true) },
                RunEnabled = false,
            },
        });
        await ctx.Core.Environments.SaveAsync(new SaveEnvironmentInput
        {
            Name = "本地",
            Variables = new[] { new VariableItem("baseUrl", "http://a") },
            Cookies = new CookieJar(true, new[] { new StoredCookie("sid", "1", "example.com", "/", null, false, true) }),
            MakeActive = true,
        });
        await ctx.Core.History.AppendAsync(new HistoryAppendInput(
            HttpMethod.POST,
            "http://a",
            new[] { new HeaderItem("A", "1") },
            "body",
            new AuthConfig { Type = AuthType.ApiKey, ApiKeyKey = "X", ApiKeyValue = "v" },
            new[] { new QueryItem("q", "1") },
            RequestMeta.Default,
            new HttpResponsePayload { Status = 200, Headers = new Dictionary<string, string> { ["content-type"] = "text/plain" }, Body = "ok", DurationMs = 5 }));

        using var connection = new SqliteConnection($"Data Source={ctx.DatabasePath};Mode=ReadWriteCreate;Pooling=False");
        connection.Open();
        string Scalar(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return Convert.ToString(command.ExecuteScalar()) ?? "";
        }
        var headersJson = Scalar($"SELECT headers FROM saved_requests WHERE id = {saved.Id}");
        var authJson = Scalar($"SELECT auth FROM saved_requests WHERE id = {saved.Id}");
        var queryJson = Scalar($"SELECT query FROM saved_requests WHERE id = {saved.Id}");
        var metaJson = Scalar($"SELECT meta FROM saved_requests WHERE id = {saved.Id}");
        var envJson = Scalar("SELECT cookies FROM environments WHERE id = 1");
        var historyHeaders = Scalar("SELECT response_headers FROM request_history WHERE id = 1");

        using (var doc = JsonDocument.Parse(headersJson))
        {
            var item = doc.RootElement[0];
            Assert.Equal("Accept", item.GetProperty("key").GetString());
            Assert.Equal("application/json", item.GetProperty("value").GetString());
            Assert.True(item.GetProperty("enabled").GetBoolean());
        }
        using (var doc = JsonDocument.Parse(authJson))
        {
            Assert.Equal("bearer", doc.RootElement.GetProperty("type").GetString());
            Assert.Equal("tok", doc.RootElement.GetProperty("bearerToken").GetString());
            Assert.False(doc.RootElement.TryGetProperty("basicPassword", out _));
        }
        using (var doc = JsonDocument.Parse(queryJson))
        {
            Assert.Equal("q", doc.RootElement[0].GetProperty("key").GetString());
        }
        using (var doc = JsonDocument.Parse(metaJson))
        {
            var root = doc.RootElement;
            Assert.Equal("form-data", root.GetProperty("bodyMode").GetString());
            Assert.False(root.GetProperty("runEnabled").GetBoolean());
            var field = root.GetProperty("formFields")[0];
            Assert.Equal("file", field.GetProperty("type").GetString());
            Assert.Equal("a", field.GetProperty("fileName").GetString());
            Assert.Equal("text/plain", field.GetProperty("contentType").GetString());
            Assert.Equal("$.a", root.GetProperty("extractors")[0].GetProperty("path").GetString());
        }
        using (var doc = JsonDocument.Parse(envJson))
        {
            Assert.True(doc.RootElement.GetProperty("enabled").GetBoolean());
            var item = doc.RootElement.GetProperty("items")[0];
            Assert.Equal("sid", item.GetProperty("name").GetString());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("expires").ValueKind);
            Assert.True(item.GetProperty("hostOnly").GetBoolean());
        }
        using (var doc = JsonDocument.Parse(historyHeaders))
        {
            Assert.Equal("text/plain", doc.RootElement.GetProperty("content-type").GetString());
        }
    }

    [Fact]
    public async Task 未初始化与释放后服务抛CoreNotInitialized_初始化幂等()
    {
        var dbPath = TempPath("fresh.db");
        var core = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = dbPath });
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.Collections.ListAsync())).Code);
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.Environments.ListAsync())).Code);
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.History.ListAsync())).Code);
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.Settings.GetAsync())).Code);
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.ImportExport.ParseImportJsonAsync("{}"))).Code);
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.Http.SendAsync(new HttpRequestPayload { Url = "http://127.0.0.1" }))).Code);
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.Requests.PrepareAsync(new PrepareRequestInput()))).Code);
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.CollectionRuns.RunAsync(new RunCollectionInput { CollectionId = 1 }))).Code);
        Assert.False(File.Exists(dbPath));

        await core.InitializeAsync();
        await core.InitializeAsync();
        Assert.True(File.Exists(dbPath));
        Assert.Empty(await core.Collections.ListAsync());
        await core.DisposeAsync();
        await core.DisposeAsync();
        Assert.Equal(ErrorCodes.CoreNotInitialized, (await Assert.ThrowsAnyAsync<TinyPostException>(() => core.Collections.ListAsync())).Code);
    }
}
