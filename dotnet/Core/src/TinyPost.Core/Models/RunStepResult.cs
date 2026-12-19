namespace TinyPost.Core.Models;

/// <summary>集合运行单步结果。</summary>
public sealed record RunStepResult
{
    /// <summary>请求项 id。</summary>
    public long SavedId { get; init; }

    /// <summary>请求项名称。</summary>
    public string Name { get; init; } = "";

    /// <summary>请求方法。</summary>
    public HttpMethod Method { get; init; } = HttpMethod.GET;

    /// <summary>响应状态码。</summary>
    public int? Status { get; init; }

    /// <summary>耗时（毫秒）。</summary>
    public long? DurationMs { get; init; }

    /// <summary>失败原因 / 错误文案。</summary>
    public string? Error { get; init; }

    /// <summary>是否停止后续步骤。</summary>
    public bool Stopped { get; init; }

    /// <summary>是否二进制响应。</summary>
    public bool Binary { get; init; }

    /// <summary>响应 Content-Type。</summary>
    public string? ContentType { get; init; }

    /// <summary>响应体字节数。</summary>
    public long? SizeBytes { get; init; }

    /// <summary>步骤状态。</summary>
    public RunStepStatus StepStatus { get; init; }

    /// <summary>该步 2xx 非二进制时的提取命中/失败，空表示未执行提取。</summary>
    public IReadOnlyList<ExtractionHit> ExtractionHits { get; init; } = Array.Empty<ExtractionHit>();
}
