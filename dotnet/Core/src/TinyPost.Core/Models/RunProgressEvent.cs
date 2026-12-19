namespace TinyPost.Core.Models;

/// <summary>集合运行进度回调载荷。</summary>
public sealed record RunProgressEvent(
    long CollectionId,
    string CollectionName,
    CollectionRunStatus Status,
    RunStepResult? Step,
    bool IsFinal);
