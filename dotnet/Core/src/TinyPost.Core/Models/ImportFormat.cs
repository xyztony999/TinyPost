namespace TinyPost.Core.Models;

/// <summary>导入格式（业务枚举池；持久化值为 postman-v2.1 / postman-environment / curl / portable）。</summary>
public enum ImportFormat
{
    PostmanV21,
    PostmanEnvironment,
    Curl,
    Portable,
}
