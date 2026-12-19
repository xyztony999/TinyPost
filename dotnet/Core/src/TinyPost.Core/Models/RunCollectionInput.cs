namespace TinyPost.Core.Models;

/// <summary>集合运行入参。</summary>
public sealed record RunCollectionInput
{
    /// <summary>构造空入参。</summary>
    public RunCollectionInput()
    {
    }

    /// <summary>按位置参数构造。</summary>
    public RunCollectionInput(long CollectionId, string? TlsPassphrase = null)
    {
        this.CollectionId = CollectionId;
        this.TlsPassphrase = TlsPassphrase;
    }

    /// <summary>集合 id。</summary>
    public long CollectionId { get; init; }

    /// <summary>环境 TLS 口令（仅会话内存）。</summary>
    public string? TlsPassphrase { get; init; }
}
