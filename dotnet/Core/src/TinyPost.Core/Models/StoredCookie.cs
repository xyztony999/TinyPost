using System.Text.Json.Serialization;

namespace TinyPost.Core.Models;

/// <summary>Cookie 罐条目；<paramref name="Expires"/> 为毫秒时间戳或 null。</summary>
public sealed record StoredCookie(
    string Name,
    string Value,
    string Domain,
    string Path = "/",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] long? Expires = null,
    bool Secure = false,
    bool HostOnly = true);
