namespace TinyPost.Core.Models;

/// <summary>解析后的 TinyPost 便携备份导入载荷（合并落库前由 UI 二次确认）。</summary>
public sealed record ParsedPortableBackup(PortableBackup Data) : ParsedImport(ImportFormat.Portable);
