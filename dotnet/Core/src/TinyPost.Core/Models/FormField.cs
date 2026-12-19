namespace TinyPost.Core.Models;

/// <summary>form-data 表单字段。</summary>
public sealed record FormField(
    string Key,
    FormFieldType Type,
    string Value,
    string? FileName = null,
    string? ContentType = null,
    bool Enabled = true);
