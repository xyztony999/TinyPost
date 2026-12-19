namespace TinyPost.Core.Models;

/// <summary>请求体模式（持久化值为 raw / form-data / urlencoded）。</summary>
public enum BodyMode
{
    Raw,
    FormData,
    UrlEncoded,
}
