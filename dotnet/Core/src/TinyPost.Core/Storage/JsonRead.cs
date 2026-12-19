using System.Globalization;
using System.Text.Json;

namespace TinyPost.Core.Storage;

/// <summary>与旧版 JavaScript 语义对齐的 JSON 读取辅助（缺失/null 视为空串、truthy 判定等）。</summary>
internal static class JsonRead
{
    /// <summary>JS `String(value ?? "")` 语义：缺失或 null 返回空串。</summary>
    public static string StrOrEmpty(JsonElement obj, string propertyName)
    {
        if (obj.ValueKind != JsonValueKind.Object) return "";
        if (!obj.TryGetProperty(propertyName, out var value)) return "";
        return JsString(value);
    }

    /// <summary>JS `String(value)` 语义（null/undefined 转空串）。</summary>
    public static string JsString(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null or JsonValueKind.Undefined => "",
            _ => value.GetRawText(),
        };
    }

    /// <summary>JS truthy 判定。</summary>
    public static bool IsTruthy(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => !string.IsNullOrEmpty(value.GetString()),
            JsonValueKind.Number => value.TryGetDouble(out var d) && d != 0 && !double.IsNaN(d),
            JsonValueKind.True => true,
            JsonValueKind.Array or JsonValueKind.Object => true,
            _ => false,
        };
    }

    /// <summary>判断属性是否存在且非 null。</summary>
    public static bool HasNonNull(JsonElement obj, string propertyName, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(propertyName, out value))
        {
            return value.ValueKind != JsonValueKind.Null && value.ValueKind != JsonValueKind.Undefined;
        }
        value = default;
        return false;
    }

    /// <summary>仅当属性为字符串时返回其值，否则返回 null。</summary>
    public static string? StringProperty(JsonElement obj, string propertyName)
    {
        if (obj.ValueKind == JsonValueKind.Object &&
            obj.TryGetProperty(propertyName, out var value) &&
            value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }
        return null;
    }

    /// <summary>判断属性值是否为 `false`（对应旧版 `row.x === false ? false : true`）。</summary>
    public static bool EnabledUnlessFalse(JsonElement obj, string propertyName = "enabled")
    {
        return !(obj.ValueKind == JsonValueKind.Object &&
                 obj.TryGetProperty(propertyName, out var value) &&
                 value.ValueKind == JsonValueKind.False);
    }

    /// <summary>解析 long，失败返回 null。</summary>
    public static long? LongValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var l)) return l;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var d) && double.IsFinite(d))
        {
            return (long)d;
        }
        if (value.ValueKind == JsonValueKind.String &&
            long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }
        return null;
    }

    /// <summary>解析 int，失败返回 null。</summary>
    public static int? IntValue(JsonElement value)
    {
        var l = LongValue(value);
        if (l == null) return null;
        if (l < int.MinValue || l > int.MaxValue) return null;
        return (int)l.Value;
    }
}
