using System.Text.RegularExpressions;
using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>变量列表与 `{{var}}` 模板渲染（行为等价于旧版 vars.ts）。</summary>
public static class VariableRenderer
{
    private static readonly Regex VarRegex = new(@"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);

    /// <summary>将模板中已定义变量替换为值；未定义变量原样保留为 `{{key}}`；空模板原样返回。</summary>
    public static string Render(string? template, IReadOnlyDictionary<string, string> variables)
    {
        if (string.IsNullOrEmpty(template)) return template ?? "";
        return VarRegex.Replace(template, match =>
        {
            var key = match.Groups[1].Value.Trim();
            return variables.TryGetValue(key, out var value) ? value : "{{" + key + "}}";
        });
    }

    /// <summary>将变量列表转为映射：key trim、空 key 忽略、重复 key 后者覆盖。</summary>
    public static IReadOnlyDictionary<string, string> ToMap(IEnumerable<VariableItem>? variables)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (variables == null) return map;
        foreach (var item in variables)
        {
            if (item == null) continue;
            var key = (item.Key ?? "").Trim();
            if (key.Length == 0) continue;
            map[key] = item.Value ?? "";
        }
        return map;
    }
}
