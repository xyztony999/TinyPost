using System.Globalization;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.Display;

/// <summary>双端一致的语义色调（由平台壳映射为设计令牌颜色，不在 ViewModel 中出现十六进制色值）。</summary>
public enum UiTone
{
    Neutral,
    Accent,
    Success,
    Redirect,
    Warning,
    Danger,
    Violet,
}

/// <summary>枚举池 label 映射与状态/方法色语义（双端共用，页面不另造枚举值）。</summary>
public static class EnumLabels
{
    public static IReadOnlyList<HttpMethod> Methods { get; } = new[]
    {
        HttpMethod.GET,
        HttpMethod.POST,
        HttpMethod.PUT,
        HttpMethod.PATCH,
        HttpMethod.DELETE,
        HttpMethod.HEAD,
        HttpMethod.OPTIONS,
    };

    public static IReadOnlyList<AuthType> AuthTypes { get; } = new[]
    {
        AuthType.None,
        AuthType.Bearer,
        AuthType.Basic,
        AuthType.ApiKey,
    };

    public static IReadOnlyList<BodyMode> BodyModes { get; } = new[]
    {
        BodyMode.Raw,
        BodyMode.FormData,
        BodyMode.UrlEncoded,
    };

    public static IReadOnlyList<FormFieldType> FormFieldTypes { get; } = new[]
    {
        FormFieldType.Text,
        FormFieldType.File,
    };

    public static IReadOnlyList<string> MethodLabels { get; } = Methods.Select(m => m.ToString()).ToArray();

    public static IReadOnlyList<string> AuthTypeLabels { get; } = AuthTypes.Select(Label).ToArray();

    public static IReadOnlyList<string> BodyModeLabels { get; } = BodyModes.Select(Label).ToArray();

    public static IReadOnlyList<string> FormFieldTypeLabels { get; } = FormFieldTypes.Select(Label).ToArray();

    public static string Label(HttpMethod method) => method.ToString();

    public static string Label(AuthType type) => type switch
    {
        AuthType.None => "None",
        AuthType.Bearer => "Bearer",
        AuthType.Basic => "Basic",
        AuthType.ApiKey => "API Key",
        _ => type.ToString(),
    };

    public static string Label(BodyMode mode) => mode switch
    {
        BodyMode.Raw => "raw",
        BodyMode.FormData => "form-data",
        BodyMode.UrlEncoded => "urlencoded",
        _ => mode.ToString(),
    };

    public static string Label(FormFieldType type) => type == FormFieldType.File ? "文件" : "文本";

    public static string Label(EnvironmentStatus status) => status == EnvironmentStatus.Active ? "激活" : "未激活";

    public static string Label(RunEnabledFlag flag) => flag == RunEnabledFlag.Enabled ? "参与" : "不参与";

    public static string Label(ResponseBodyKind kind) => kind switch
    {
        ResponseBodyKind.Text => "text",
        ResponseBodyKind.Json => "json",
        ResponseBodyKind.Xml => "xml",
        ResponseBodyKind.Html => "html",
        ResponseBodyKind.Binary => "binary",
        _ => kind.ToString(),
    };

    public static string Label(HistoryStatus status) => status switch
    {
        HistoryStatus.Success => "成功",
        HistoryStatus.ClientError => "客户端错误",
        HistoryStatus.ServerError => "服务端错误",
        HistoryStatus.Failed => "失败",
        _ => status.ToString(),
    };

    public static string Label(BackupAction action) => action == BackupAction.Backup ? "备份" : "恢复";

    public static string Label(ImportFormat format) => format switch
    {
        ImportFormat.PostmanV21 => "postman-v2.1",
        ImportFormat.PostmanEnvironment => "postman-environment",
        ImportFormat.Curl => "curl",
        ImportFormat.Portable => "portable",
        _ => format.ToString(),
    };

    public static string Label(RequestExecutionStatus status) => status switch
    {
        RequestExecutionStatus.Pending => "待发送",
        RequestExecutionStatus.Sending => "发送中",
        RequestExecutionStatus.Completed => "已完成",
        RequestExecutionStatus.Failed => "失败",
        RequestExecutionStatus.Cancelled => "已取消",
        _ => status.ToString(),
    };

    public static string Label(CollectionRunStatus status) => status switch
    {
        CollectionRunStatus.Pending => "待运行",
        CollectionRunStatus.Running => "运行中",
        CollectionRunStatus.Completed => "已跑完",
        CollectionRunStatus.Stopped => "已停止",
        CollectionRunStatus.Cancelled => "已取消",
        _ => status.ToString(),
    };

