using TinyPost.Core.Abstractions;
using TinyPost.Core.Http;
using TinyPost.Core.Services;
using TinyPost.Core.Storage;
using TinyPost.Core.Utilities;

namespace TinyPost.Core;

/// <summary>TinyPost 共享核心库入口：暴露各服务接口并负责初始化与释放。</summary>
public interface ITinyPostCore : IAsyncDisposable
{
    /// <summary>HTTP 传输服务。</summary>
    IHttpService Http { get; }

    /// <summary>单请求执行编排服务。</summary>
    IRequestExecutionService Requests { get; }

    /// <summary>环境与执行上下文服务。</summary>
    IEnvironmentService Environments { get; }

    /// <summary>集合与请求项服务。</summary>
    ICollectionService Collections { get; }

    /// <summary>集合运行编排服务。</summary>
    ICollectionRunService CollectionRuns { get; }

    /// <summary>历史记录服务。</summary>
    IHistoryService History { get; }

    /// <summary>应用设置服务。</summary>
    ISettingsService Settings { get; }

    /// <summary>导入导出与备份恢复服务。</summary>
    IImportExportService ImportExport { get; }

    /// <summary>初始化本地数据库（幂等；调用任一服务方法前必须调用）。</summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);
}

/// <summary>核心库构造选项。DatabasePath 为空时使用平台默认数据路径。</summary>
public sealed record TinyPostCoreOptions
{
    /// <summary>构造空选项。</summary>
    public TinyPostCoreOptions()
    {
    }

    /// <summary>指定数据库文件路径。</summary>
    public TinyPostCoreOptions(string? DatabasePath = null)
    {
        this.DatabasePath = DatabasePath;
    }

    /// <summary>自定义数据库路径（null 使用默认路径）；允许注入临时目录用于测试。</summary>
    public string? DatabasePath { get; init; }
}

/// <summary>核心库工厂：仅构造服务容器，不打开数据库。</summary>
public static class TinyPostCoreFactory
{
    /// <summary>创建核心库实例（未初始化）。</summary>
    public static ITinyPostCore Create(TinyPostCoreOptions? options = null)
    {
        return new TinyPostCoreImpl(options?.DatabasePath);
    }
}

internal sealed class TinyPostCoreImpl : ITinyPostCore
{
    private readonly Database _database;
    private readonly HttpService _http;
    private readonly EnvironmentService _environments;
    private readonly CollectionService _collections;
    private readonly SettingsService _settings;
    private readonly HistoryService _history;
    private readonly RequestExecutionService _requests;
    private readonly CollectionRunService _collectionRuns;
    private readonly ImportExportService _importExport;

    public TinyPostCoreImpl(string? databasePath)
    {
        var path = string.IsNullOrEmpty(databasePath) ? AppPaths.GetDefaultDatabasePath() : databasePath;
        _database = new Database(path);
        _http = new HttpService(_database);
        _environments = new EnvironmentService(_database);
        _collections = new CollectionService(_database);
        _settings = new SettingsService(_database);
        _history = new HistoryService(_database);
        _requests = new RequestExecutionService(_http, _environments, _settings, _history);
        _collectionRuns = new CollectionRunService(_collections, _requests, _environments);
        _importExport = new ImportExportService(_database, _collections, _environments, _settings);
    }

    public IHttpService Http => _http;
    public IRequestExecutionService Requests => _requests;
    public IEnvironmentService Environments => _environments;
    public ICollectionService Collections => _collections;
    public ICollectionRunService CollectionRuns => _collectionRuns;
    public IHistoryService History => _history;
    public ISettingsService Settings => _settings;
    public IImportExportService ImportExport => _importExport;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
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
            throw new TinyPostException(ErrorCodes.CoreInitFailed, "本地数据库初始化失败：无法打开或迁移本地数据库文件", ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync().ConfigureAwait(false);
    }
}
