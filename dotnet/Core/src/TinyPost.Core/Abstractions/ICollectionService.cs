using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>集合与请求项服务（CRUD、排序）。</summary>
public interface ICollectionService
{
    /// <summary>按 id 降序列出集合。</summary>
    Task<IReadOnlyList<CollectionInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>新建集合。</summary>
    Task<CollectionInfo> CreateAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>重命名集合。</summary>
    Task RenameAsync(long id, string name, CancellationToken cancellationToken = default);

    /// <summary>删除集合并级联删除请求项。</summary>
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>列出请求项（collectionId 为 null 时列全部），按 sort_order、id 升序。</summary>
    Task<IReadOnlyList<SavedRequest>> ListRequestsAsync(long? collectionId = null, CancellationToken cancellationToken = default);

    /// <summary>新增/更新/复制请求项。</summary>
    Task<SavedRequest> SaveRequestAsync(SaveRequestInput input, CancellationToken cancellationToken = default);

    /// <summary>重命名请求项。</summary>
    Task RenameRequestAsync(long id, string name, CancellationToken cancellationToken = default);

    /// <summary>物理删除请求项。</summary>
    Task DeleteRequestAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>原子重排集合内请求项 sort_order（0..n-1）。</summary>
    Task ReorderRequestsAsync(long collectionId, IReadOnlyList<long> orderedIds, CancellationToken cancellationToken = default);
}
