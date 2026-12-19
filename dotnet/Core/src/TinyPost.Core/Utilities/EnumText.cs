using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>枚举与持久化字符串字面量的双向映射。</summary>
internal static class EnumText
{
    public static string ToText(AuthType value) => value switch
    {
        AuthType.None => "none",
        AuthType.Bearer => "bearer",
        AuthType.Basic => "basic",
        AuthType.ApiKey => "apikey",
        _ => "none",
    };

    public static AuthType? ParseAuthType(string? text) => text switch
    {
        "none" => AuthType.None,
        "bearer" => AuthType.Bearer,
        "basic" => AuthType.Basic,
        "apikey" => AuthType.ApiKey,
        _ => null,
    };

    public static string ToText(BodyMode value) => value switch
    {
        BodyMode.Raw => "raw",
        BodyMode.FormData => "form-data",
        BodyMode.UrlEncoded => "urlencoded",
        _ => "raw",
    };

    public static BodyMode? ParseBodyMode(string? text) => text switch
    {
        "raw" => BodyMode.Raw,
        "form-data" => BodyMode.FormData,
        "urlencoded" => BodyMode.UrlEncoded,
        _ => null,
    };

    public static string ToText(FormFieldType value) => value == FormFieldType.File ? "file" : "text";

    public static FormFieldType ParseFormFieldType(string? text) => text == "file" ? FormFieldType.File : FormFieldType.Text;

    public static string ToText(HttpMethod value) => value.ToString();

    public static HttpMethod? ParseHttpMethod(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return Enum.TryParse<HttpMethod>(text, ignoreCase: true, out var method) && Enum.IsDefined(method)
            ? method
            : null;
    }

    public static string ToText(ImportFormat value) => value switch
    {
        ImportFormat.PostmanV21 => "postman-v2.1",
        ImportFormat.PostmanEnvironment => "postman-environment",
        ImportFormat.Curl => "curl",
        ImportFormat.Portable => "portable",
        _ => "portable",
    };

    public static string ToText(ResponseBodyKind value) => value switch
    {
        ResponseBodyKind.Text => "text",
        ResponseBodyKind.Json => "json",
        ResponseBodyKind.Xml => "xml",
        ResponseBodyKind.Html => "html",
        ResponseBodyKind.Binary => "binary",
        _ => "text",
    };

    public static string ToText(EnvironmentStatus value) => value == EnvironmentStatus.Active ? "active" : "inactive";

    public static string ToText(RunEnabledFlag value) => value == RunEnabledFlag.Enabled ? "enabled" : "disabled";

    public static string ToText(HistoryStatus value) => value switch
    {
        HistoryStatus.Success => "success",
        HistoryStatus.ClientError => "client-error",
        HistoryStatus.ServerError => "server-error",
        HistoryStatus.Failed => "failed",
        _ => "failed",
    };

    public static string ToText(BackupAction value) => value == BackupAction.Backup ? "backup" : "restore";

    public static string ToText(RequestExecutionStatus value) => value switch
    {
        RequestExecutionStatus.Pending => "pending",
        RequestExecutionStatus.Sending => "sending",
        RequestExecutionStatus.Completed => "completed",
        RequestExecutionStatus.Failed => "failed",
        RequestExecutionStatus.Cancelled => "cancelled",
        _ => "pending",
    };

    public static string ToText(CollectionRunStatus value) => value switch
    {
        CollectionRunStatus.Pending => "pending",
        CollectionRunStatus.Running => "running",
        CollectionRunStatus.Completed => "completed",
        CollectionRunStatus.Stopped => "stopped",
        CollectionRunStatus.Cancelled => "cancelled",
        _ => "pending",
    };

    public static string ToText(RunStepStatus value) => value switch
    {
        RunStepStatus.Pending => "pending",
        RunStepStatus.Sending => "sending",
        RunStepStatus.Succeeded => "succeeded",
        RunStepStatus.Stopped => "stopped",
        RunStepStatus.Failed => "failed",
        RunStepStatus.Cancelled => "cancelled",
        _ => "pending",
    };
}
