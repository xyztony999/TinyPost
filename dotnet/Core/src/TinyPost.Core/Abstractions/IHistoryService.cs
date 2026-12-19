using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>历史记录服务（不可变快照，仅插入/列表/清空）。</summary>
public interface IHistoryService
{
    /// <summary>按 id 倒序列出最近 limit 条历史（limit &lt; 1 返回空列表）。</summary>
    Task<IReadOnlyList<HistoryEntry>> ListAsync(int limit = 50, CancellationToken cancellationToken = default);

    /// <summary>追加一条历史快照，返回新历史 id。</summary>
    Task<long> AppendAsync(HistoryAppendInput input, CancellationToken cancellationToken = default);

    /// <summary>物理清空全部历史。</summary>
    Task ClearAsync(CancellationToken cancellationToken = default);
}
