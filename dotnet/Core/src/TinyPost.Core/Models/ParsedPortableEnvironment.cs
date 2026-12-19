namespace TinyPost.Core.Models;

/// <summary>解析后的 TinyPost 便携环境导入载荷。</summary>
public sealed record ParsedPortableEnvironment(PortableEnvironment Data) : ParsedImport(ImportFormat.Portable);
