using System.Text.Json;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>环境 variables JSON 列编解码（数组或对象映射，损坏回退空列表）。</summary>
public static class VariablesCodec
{
    /// <summary>解析 variables JSON：支持 `[{key,value}]` 或 `{key:value}`；损坏/非数组回退 `[]`。</summary>
    public static IReadOnlyList<VariableItem> ParseJson(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return Array.Empty<VariableItem>();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                var result = new List<VariableItem>();
                foreach (var item in root.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    result.Add(new VariableItem(JsonRead.StrOrEmpty(item, "key"), JsonRead.StrOrEmpty(item, "value")));
                }
                return result;
            }
            if (root.ValueKind == JsonValueKind.Object)
            {
                var result = new List<VariableItem>();
                foreach (var prop in root.EnumerateObject())
                {
                    result.Add(new VariableItem(prop.Name, JsonRead.JsString(prop.Value)));
                }
                return result;
            }
        }
        catch (JsonException)
        {
            // 损坏回退空列表
        }
        return Array.Empty<VariableItem>();
    }

    /// <summary>序列化变量列表为 JSON 数组 `[{key,value}]`。</summary>
    public static string Serialize(IEnumerable<VariableItem> variables)
    {
        var list = variables?.Where(v => v != null).ToList() ?? new List<VariableItem>();
        return JsonCodec.Serialize(list);
    }
}
