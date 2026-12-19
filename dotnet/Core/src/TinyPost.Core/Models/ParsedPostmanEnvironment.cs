namespace TinyPost.Core.Models;

/// <summary>解析后的 Postman Environment 导入载荷。</summary>
public sealed record ParsedPostmanEnvironment(PostmanEnvironmentImport Data) : ParsedImport(ImportFormat.PostmanEnvironment);
