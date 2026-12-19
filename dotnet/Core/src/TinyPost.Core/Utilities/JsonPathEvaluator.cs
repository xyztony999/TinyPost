using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>JSONPath 子集求值与提取规则执行（等价 jsonpath.ts）。</summary>
public static class JsonPathEvaluator
{
    /// <summary>求值 JSONPath 表达式（支持 $、.property、['key']/["key"]、[index]）。</summary>
    public static object? Query(object? data, string? expression)
    {
        var original = expression ?? "";
        var expr = original.Trim();
        if (!expr.StartsWith('$'))
        {
            throw new TinyPostException(ErrorCodes.JsonPathBadStart, $"JSONPath 必须以 $ 开头：{original}");
        }
        if (expr.Contains("..", StringComparison.Ordinal)) throw Unsupported("不支持递归下降 ..");
        if (expr.Contains('*')) throw Unsupported("不支持通配符 *");
        if (expr.Contains('?') || expr.Contains('@') || expr.Contains('(')) throw Unsupported("不支持过滤表达式");

        var index = 1;
        var current = data;
        if (expr == "$") return data;

        while (index < expr.Length)
        {
            var ch = expr[index];
            if (ch == '.')
            {
                index += 1;
                if (index >= expr.Length) throw Unsupported("JSONPath 在 . 之后意外结束");
                if (expr[index] == '[') continue;
                if (!IsPropertyStart(expr[index])) throw Unsupported($"无法解析的片段：{expr[index..]}");
                var start = index;
                index += 1;
                while (index < expr.Length && IsPropertyPart(expr[index])) index += 1;
                var key = expr[start..index];
                current = ReadProperty(current, key, $".{key}");
                continue;
            }
            if (ch == '[')
            {
                var end = expr.IndexOf(']', index);
                if (end < 0) throw Unsupported("JSONPath 缺少 ]");
                var inner = expr[(index + 1)..end].Trim();
                if (inner.Length == 0) throw Unsupported("JSONPath 下标为空");
                if (inner.Contains(',')) throw Unsupported("不支持多个下标");
                if (inner.Contains(':')) throw Unsupported("不支持切片");
                if (inner.StartsWith('-')) throw Unsupported("不支持负数下标");
                if (IsArrayIndex(inner))
                {
                    if (!long.TryParse(inner, NumberStyles.None, CultureInfo.InvariantCulture, out var idx))
                    {
                        throw new TinyPostException(ErrorCodes.JsonPathIndexOutOfRange, $"数组下标越界：[{inner}]");
                    }
                    current = ReadIndex(current, idx);
                }
                else if (inner.Length >= 2 &&
                         ((inner.StartsWith('\'') && inner.EndsWith('\'')) ||
                          (inner.StartsWith('"') && inner.EndsWith('"'))))
                {
                    var key = inner[1..^1];
                    if (key.Contains(inner[0])) throw Unsupported("不支持带转义的引号键");
                    current = ReadProperty(current, key, $"['{key}']");
                }
                else
                {
                    throw Unsupported($"仅支持数组下标或引号键，无法解析：{inner}");
                }
                index = end + 1;
                continue;
            }
            throw Unsupported($"无法解析的片段：{expr[index..]}");
        }
        return current;
    }

    /// <summary>把 JSON 值转成变量字符串：string 原样、number/boolean 字符串化、null→"null"、对象/数组→JSON。</summary>
    public static string ValueToVariable(object? value)
    {
        if (value == null) return "null";
        if (value is JsonElement element)
        {
            return element.ValueKind switch
            {
                JsonValueKind.String => element.GetString() ?? "",
                JsonValueKind.Number => element.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null or JsonValueKind.Undefined => "null",
                _ => JsonSerializer.Serialize(element, JsonCodec.Options),
            };
        }
        if (value is string s) return s;
        if (value is bool b) return b ? "true" : "false";
        if (value is byte or sbyte or short or ushort or int or uint or long or ulong)
        {
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }
        if (value is float or double or decimal)
        {
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }
        return JsonSerializer.Serialize(value, JsonCodec.Options);
    }

