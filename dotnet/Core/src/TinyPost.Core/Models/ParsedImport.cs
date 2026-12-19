namespace TinyPost.Core.Models;

/// <summary>导入解析结果基类；按具体子类型区分格式与载荷。</summary>
public abstract record ParsedImport(ImportFormat Format);
