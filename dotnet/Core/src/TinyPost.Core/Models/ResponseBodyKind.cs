namespace TinyPost.Core.Models;

/// <summary>响应体类型（业务枚举池；按 Content-Type 推断，不落库）。</summary>
public enum ResponseBodyKind
{
    Text,
    Json,
    Xml,
    Html,
    Binary,
}
