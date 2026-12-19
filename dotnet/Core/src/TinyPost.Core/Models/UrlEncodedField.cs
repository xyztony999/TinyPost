namespace TinyPost.Core.Models;

/// <summary>urlencoded 表单字段。</summary>
public sealed record UrlEncodedField(string Key, string Value, bool Enabled = true);
