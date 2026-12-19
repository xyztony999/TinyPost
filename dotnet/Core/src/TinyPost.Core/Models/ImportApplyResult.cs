namespace TinyPost.Core.Models;

/// <summary>导入落库结果。</summary>
public sealed record ImportApplyResult(
    ImportFormat Format,
    long? CollectionId,
    long? EnvironmentId,
    int ImportedCollections,
    int ImportedRequests,
    int ImportedEnvironments,
    AppSettings? AppliedSettings);
