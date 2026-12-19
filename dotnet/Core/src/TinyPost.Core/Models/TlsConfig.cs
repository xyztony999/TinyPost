namespace TinyPost.Core.Models;

/// <summary>环境 TLS 路径配置（口令不落库，仅会话内存）。</summary>
public sealed record TlsConfig(string CertPath = "", string KeyPath = "", string CaPath = "");
