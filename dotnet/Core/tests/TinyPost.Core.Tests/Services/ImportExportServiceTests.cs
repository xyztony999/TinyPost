using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using TinyPost.Core;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Services;

public class ImportExportServiceTests
{
    [Fact]
    public async Task 导入文件读取错误与文件解析()
    {
        await using var ctx = await TestCore.CreateAsync();
        var missing = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.ImportExport.ParseImportFileAsync(ctx.TempFile("none.json")));
        Assert.Equal(ErrorCodes.ImportFileReadFailed, missing.Code);
        Assert.Contains("无法读取导入文件", missing.Message);

        var path = ctx.TempFile("env.json");
        await File.WriteAllTextAsync(path, "{\"version\":1,\"kind\":\"tinypost.environment\",\"name\":\"本地\",\"variables\":[{\"key\":\"a\",\"value\":\"1\"}]}");
        var parsed = await ctx.Core.ImportExport.ParseImportFileAsync(path);
        Assert.IsType<ParsedPortableEnvironment>(parsed);
    }

    [Fact]
    public async Task 应用Postman集合_创建请求与变量环境_重名自动加时间戳后缀()
    {
        await using var ctx = await TestCore.CreateAsync();
        var raw =
            "{\"info\":{\"name\":\"Demo\",\"schema\":\"https://schema.getpostman.com/json/collection/v2.1.0/collection.json\"}," +
            "\"auth\":{\"type\":\"bearer\",\"bearer\":[{\"key\":\"token\",\"value\":\"{{token}}\"}]}," +
            "\"variable\":[{\"key\":\"baseUrl\",\"value\":\"http://localhost\"}]," +
            "\"item\":[{\"name\":\"登录\",\"request\":{\"method\":\"POST\",\"header\":[{\"key\":\"Accept\",\"value\":\"application/json\"}]," +
            "\"body\":{\"mode\":\"raw\",\"raw\":\"{}\"},\"url\":\"{{baseUrl}}/login?p=1\"}}," +
            "{\"name\":\"查询\",\"request\":{\"method\":\"GET\",\"url\":\"{{baseUrl}}/items\"}}]}";
        var parsed = await ctx.Core.ImportExport.ParseImportJsonAsync(raw);
        Assert.IsType<ParsedPostmanCollection>(parsed);
        var result = await ctx.Core.ImportExport.ApplyImportAsync(parsed);
        Assert.Equal(ImportFormat.PostmanV21, result.Format);
        Assert.NotNull(result.CollectionId);
        Assert.NotNull(result.EnvironmentId);
        Assert.Equal(1, result.ImportedCollections);
        Assert.Equal(2, result.ImportedRequests);
        Assert.Equal(1, result.ImportedEnvironments);
        Assert.Null(result.AppliedSettings);

        var collection = (await ctx.Core.Collections.ListAsync()).Single(c => c.Id == result.CollectionId);
        Assert.Equal("Demo", collection.Name);
        var requests = await ctx.Core.Collections.ListRequestsAsync(collection.Id);
        Assert.Equal(new[] { "登录", "查询" }, requests.Select(r => r.Name).ToArray());
        Assert.Equal(AuthType.Bearer, requests[0].Auth.Type);
        Assert.Equal("{{token}}", requests[0].Auth.BearerToken);
        Assert.Equal(new[] { "Accept" }, requests[0].Headers.Select(h => h.Key).ToArray());
        Assert.Equal("p", requests[0].Query.Single().Key);
        Assert.Equal("1", requests[0].Query.Single().Value);
        Assert.Equal(HttpMethod.GET, requests[1].Method);
        Assert.Empty(requests[1].Query);

        var envs = await ctx.Core.Environments.ListAsync();
        Assert.Single(envs);
        Assert.Equal("Demo 变量", envs[0].Name);
        Assert.False(envs[0].IsActive);
        Assert.Equal(new[] { new VariableItem("baseUrl", "http://localhost") }, envs[0].Variables.ToArray());

        var second = await ctx.Core.ImportExport.ApplyImportAsync(parsed);
        Assert.NotNull(second.EnvironmentId);
        var envsAfter = await ctx.Core.Environments.ListAsync();
        Assert.Equal(2, envsAfter.Count);
        var derived = envsAfter.Single(e => e.Id == second.EnvironmentId);
        Assert.StartsWith("Demo 变量 ", derived.Name);
        Assert.NotEqual("Demo 变量", derived.Name);
    }

    [Fact]
    public async Task 应用Postman环境与便携环境_保存TLS与Cookie罐()
    {
        await using var ctx = await TestCore.CreateAsync();
        var postman = await ctx.Core.ImportExport.ParseImportJsonAsync(
            "{\"name\":\"本地\",\"values\":[{\"key\":\"baseUrl\",\"value\":\"http://127.0.0.1\"}]}");
        var postmanResult = await ctx.Core.ImportExport.ApplyImportAsync(postman);
        Assert.Equal(ImportFormat.PostmanEnvironment, postmanResult.Format);
        Assert.Equal(1, postmanResult.ImportedEnvironments);
        Assert.Equal(0, postmanResult.ImportedCollections);
        var savedPostman = (await ctx.Core.Environments.ListAsync()).Single(e => e.Id == postmanResult.EnvironmentId);
        Assert.Equal("本地", savedPostman.Name);
        Assert.False(savedPostman.IsActive);

        var portable = await ctx.Core.ImportExport.ParseImportJsonAsync(
            "{\"version\":1,\"kind\":\"tinypost.environment\",\"name\":\"便携环境\"," +
            "\"variables\":[{\"key\":\"a\",\"value\":\"1\"}],\"tls\":{\"certPath\":\"c\",\"keyPath\":\"k\",\"caPath\":\"ca\"}," +
            "\"cookies\":{\"enabled\":false,\"items\":[{\"name\":\"sid\",\"value\":\"1\",\"domain\":\"example.com\",\"path\":\"/\",\"hostOnly\":false}]}}");
        var portableResult = await ctx.Core.ImportExport.ApplyImportAsync(portable);
        Assert.Equal(ImportFormat.Portable, portableResult.Format);
        var savedPortable = (await ctx.Core.Environments.ListAsync()).Single(e => e.Id == portableResult.EnvironmentId);
        Assert.Equal(new TlsConfig("c", "k", "ca"), savedPortable.Tls);
        Assert.False(savedPortable.Cookies.Enabled);
        Assert.Equal("sid", savedPortable.Cookies.Items.Single().Name);
        Assert.False(savedPortable.Cookies.Items.Single().HostOnly);
    }

    [Fact]
    public async Task 便携集合导入导出往返一致()
    {
        await using var ctx = await TestCore.CreateAsync();
        var raw =
            "{\"version\":1,\"kind\":\"tinypost.collection\",\"name\":\"演示\",\"requests\":[" +
            "{\"name\":\"登录\",\"method\":\"POST\",\"url\":\"{{baseUrl}}/login\"," +
            "\"headers\":[{\"key\":\"Accept\",\"value\":\"application/json\"}]," +
            "\"body\":\"{\\\"a\\\":1}\",\"auth\":{\"type\":\"bearer\",\"bearerToken\":\"{{token}}\"}," +
            "\"query\":[{\"key\":\"q\",\"value\":\"1\"},{\"key\":\"off\",\"value\":\"x\",\"enabled\":false}]," +
            "\"bodyMode\":\"form-data\",\"formFields\":[{\"key\":\"file\",\"type\":\"file\",\"value\":\"/tmp/a\",\"fileName\":\"a\",\"contentType\":\"text/plain\"}]," +
            "\"urlencodedFields\":[{\"key\":\"u\",\"value\":\"1\"}],\"extractors\":[{\"path\":\"$.token\",\"variable\":\"token\"}],\"runEnabled\":false}]}";
        var parsed = await ctx.Core.ImportExport.ParseImportJsonAsync(raw);
        var imported = await ctx.Core.ImportExport.ApplyImportAsync(parsed);
        Assert.Equal(ImportFormat.Portable, imported.Format);
        Assert.Equal(1, imported.ImportedCollections);
        Assert.Equal(1, imported.ImportedRequests);
        var request = (await ctx.Core.Collections.ListRequestsAsync(imported.CollectionId)).Single();
        Assert.Equal("登录", request.Name);
        Assert.Equal(HttpMethod.POST, request.Method);
        Assert.Equal(AuthType.Bearer, request.Auth.Type);
        Assert.Equal(BodyMode.FormData, request.Meta.BodyMode);
        Assert.Equal("a", request.Meta.FormFields.Single().FileName);
        Assert.False(request.Meta.RunEnabled);
        Assert.Equal(2, request.Query.Count);

        var exported = await ctx.Core.ImportExport.ExportCollectionJsonAsync(imported.CollectionId!.Value);
        using (var doc = JsonDocument.Parse(exported))
        {
            var root = doc.RootElement;
            Assert.Equal(1, root.GetProperty("version").GetInt32());
            Assert.Equal("tinypost.collection", root.GetProperty("kind").GetString());
            Assert.Equal("演示", root.GetProperty("name").GetString());
            var req = root.GetProperty("requests")[0];
            Assert.Equal("登录", req.GetProperty("name").GetString());
            Assert.Equal("POST", req.GetProperty("method").GetString());
            Assert.Equal("bearer", req.GetProperty("auth").GetProperty("type").GetString());
            Assert.Equal("form-data", req.GetProperty("bodyMode").GetString());
            Assert.False(req.GetProperty("runEnabled").GetBoolean());
            Assert.Equal("file", req.GetProperty("formFields")[0].GetProperty("type").GetString());
            Assert.Equal("$.token", req.GetProperty("extractors")[0].GetProperty("path").GetString());
            Assert.Equal(2, req.GetProperty("query").GetArrayLength());
        }

        // 往返：导出文本再导入到新库，再导出内容一致
        await using var ctx2 = await TestCore.CreateAsync();
        var reparsed = await ctx2.Core.ImportExport.ParseImportJsonAsync(exported);
        var reimported = await ctx2.Core.ImportExport.ApplyImportAsync(reparsed);
        var exported2 = await ctx2.Core.ImportExport.ExportCollectionJsonAsync(reimported.CollectionId!.Value);
        Assert.Equal(exported, exported2);

        var missing = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.ImportExport.ExportCollectionJsonAsync(404));
        Assert.Equal(ErrorCodes.CollectionNotFound, missing.Code);
    }

    [Fact]
    public async Task 导出环境JSON_校验名称并规范化Cookie()
    {
        await using var ctx = await TestCore.CreateAsync();
        var emptyName = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.ImportExport.ExportEnvironmentJsonAsync(
            new ExportEnvironmentInput("  ", Array.Empty<VariableItem>(), new TlsConfig(), new CookieJar(true, Array.Empty<StoredCookie>()))));
        Assert.Equal(ErrorCodes.EnvNameRequired, emptyName.Code);
        Assert.Equal("请填写环境名称", emptyName.Message);

        var exported = await ctx.Core.ImportExport.ExportEnvironmentJsonAsync(new ExportEnvironmentInput(
            " 本地 ",
            new[]
            {
                new VariableItem("baseUrl", "http://a"),
                new VariableItem("  ", "drop"),
            },
            new TlsConfig("c.pem", "k.pem", ""),
            new CookieJar(true, new[]
            {
                new StoredCookie("  sid  ", "1", " Example.COM ", "", null, false, false),
                new StoredCookie("host", "2", "", "/x", null, true, false),
                new StoredCookie("  ", "drop", "a", "/"),
            })));
        using var doc = JsonDocument.Parse(exported);
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal("tinypost.environment", root.GetProperty("kind").GetString());
        Assert.Equal("本地", root.GetProperty("name").GetString());
        Assert.Equal(1, root.GetProperty("variables").GetArrayLength());
        Assert.Equal("c.pem", root.GetProperty("tls").GetProperty("certPath").GetString());
        var cookies = root.GetProperty("cookies");
        Assert.True(cookies.GetProperty("enabled").GetBoolean());
        Assert.Equal(2, cookies.GetProperty("items").GetArrayLength());
        var sid = cookies.GetProperty("items")[0];
        Assert.Equal("sid", sid.GetProperty("name").GetString());
        Assert.Equal("example.com", sid.GetProperty("domain").GetString());
        Assert.Equal("/", sid.GetProperty("path").GetString());
        Assert.False(sid.GetProperty("hostOnly").GetBoolean());
        var host = cookies.GetProperty("items")[1];
        Assert.True(host.GetProperty("hostOnly").GetBoolean());
        Assert.Equal("/x", host.GetProperty("path").GetString());
        var reparsed = await ctx.Core.ImportExport.ParseImportJsonAsync(exported);
        var env = Assert.IsType<ParsedPortableEnvironment>(reparsed);
        Assert.Single(env.Data.Variables);
        Assert.Equal(2, env.Data.Cookies.Items.Count);
    }

    [Fact]
    public async Task 应用便携备份_合并集合并按需激活环境与应用设置()
    {
        await using var ctx = await TestCore.CreateAsync();
        var backupJson =
            "{\"version\":1,\"kind\":\"tinypost.backup\"," +
            "\"collections\":[{\"name\":\"C1\",\"requests\":[{\"name\":\"R1\",\"method\":\"GET\",\"url\":\"http://a?x=1\"}]}," +
            "{\"name\":\"C2\",\"requests\":[{\"name\":\"R2\",\"method\":\"POST\",\"url\":\"http://b\"},{\"name\":\"R3\",\"method\":\"PUT\",\"url\":\"http://c\"}]}]," +
            "\"environments\":[{\"name\":\"E1\",\"variables\":[{\"key\":\"k1\",\"value\":\"v1\"}],\"isActive\":false,\"tls\":{\"certPath\":\"\"},\"cookies\":{\"enabled\":true,\"items\":[]}}," +
            "{\"name\":\"E2\",\"variables\":[{\"key\":\"k2\",\"value\":\"v2\"}],\"isActive\":true}]," +
            "\"settings\":{\"timeoutMs\":1500,\"insecure\":true,\"followRedirects\":false}}";
        var parsed = await ctx.Core.ImportExport.ParseImportJsonAsync(backupJson);
        var backup = Assert.IsType<ParsedPortableBackup>(parsed);
        Assert.Equal("tinypost.backup", backup.Data.Kind);
        var result = await ctx.Core.ImportExport.ApplyImportAsync(parsed);
        Assert.Equal(ImportFormat.Portable, result.Format);
        Assert.Equal(2, result.ImportedCollections);
        Assert.Equal(3, result.ImportedRequests);
        Assert.Equal(2, result.ImportedEnvironments);
        Assert.NotNull(result.AppliedSettings);
        Assert.Equal(1500, result.AppliedSettings!.TimeoutMs);
        Assert.True(result.AppliedSettings.Insecure);
        Assert.False(result.AppliedSettings.FollowRedirects);

        var collections = await ctx.Core.Collections.ListAsync();
        Assert.Equal(new[] { "C2", "C1" }, collections.Select(c => c.Name).ToArray());
        var c1 = collections.Single(c => c.Name == "C1");
        var r1 = (await ctx.Core.Collections.ListRequestsAsync(c1.Id)).Single();
        Assert.Equal("x", r1.Query.Single().Key);
        var envs = await ctx.Core.Environments.ListAsync();
        Assert.Equal(new[] { "E1", "E2" }, envs.Select(e => e.Name).ToArray());
        Assert.True(envs.Single(e => e.Name == "E2").IsActive);
        Assert.False(envs.Single(e => e.Name == "E1").IsActive);
        var settings = await ctx.Core.Settings.GetAsync();
        Assert.Equal(new AppSettings(1500, true, false), settings);
    }

    [Fact]
    public async Task 保存文本与字节文件_UTF8无BOM与写入失败()
    {
        await using var ctx = await TestCore.CreateAsync();
        var textPath = ctx.TempFile("out.json");
        await ctx.Core.ImportExport.SaveTextFileAsync(textPath, "{\"name\":\"中文\"}");
        var bytes = await File.ReadAllBytesAsync(textPath);
        Assert.NotEqual(0xEF, bytes[0]);
        Assert.Equal("{\"name\":\"中文\"}", Encoding.UTF8.GetString(bytes));

        var binPath = ctx.TempFile("out.bin");
        await ctx.Core.ImportExport.SaveBytesFileAsync(binPath, new byte[] { 0, 1, 255 });
        Assert.Equal(new byte[] { 0, 1, 255 }, await File.ReadAllBytesAsync(binPath));

        var badPath = Path.Combine(ctx.RootDirectory, "no-such-dir", "x.txt");
        var textError = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.ImportExport.SaveTextFileAsync(badPath, "x"));
        Assert.Equal(ErrorCodes.FileWriteFailed, textError.Code);
        var bytesError = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.ImportExport.SaveBytesFileAsync(badPath, new byte[] { 1 }));
        Assert.Equal(ErrorCodes.FileWriteFailed, bytesError.Code);
    }

    [Fact]
    public async Task 整库备份恢复_覆盖与失败回滚()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tinypost-backup-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var dbPath = Path.Combine(dir, "tinypost.db");
            var backupPath = Path.Combine(dir, "backup.db");
            var core = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = dbPath });
            await core.InitializeAsync();
            await core.Collections.CreateAsync("原始集合");
            await core.Environments.SaveAsync(new SaveEnvironmentInput
            {
                Name = "原始环境",
                Variables = new[] { new VariableItem("k", "v") },
                MakeActive = true,
            });
            await core.Settings.SaveAsync(new AppSettings(5000, false, true));
            await core.History.AppendAsync(new HistoryAppendInput(
                HttpMethod.GET,
                "http://old",
                Array.Empty<HeaderItem>(),
                "",
                new AuthConfig(),
                Array.Empty<QueryItem>(),
                RequestMeta.Default,
                new HttpResponsePayload { Status = 200, Body = "ok", DurationMs = 1 }));

            await core.ImportExport.BackupDatabaseAsync(backupPath);
            Assert.True(File.Exists(backupPath));

            await core.Collections.CreateAsync("恢复后应消失");
            await core.Settings.SaveAsync(new AppSettings(9000, true, false));
            await core.ImportExport.RestoreDatabaseAsync(backupPath);
            Assert.Equal("原始集合", (await core.Collections.ListAsync()).Single().Name);
            Assert.Equal(new AppSettings(5000, false, true), await core.Settings.GetAsync());
            Assert.Single(await core.History.ListAsync());
            Assert.False(File.Exists(dbPath + ".before-restore"));
            await core.DisposeAsync();

            // 旧库备份恢复后自动迁移
            var legacyPath = Path.Combine(dir, "legacy-backup.db");
            LegacySchema.Create(legacyPath, connection =>
            {
                LegacySchema.Exec(connection, "INSERT INTO environments (id, name, variables, is_active) VALUES (1, '旧环境', '[]', 1)");
                LegacySchema.Exec(connection, "INSERT INTO collections (id, name) VALUES (1, '旧集合')");
                LegacySchema.Exec(connection, "INSERT INTO saved_requests (id, collection_id, name, method, url) VALUES (5, 1, 'A', 'GET', 'http://a'), (2, 1, 'B', 'GET', 'http://b')");
            });
            var core2 = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = Path.Combine(dir, "restored.db") });
            await core2.InitializeAsync();
            await core2.Collections.CreateAsync("将被覆盖");
            await core2.ImportExport.RestoreDatabaseAsync(legacyPath);
            Assert.Equal("旧集合", (await core2.Collections.ListAsync()).Single().Name);
            var restoredRequests = await core2.Collections.ListRequestsAsync(1);
            Assert.Equal(new[] { "B", "A" }, restoredRequests.Select(r => r.Name).ToArray());
            Assert.Equal(new[] { 0, 1 }, restoredRequests.Select(r => r.SortOrder).ToArray());
            Assert.Equal("旧环境", (await core2.Environments.ListAsync()).Single().Name);
            var columns = LegacySchema.TableInfo(Path.Combine(dir, "restored.db"), "saved_requests").Select(c => c.Name).ToList();
            Assert.Contains("sort_order", columns);
            Assert.Contains("meta", columns);
            await core2.DisposeAsync();

            // 错误路径
            var core3 = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = Path.Combine(dir, "third.db") });
            await core3.InitializeAsync();
            await core3.Collections.CreateAsync("保留");
            var notFound = await Assert.ThrowsAnyAsync<TinyPostException>(() => core3.ImportExport.RestoreDatabaseAsync(Path.Combine(dir, "missing.db")));
            Assert.Equal(ErrorCodes.BackupNotFound, notFound.Code);
            var invalidPath = Path.Combine(dir, "not-sqlite.db");
            await File.WriteAllTextAsync(invalidPath, "this is not sqlite");
            var invalid = await Assert.ThrowsAnyAsync<TinyPostException>(() => core3.ImportExport.RestoreDatabaseAsync(invalidPath));
            Assert.Equal(ErrorCodes.BackupInvalid, invalid.Code);
            Assert.Equal("该文件不是有效的 TinyPost 数据库备份", invalid.Message);
            Assert.Equal("保留", (await core3.Collections.ListAsync()).Single().Name);

            var backupError = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
                core3.ImportExport.BackupDatabaseAsync(Path.Combine(dir, "no-such-dir", "b.db")));
            Assert.Equal(ErrorCodes.FileWriteFailed, backupError.Code);

            // 恢复失败回滚：来源是合法 SQLite，但含与迁移冲突的视图
            var brokenPath = Path.Combine(dir, "broken-backup.db");
            using (var connection = new SqliteConnection($"Data Source={brokenPath};Mode=ReadWriteCreate;Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "CREATE VIEW saved_requests AS SELECT 1 AS id";
                command.ExecuteNonQuery();
            }
            var restoreFailed = await Assert.ThrowsAnyAsync<TinyPostException>(() => core3.ImportExport.RestoreDatabaseAsync(brokenPath));
            Assert.Equal(ErrorCodes.BackupRestoreFailed, restoreFailed.Code);
            Assert.Contains("恢复失败：", restoreFailed.Message);
            Assert.Equal("保留", (await core3.Collections.ListAsync()).Single().Name);
            Assert.False(File.Exists(Path.Combine(dir, "third.db") + ".before-restore"));
            await core3.DisposeAsync();
        }
        finally
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // ignore
            }
        }
    }
}