    /// <summary>按规则从响应体提取并写入变量字符串；失败原因写入 <see cref="ExtractionHit.Error"/>，不抛出业务异常。</summary>
    public static IReadOnlyList<ExtractionHit> ExtractByRules(string? body, IReadOnlyList<ExtractRule>? rules)
    {
        var active = (rules ?? Array.Empty<ExtractRule>())
            .Where(rule => rule != null && rule.Enabled && (!string.IsNullOrWhiteSpace(rule.Path) || !string.IsNullOrWhiteSpace(rule.Variable)))
            .ToList();

        JsonDocument? doc = null;
        string? parseError = null;
        try
        {
            if (body == null)
            {
                parseError = "响应不是合法 JSON";
            }
            else
            {
                try
                {
                    doc = JsonDocument.Parse(body);
                }
                catch (JsonException)
                {
                    parseError = "响应不是合法 JSON";
                }
            }

            var hits = new List<ExtractionHit>();
            foreach (var rule in active)
            {
                var path = (rule.Path ?? "").Trim();
                var variable = (rule.Variable ?? "").Trim();
                if (variable.Length == 0)
                {
                    hits.Add(new ExtractionHit(variable, path, false, null, "变量名为空"));
                    continue;
                }
                if (path.Length == 0)
                {
                    hits.Add(new ExtractionHit(variable, path, false, null, "JSONPath 为空"));
                    continue;
                }
                if (parseError != null || doc == null)
                {
                    hits.Add(new ExtractionHit(variable, path, false, null, parseError ?? "响应不是合法 JSON"));
                    continue;
                }
                try
                {
                    var value = Query(doc.RootElement, path);
                    hits.Add(new ExtractionHit(variable, path, true, ValueToVariable(value), null));
                }
                catch (TinyPostException ex)
                {
                    hits.Add(new ExtractionHit(variable, path, false, null, ex.Message));
                }
            }
            return hits;
        }
        finally
        {
            doc?.Dispose();
        }
    }

    private static TinyPostException Unsupported(string detail) =>
        new(ErrorCodes.JsonPathUnsupportedSyntax, $"JSONPath 语法不支持或无法解析：{detail}");

    private static bool IsPropertyStart(char c) =>
        (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_';

    private static bool IsPropertyPart(char c) =>
        IsPropertyStart(c) || (c >= '0' && c <= '9') || c == '$';

    private static bool IsArrayIndex(string inner)
    {
        if (inner == "0") return true;
        if (inner.Length == 0 || inner[0] < '1' || inner[0] > '9') return false;
        for (var i = 1; i < inner.Length; i++)
        {
            if (inner[i] < '0' || inner[i] > '9') return false;
        }
        return true;
    }

    private static object? ReadProperty(object? current, string key, string display)
    {
        if (current is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                if (!element.TryGetProperty(key, out var value))
                {
                    throw new TinyPostException(ErrorCodes.JsonPathPropertyNotFound, $"属性不存在：{key}");
                }
                return value;
            }
            throw new TinyPostException(ErrorCodes.JsonPathNotObject, $"路径 {display} 作用在非对象值上");
        }
        if (current == null)
        {
            throw new TinyPostException(ErrorCodes.JsonPathNotObject, $"路径 {display} 作用在非对象值上");
        }
        if (current is string || current is IEnumerable)
        {
            throw new TinyPostException(ErrorCodes.JsonPathNotObject, $"路径 {display} 作用在非对象值上");
        }
        if (current is IDictionary dictionary)
        {
            if (!dictionary.Contains(key))
            {
                throw new TinyPostException(ErrorCodes.JsonPathPropertyNotFound, $"属性不存在：{key}");
            }
            return dictionary[key];
        }
        var type = current.GetType();
        var property = type.GetProperty(key, BindingFlags.Public | BindingFlags.Instance);
        if (property != null) return property.GetValue(current);
        var field = type.GetField(key, BindingFlags.Public | BindingFlags.Instance);
        if (field != null) return field.GetValue(current);
        throw new TinyPostException(ErrorCodes.JsonPathPropertyNotFound, $"属性不存在：{key}");
    }

    private static object? ReadIndex(object? current, long index)
    {
        if (current is JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Array)
            {
                throw new TinyPostException(ErrorCodes.JsonPathNotArray, $"下标 [{index}] 作用在非数组值上");
            }
            var length = element.GetArrayLength();
            if (index < 0 || index >= length)
            {
                throw new TinyPostException(ErrorCodes.JsonPathIndexOutOfRange, $"数组下标越界：[{index}]");
            }
            return element[(int)index];
        }
        if (current is IEnumerable enumerable && current is not string && current is not IDictionary)
        {
            var items = enumerable.Cast<object?>().ToList();
            if (index < 0 || index >= items.Count)
            {
                throw new TinyPostException(ErrorCodes.JsonPathIndexOutOfRange, $"数组下标越界：[{index}]");
            }
            return items[(int)index];
        }
        throw new TinyPostException(ErrorCodes.JsonPathNotArray, $"下标 [{index}] 作用在非数组值上");
    }
}
