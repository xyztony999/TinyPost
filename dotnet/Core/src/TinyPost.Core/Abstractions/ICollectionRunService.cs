using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>集合运行编排（串行回放、停止条件、中止保留已完成步与已回写变量）。</summary>
public interface ICollectionRunService
{
    /// <summary>运行指定集合的参与运行请求项；用户中止返回 Cancelled 结果而非抛异常。</summary>
    Task<CollectionRunResult> RunAsync(
        RunCollectionInput input,
        IProgress<RunProgressEvent>? progress = null,
        CancellationToken cancellationToken = default);
}
