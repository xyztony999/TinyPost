namespace TinyPost.Core.Models;

/// <summary>解析后的 TinyPost 便携集合导入载荷。</summary>
public sealed record ParsedPortableCollection(PortableCollection Data) : ParsedImport(ImportFormat.Portable);
