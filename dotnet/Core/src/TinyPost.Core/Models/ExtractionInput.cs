namespace TinyPost.Core.Models;

/// <summary>手动提取到激活环境入参。</summary>
public sealed record ExtractionInput
{
    /// <summary>构造空入参。</summary>
    public ExtractionInput()
    {
        ResponseBody = "";
        Rules = Array.Empty<ExtractRule>();
    }

    /// <summary>按位置参数构造。</summary>
    public ExtractionInput(string ResponseBody, IReadOnlyList<ExtractRule> Rules)
    {
        this.ResponseBody = ResponseBody;
        this.Rules = Rules ?? Array.Empty<ExtractRule>();
    }

    /// <summary>响应体文本。</summary>
    public string ResponseBody { get; init; }

    /// <summary>提取规则。</summary>
    public IReadOnlyList<ExtractRule> Rules { get; init; }
}
