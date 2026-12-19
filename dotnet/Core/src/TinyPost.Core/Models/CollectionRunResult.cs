namespace TinyPost.Core.Models;

/// <summary>集合运行结果。</summary>
public sealed record CollectionRunResult(
    long CollectionId,
    string CollectionName,
    CollectionRunStatus Status,
    bool Cancelled,
    IReadOnlyList<RunStepResult> Steps,
    string Summary,
    EnvironmentInfo? UpdatedEnvironment);
