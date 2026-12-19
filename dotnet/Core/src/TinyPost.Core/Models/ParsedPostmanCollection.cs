namespace TinyPost.Core.Models;

/// <summary>解析后的 Postman Collection v2.1 导入载荷。</summary>
public sealed record ParsedPostmanCollection(PostmanCollectionImport Data) : ParsedImport(ImportFormat.PostmanV21);