    public static string Label(RunStepStatus status) => status switch
    {
        RunStepStatus.Pending => "待执行",
        RunStepStatus.Sending => "发送中",
        RunStepStatus.Succeeded => "成功",
        RunStepStatus.Stopped => "已停止",
        RunStepStatus.Failed => "失败",
        RunStepStatus.Cancelled => "已取消",
        _ => status.ToString(),
    };

    public static string HistoryStatusText(int? status) =>
        status.HasValue ? status.Value.ToString(CultureInfo.InvariantCulture) : "失败";

    public static string HistoryStatusLabel(int? status) => status switch
    {
        null => Label(HistoryStatus.Failed),
        >= 200 and < 400 => Label(HistoryStatus.Success),
        >= 400 and < 500 => Label(HistoryStatus.ClientError),
        >= 500 and < 600 => Label(HistoryStatus.ServerError),
        _ => Label(HistoryStatus.Failed),
    };

    public static UiTone Tone(HttpMethod method) => method switch
    {
        HttpMethod.GET => UiTone.Success,
        HttpMethod.POST => UiTone.Redirect,
        HttpMethod.PUT => UiTone.Warning,
        HttpMethod.PATCH => UiTone.Violet,
        HttpMethod.DELETE => UiTone.Danger,
        _ => UiTone.Neutral,
    };

    public static UiTone Tone(int? status) => status switch
    {
        null => UiTone.Neutral,
        >= 200 and < 300 => UiTone.Success,
        >= 300 and < 400 => UiTone.Redirect,
        >= 400 and < 500 => UiTone.Warning,
        >= 500 => UiTone.Danger,
        _ => UiTone.Neutral,
    };

    public static UiTone Tone(HistoryStatus status) => status switch
    {
        HistoryStatus.Success => UiTone.Success,
        HistoryStatus.ClientError => UiTone.Warning,
        HistoryStatus.ServerError => UiTone.Danger,
        _ => UiTone.Neutral,
    };

    public static UiTone Tone(RunStepStatus status) => status switch
    {
        RunStepStatus.Pending => UiTone.Neutral,
        RunStepStatus.Sending => UiTone.Redirect,
        RunStepStatus.Succeeded => UiTone.Success,
        RunStepStatus.Stopped => UiTone.Warning,
        RunStepStatus.Failed => UiTone.Danger,
        RunStepStatus.Cancelled => UiTone.Neutral,
        _ => UiTone.Neutral,
    };

    public static UiTone Tone(CollectionRunStatus status) => status switch
    {
        CollectionRunStatus.Pending => UiTone.Neutral,
        CollectionRunStatus.Running => UiTone.Redirect,
        CollectionRunStatus.Completed => UiTone.Success,
        CollectionRunStatus.Stopped => UiTone.Warning,
        CollectionRunStatus.Cancelled => UiTone.Neutral,
        _ => UiTone.Neutral,
    };

    public static UiTone Tone(RequestExecutionStatus status) => status switch
    {
        RequestExecutionStatus.Pending => UiTone.Neutral,
        RequestExecutionStatus.Sending => UiTone.Redirect,
        RequestExecutionStatus.Completed => UiTone.Success,
        RequestExecutionStatus.Failed => UiTone.Danger,
        RequestExecutionStatus.Cancelled => UiTone.Neutral,
        _ => UiTone.Neutral,
    };

    public static int IndexOf<T>(IReadOnlyList<T> list, T value)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(list[i], value)) return i;
        }
        return 0;
    }
}

/// <summary>展示格式辅助（耗时/大小等机器数据使用等宽 + tabular 呈现）。</summary>
public static class DisplayFormats
{
    public static string Duration(long? milliseconds) =>
        milliseconds.HasValue ? $"{milliseconds.Value} ms" : "—";

    public static string Size(long? bytes) =>
        bytes.HasValue ? ByteSizeFormatter.Format(bytes.Value) : "—";

    public static string MethodAndUrl(HttpMethod method, string url) => $"{method} {url}";

    public static string Hit(ExtractionHit hit) => hit.Ok
        ? $"已写入 {hit.Variable} = {hit.Value}"
        : $"{(string.IsNullOrWhiteSpace(hit.Variable) ? hit.Path : hit.Variable)}：{hit.Error}";
}
