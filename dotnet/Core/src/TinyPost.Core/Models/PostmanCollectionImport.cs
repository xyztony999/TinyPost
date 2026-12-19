namespace TinyPost.Core.Models;

/// <summary>Postman Collection 解析结果。</summary>
public sealed record PostmanCollectionImport(
    string CollectionName,
    IReadOnlyList<PostmanImportRequest> Requests,
    IReadOnlyList<VariableItem> Variables);
