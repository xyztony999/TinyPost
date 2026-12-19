using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Storage;

/// <summary>持久化 JSON 列与便携备份的序列化选项（camelCase、省略 null、宽松转义、枚举字面量）。</summary>
internal static class JsonCodec
{
    /// <summary>紧凑 JSON 选项。</summary>
    public static readonly JsonSerializerOptions Options = Create(indented: false);

    /// <summary>2 空格缩进 JSON 选项（便携 JSON 导出）。</summary>
    public static readonly JsonSerializerOptions IndentedOptions = Create(indented: true);

    private static JsonSerializerOptions Create(bool indented)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = null,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = indented,
        };
        options.Converters.Add(new MappedEnumConverterFactory());
        return options;
    }

    /// <summary>序列化对象为 camelCase JSON。</summary>
    public static string Serialize<T>(T value, bool indented = false)
    {
        var json = JsonSerializer.Serialize(value, indented ? IndentedOptions : Options);
        return indented ? json.Replace("\r\n", "\n") : json;
    }
}

/// <summary>按持久化字符串字面量读写枚举的转换器工厂。</summary>
internal sealed class MappedEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeToConvert == typeof(AuthType))
        {
            return new MappedEnumConverter<AuthType>(EnumText.ToText, s => EnumText.ParseAuthType(s));
        }
        if (typeToConvert == typeof(BodyMode))
        {
            return new MappedEnumConverter<BodyMode>(EnumText.ToText, s => EnumText.ParseBodyMode(s));
        }
        if (typeToConvert == typeof(FormFieldType))
        {
            return new MappedEnumConverter<FormFieldType>(EnumText.ToText, s => EnumText.ParseFormFieldType(s));
        }
        if (typeToConvert == typeof(HttpMethod))
        {
            return new MappedEnumConverter<HttpMethod>(EnumText.ToText, s => EnumText.ParseHttpMethod(s));
        }
        if (typeToConvert == typeof(ImportFormat))
        {
            return new MappedEnumConverter<ImportFormat>(EnumText.ToText, s => s switch
            {
                "postman-v2.1" => ImportFormat.PostmanV21,
                "postman-environment" => ImportFormat.PostmanEnvironment,
                "curl" => ImportFormat.Curl,
                "portable" => ImportFormat.Portable,
                _ => null,
            });
        }
        if (typeToConvert == typeof(ResponseBodyKind))
        {
            return new MappedEnumConverter<ResponseBodyKind>(EnumText.ToText, s => s switch
            {
                "text" => ResponseBodyKind.Text,
                "json" => ResponseBodyKind.Json,
                "xml" => ResponseBodyKind.Xml,
                "html" => ResponseBodyKind.Html,
                "binary" => ResponseBodyKind.Binary,
                _ => null,
            });
        }
        if (typeToConvert == typeof(EnvironmentStatus))
        {
            return new MappedEnumConverter<EnvironmentStatus>(EnumText.ToText, s => s switch
            {
                "active" => EnvironmentStatus.Active,
                "inactive" => EnvironmentStatus.Inactive,
                _ => null,
            });
        }
        if (typeToConvert == typeof(RunEnabledFlag))
        {
            return new MappedEnumConverter<RunEnabledFlag>(EnumText.ToText, s => s == "enabled"
                ? RunEnabledFlag.Enabled
                : s == "disabled" ? RunEnabledFlag.Disabled : null);
        }
        if (typeToConvert == typeof(HistoryStatus))
        {
            return new MappedEnumConverter<HistoryStatus>(EnumText.ToText, s => s switch
            {
                "success" => HistoryStatus.Success,
                "client-error" => HistoryStatus.ClientError,
                "server-error" => HistoryStatus.ServerError,
                "failed" => HistoryStatus.Failed,
                _ => null,
            });
        }
        if (typeToConvert == typeof(BackupAction))
        {
            return new MappedEnumConverter<BackupAction>(EnumText.ToText, s => s switch
            {
                "backup" => BackupAction.Backup,
                "restore" => BackupAction.Restore,
                _ => null,
            });
        }
        if (typeToConvert == typeof(RequestExecutionStatus))
        {
            return new MappedEnumConverter<RequestExecutionStatus>(EnumText.ToText, s => s switch
            {
                "pending" => RequestExecutionStatus.Pending,
                "sending" => RequestExecutionStatus.Sending,
                "completed" => RequestExecutionStatus.Completed,
                "failed" => RequestExecutionStatus.Failed,
                "cancelled" => RequestExecutionStatus.Cancelled,
                _ => null,
            });
        }
        if (typeToConvert == typeof(CollectionRunStatus))
        {
            return new MappedEnumConverter<CollectionRunStatus>(EnumText.ToText, s => s switch
            {
                "pending" => CollectionRunStatus.Pending,
                "running" => CollectionRunStatus.Running,
                "completed" => CollectionRunStatus.Completed,
                "stopped" => CollectionRunStatus.Stopped,
                "cancelled" => CollectionRunStatus.Cancelled,
                _ => null,
            });
        }
        if (typeToConvert == typeof(RunStepStatus))
        {
            return new MappedEnumConverter<RunStepStatus>(EnumText.ToText, s => s switch
            {
                "pending" => RunStepStatus.Pending,
                "sending" => RunStepStatus.Sending,
                "succeeded" => RunStepStatus.Succeeded,
                "stopped" => RunStepStatus.Stopped,
                "failed" => RunStepStatus.Failed,
                "cancelled" => RunStepStatus.Cancelled,
                _ => null,
            });
        }
        return new MappedEnumConverter<AuthType>(EnumText.ToText, s => EnumText.ParseAuthType(s));
    }
}

/// <summary>泛型枚举文本转换器。</summary>
internal sealed class MappedEnumConverter<T> : JsonConverter<T>
    where T : struct, Enum
{
    private readonly Func<T, string> _write;
    private readonly Func<string, T?> _read;

    public MappedEnumConverter(Func<T, string> write, Func<string, T?> read)
    {
        _write = write;
        _read = read;
    }

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString() ?? "";
            var parsed = _read(text);
            if (parsed.HasValue) return parsed.Value;
        }
        throw new JsonException("无效的枚举值");
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(_write(value));
    }
}
