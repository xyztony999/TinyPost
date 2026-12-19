namespace TinyPost.Core.Models;

/// <summary>请求元数据（body 模式、表单字段、提取规则、参与运行标记）。</summary>
public sealed record RequestMeta
{
    /// <summary>构造默认元数据（raw、空列表、参与运行）。</summary>
    public RequestMeta()
    {
        BodyMode = BodyMode.Raw;
        FormFields = Array.Empty<FormField>();
        UrlEncodedFields = Array.Empty<UrlEncodedField>();
        Extractors = Array.Empty<ExtractRule>();
        RunEnabled = true;
    }

    /// <summary>按位置参数构造元数据；null 列表使用空列表。</summary>
    public RequestMeta(
        BodyMode BodyMode = BodyMode.Raw,
        IReadOnlyList<FormField>? FormFields = null,
        IReadOnlyList<UrlEncodedField>? UrlEncodedFields = null,
        IReadOnlyList<ExtractRule>? Extractors = null,
        bool RunEnabled = true)
    {
        this.BodyMode = BodyMode;
        this.FormFields = FormFields ?? Array.Empty<FormField>();
        this.UrlEncodedFields = UrlEncodedFields ?? Array.Empty<UrlEncodedField>();
        this.Extractors = Extractors ?? Array.Empty<ExtractRule>();
        this.RunEnabled = RunEnabled;
    }

    /// <summary>请求体模式，缺省 raw。</summary>
    public BodyMode BodyMode { get; init; } = BodyMode.Raw;

    /// <summary>form-data 字段列表。</summary>
    public IReadOnlyList<FormField> FormFields { get; init; } = Array.Empty<FormField>();

    /// <summary>urlencoded 字段列表。</summary>
    public IReadOnlyList<UrlEncodedField> UrlEncodedFields { get; init; } = Array.Empty<UrlEncodedField>();

    /// <summary>提取规则列表。</summary>
    public IReadOnlyList<ExtractRule> Extractors { get; init; } = Array.Empty<ExtractRule>();

    /// <summary>是否参与集合运行，缺省 true。</summary>
    public bool RunEnabled { get; init; } = true;

    /// <summary>默认元数据。</summary>
    public static RequestMeta Default { get; } = new();

    /// <summary>由 <see cref="RunEnabled"/> 派生的参与运行标记。</summary>
    public RunEnabledFlag RunEnabledFlag => RunEnabled ? RunEnabledFlag.Enabled : RunEnabledFlag.Disabled;
}
