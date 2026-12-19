namespace TinyPost.Core.Models;

/// <summary>认证类型（持久化值为 none / bearer / basic / apikey）。</summary>
public enum AuthType
{
    None,
    Bearer,
    Basic,
    ApiKey,
}
