using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.ImportExport;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Services;

/// <summary>导入导出服务实现：格式识别、逐实体落库、便携 JSON 导出、文件写入与整库备份/恢复。</summary>
internal sealed class ImportExportService : IImportExportService
{
    private readonly Database _db;
    private readonly ICollectionService _collections;
    private readonly IEnvironmentService _environments;
    private readonly ISettingsService _settings;

    public ImportExportService(
        Database db,
        ICollectionService collections,
        IEnvironmentService environments,
        ISettingsService settings)
    {
        _db = db;
        _collections = collections;
        _environments = environments;
        _settings = settings;
    }

    public async Task<ParsedImport> ParseImportFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            throw new TinyPostException(ErrorCodes.ImportFileReadFailed, $"无法读取导入文件：{filePath}");
        }
        string text;
        try
        {
            text = await File.ReadAllTextAsync(filePath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.ImportFileReadFailed, $"无法读取导入文件：{filePath}", ex);
        }
        return await ParseImportJsonAsync(text, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ParsedImport> ParseImportJsonAsync(string rawJson, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        var raw = rawJson ?? "";
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(raw);
        }
        catch (JsonException)
        {
            throw new TinyPostException(ErrorCodes.ImportInvalidJson, "不是有效的 JSON 文件");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new TinyPostException(ErrorCodes.ImportUnrecognized, "无法识别的导入文件");
            }
            var kind = JsonRead.StringProperty(root, "kind");
            if (!string.IsNullOrEmpty(kind) && kind.StartsWith("tinypost.", StringComparison.Ordinal))
            {
                return PortableCodec.Parse(raw);
            }
            var schema = "";
            if (root.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object)
            {
                schema = JsonRead.StringProperty(info, "schema") ?? "";
            }
            var hasValuesArray = root.TryGetProperty("values", out var valuesEl) && valuesEl.ValueKind == JsonValueKind.Array;
            if (schema.Contains("environment", StringComparison.Ordinal) || hasValuesArray)
            {
                return new ParsedPostmanEnvironment(PostmanParser.ParseEnvironment(raw));
            }
            return new ParsedPostmanCollection(PostmanParser.ParseCollection(raw));
        }
    }

    public async Task<ImportApplyResult> ApplyImportAsync(ParsedImport import, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        if (import == null)
        {
            throw new TinyPostException(ErrorCodes.ImportUnrecognized, "无法识别的导入文件");
        }

        switch (import)
        {
            case ParsedPostmanCollection postman:
            {
                var collection = await _collections.CreateAsync(postman.Data.CollectionName, cancellationToken).ConfigureAwait(false);
                var requestCount = 0;
                foreach (var request in postman.Data.Requests)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await _collections.SaveRequestAsync(new SaveRequestInput
                    {
                        CollectionId = collection.Id,
                        Name = request.Name,
                        Method = request.Method,
                        Url = request.Url,
                        Headers = request.Headers,
                        Body = request.Body,
                        Auth = request.Auth,
                        Query = QueryBuilder.QueryFromUrl(request.Url),
                        Meta = new RequestMeta(request.BodyMode, request.FormFields, request.UrlEncodedFields, Array.Empty<ExtractRule>(), true),
                    }, cancellationToken).ConfigureAwait(false);
                    requestCount++;
                }
                long? environmentId = null;
                var environmentCount = 0;
                if (postman.Data.Variables.Count > 0)
                {
                    environmentId = await SaveUniqueEnvironmentAsync(
                        $"{postman.Data.CollectionName} 变量",
                        postman.Data.Variables,
                        new TlsConfig(),
                        new CookieJar(true, Array.Empty<StoredCookie>()),
                        cancellationToken).ConfigureAwait(false);
                    environmentCount = 1;
                }
                return new ImportApplyResult(
                    ImportFormat.PostmanV21,
                    collection.Id,
                    environmentId,
                    1,
                    requestCount,
                    environmentCount,
                    null);
            }
            case ParsedPostmanEnvironment postmanEnv:
            {
                var envId = await SaveUniqueEnvironmentAsync(
                    postmanEnv.Data.Name,
                    postmanEnv.Data.Variables,
                    new TlsConfig(),
                    new CookieJar(true, Array.Empty<StoredCookie>()),
                    cancellationToken).ConfigureAwait(false);
                return new ImportApplyResult(ImportFormat.PostmanEnvironment, null, envId, 0, 0, 1, null);
            }
            case ParsedPortableEnvironment portableEnv:
            {
                var envId = await SaveUniqueEnvironmentAsync(
                    portableEnv.Data.Name,
                    portableEnv.Data.Variables,
                    portableEnv.Data.Tls ?? new TlsConfig(),
                    portableEnv.Data.Cookies ?? new CookieJar(true, Array.Empty<StoredCookie>()),
                    cancellationToken).ConfigureAwait(false);
                return new ImportApplyResult(ImportFormat.Portable, null, envId, 0, 0, 1, null);
            }
            case ParsedPortableCollection portableCollection:
            {
                var collection = await _collections.CreateAsync(portableCollection.Data.Name, cancellationToken).ConfigureAwait(false);
                var requestCount = 0;
                foreach (var request in portableCollection.Data.Requests)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await SavePortableRequestAsync(collection.Id, request, cancellationToken).ConfigureAwait(false);
                    requestCount++;
                }
                return new ImportApplyResult(ImportFormat.Portable, collection.Id, null, 1, requestCount, 0, null);
            }
            case ParsedPortableBackup backup:
            {
                long? lastCollectionId = null;
                long? lastEnvironmentId = null;
                var collectionCount = 0;
                var requestCount = 0;
                var environmentCount = 0;
                foreach (var backupCollection in backup.Data.Collections)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var collection = await _collections.CreateAsync(backupCollection.Name, cancellationToken).ConfigureAwait(false);
                    lastCollectionId = collection.Id;
                    collectionCount++;
                    foreach (var request in backupCollection.Requests)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await SavePortableRequestAsync(collection.Id, request, cancellationToken).ConfigureAwait(false);
                        requestCount++;
                    }
                }
                foreach (var backupEnv in backup.Data.Environments)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var envId = await SaveUniqueEnvironmentAsync(
                        backupEnv.Name,
                        backupEnv.Variables,
                        backupEnv.Tls ?? new TlsConfig(),
                        backupEnv.Cookies ?? new CookieJar(true, Array.Empty<StoredCookie>()),
                        cancellationToken).ConfigureAwait(false);
                    lastEnvironmentId = envId;
                    environmentCount++;
                    if (backupEnv.IsActive)
                    {
                        await _environments.SetActiveAsync(envId, cancellationToken).ConfigureAwait(false);
                    }
                }
                AppSettings? appliedSettings = null;
                if (backup.Data.Settings != null)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await _settings.SaveAsync(backup.Data.Settings, cancellationToken).ConfigureAwait(false);
                    appliedSettings = backup.Data.Settings;
                }
                return new ImportApplyResult(
                    ImportFormat.Portable,
                    lastCollectionId,
                    lastEnvironmentId,
                    collectionCount,
                    requestCount,
                    environmentCount,
                    appliedSettings);
            }
            default:
                throw new TinyPostException(ErrorCodes.ImportUnrecognized, "无法识别的导入文件");
        }
    }

    public async Task<string> ExportCollectionJsonAsync(long collectionId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        var collections = await _collections.ListAsync(cancellationToken).ConfigureAwait(false);
        var collection = collections.FirstOrDefault(item => item.Id == collectionId);
        if (collection == null)
        {
            throw new TinyPostException(ErrorCodes.CollectionNotFound, "目标集合不存在");
        }
        var requests = await _collections.ListRequestsAsync(collectionId, cancellationToken).ConfigureAwait(false);
        var portableRequests = new List<PortableRequest>();
        foreach (var request in requests)
        {
            var storedQuery = request.Query != null && request.Query.Count > 0
                ? request.Query
                : QueryBuilder.QueryFromUrl(request.Url);
            var query = storedQuery
                .Where(item => item != null && (!string.IsNullOrWhiteSpace(item.Key) || !string.IsNullOrEmpty(item.Value) || !item.Enabled))
                .ToList();
            var meta = request.Meta ?? RequestMeta.Default;
            portableRequests.Add(new PortableRequest(
                request.Name,
                request.Method,
                request.Url,
                request.Headers ?? Array.Empty<HeaderItem>(),
                request.Body ?? "",
                request.Auth ?? new AuthConfig(),
                query,
                meta.BodyMode,
                meta.FormFields,
                meta.UrlEncodedFields,
                meta.Extractors,
                meta.RunEnabled));
        }
        var document = new PortableCollection(
            PortableCodec.PortableVersion,
            PortableCodec.KindCollection,
            collection.Name,
            portableRequests);
        return JsonCodec.Serialize(document, indented: true);
    }

    public async Task<string> ExportEnvironmentJsonAsync(ExportEnvironmentInput input, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        input ??= new ExportEnvironmentInput("", Array.Empty<VariableItem>(), new TlsConfig(), new CookieJar(true, Array.Empty<StoredCookie>()));
        var name = (input.Name ?? "").Trim();
        if (name.Length == 0)
        {
            throw new TinyPostException(ErrorCodes.EnvNameRequired, "请填写环境名称");
        }
        var variables = (input.Variables ?? Array.Empty<VariableItem>())
            .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Key))
            .Select(item => new VariableItem(item.Key, item.Value ?? ""))
            .ToList();
        var jar = input.Cookies ?? new CookieJar(true, Array.Empty<StoredCookie>());
        var normalizedCookies = jar.Items
            .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Name))
            .Select(item =>
            {
                var domain = (item.Domain ?? "").Trim().ToLowerInvariant();
                var path = string.IsNullOrWhiteSpace(item.Path) ? "/" : item.Path.Trim();
                return new StoredCookie(
                    (item.Name ?? "").Trim(),
                    item.Value ?? "",
                    domain,
                    path,
                    item.Expires,
                    item.Secure,
                    domain.Length > 0 ? item.HostOnly : true);
            })
            .ToList();
        var document = new PortableEnvironment(
            PortableCodec.PortableVersion,
            PortableCodec.KindEnvironment,
            name,
            variables,
            input.Tls ?? new TlsConfig(),
            new CookieJar(jar.Enabled, normalizedCookies));
        return JsonCodec.Serialize(document, indented: true);
    }

    public async Task SaveTextFileAsync(string destinationPath, string contents, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await File.WriteAllTextAsync(destinationPath, contents ?? "", new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.FileWriteFailed, $"文件写入失败：{destinationPath}", ex);
        }
    }

    public async Task SaveBytesFileAsync(string destinationPath, ReadOnlyMemory<byte> contents, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await File.WriteAllBytesAsync(destinationPath, contents.ToArray(), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.FileWriteFailed, $"文件写入失败：{destinationPath}", ex);
        }
    }

    public async Task BackupDatabaseAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await _db.BackupToAsync(destinationPath, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.FileWriteFailed, $"文件写入失败：{destinationPath}", ex);
        }
    }

    public async Task RestoreDatabaseAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            throw new TinyPostException(ErrorCodes.BackupNotFound, "备份文件不存在");
        }
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = sourcePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            };
            using var probe = new SqliteConnection(builder.ToString());
            probe.Open();
            using var command = probe.CreateCommand();
            command.CommandText = "SELECT name FROM sqlite_master LIMIT 1";
            command.ExecuteScalar();
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.BackupInvalid, "该文件不是有效的 TinyPost 数据库备份", ex);
        }

        try
        {
            await _db.RestoreFromAsync(sourcePath, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.BackupRestoreFailed, $"恢复失败：{ex.Message}", ex);
        }
    }

    private async Task SavePortableRequestAsync(long collectionId, PortableRequest request, CancellationToken cancellationToken)
    {
        var storedQuery = request.Query != null && request.Query.Count > 0
            ? request.Query
            : QueryBuilder.QueryFromUrl(request.Url);
        await _collections.SaveRequestAsync(new SaveRequestInput
        {
            CollectionId = collectionId,
            Name = request.Name,
            Method = request.Method,
            Url = request.Url,
            Headers = request.Headers,
            Body = request.Body,
            Auth = request.Auth,
            Query = storedQuery,
            Meta = new RequestMeta(
                request.BodyMode,
                request.FormFields,
                request.UrlEncodedFields,
                request.Extractors,
                request.RunEnabled),
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<long> SaveUniqueEnvironmentAsync(
        string name,
        IReadOnlyList<VariableItem> variables,
        TlsConfig tls,
        CookieJar cookies,
        CancellationToken cancellationToken)
    {
        var candidate = name;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                return await _environments.SaveAsync(new SaveEnvironmentInput
                {
                    Name = candidate,
                    Variables = variables,
                    Tls = tls,
                    Cookies = cookies,
                    MakeActive = false,
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (TinyPostException ex) when (ex.Code == ErrorCodes.EnvNameDuplicate && attempt < 2)
            {
                candidate = $"{name} {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + attempt}";
            }
        }
        throw new TinyPostException(ErrorCodes.EnvNameDuplicate, $"环境名称已存在：{name}");
    }
}
