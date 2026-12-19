using System.Text.Json;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class JsonPathTests
{
    private const string DataJson = "{\"a\":{\"b\":\"token\",\"items\":[{\"name\":\"first\"},{\"name\":\"second\"}]},\"list\":[1,{\"ok\":true}]}";

    private static string Eval(string expression)
    {
        using var doc = JsonDocument.Parse(DataJson);
        return JsonPathEvaluator.ValueToVariable(JsonPathEvaluator.Query(doc.RootElement, expression));
    }

    [Fact]
    public void 读取对象路径和数组下标()
    {
        Assert.Equal("token", Eval("$.a.b"));
        Assert.Equal("first", Eval("$.a.items[0].name"));
        Assert.Equal("true", Eval("$.list[1].ok"));
        Assert.Equal("token", Eval("$['a']['b']"));
        using var doc = JsonDocument.Parse(DataJson);
        var root = JsonPathEvaluator.Query(doc.RootElement, "$");
        Assert.True(root is JsonElement element && element.ValueKind == JsonValueKind.Object);
    }

    [Fact]
    public async Task 不支持的表达式给出明确错误()
    {
        static async Task<string> Message(string expr)
        {
            using var doc = JsonDocument.Parse(DataJson);
            var ex = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(JsonPathEvaluator.Query(doc.RootElement, expr)));
            return ex.Message;
        }

        Assert.Contains("必须以 $ 开头", await Message("a.b"));
        Assert.Contains("递归下降", await Message("$..a"));
        Assert.Contains("通配符", await Message("$.*"));
        Assert.Contains("过滤", await Message("$.a[?(@.b)]"));
        Assert.Contains("负数", await Message("$.a.items[-1]"));
        Assert.Contains("属性不存在", await Message("$.missing"));
        Assert.Contains("越界", await Message("$.list[9]"));
        Assert.Contains("非对象", await Message("$.a.b.c"));
    }

    [Fact]
    public void 成功取值并报告失败原因()
    {
        var hits = JsonPathEvaluator.ExtractByRules(
            DataJson,
            new[]
            {
                new ExtractRule("$.a.b", "token"),
                new ExtractRule("$.a.items[1].name", "second"),
                new ExtractRule("$.nope", "missing"),
                new ExtractRule("", "blank"),
                new ExtractRule("$.a.b", "off", Enabled: false),
            });
        Assert.Equal(
            new[]
            {
                new ExtractionHit("token", "$.a.b", true, "token", null),
                new ExtractionHit("second", "$.a.items[1].name", true, "second", null),
                new ExtractionHit("missing", "$.nope", false, null, "属性不存在：nope"),
                new ExtractionHit("blank", "", false, null, "JSONPath 为空"),
            },
            hits.ToArray());
    }

    [Fact]
    public void 非JSON不静默失败()
    {
        var hits = JsonPathEvaluator.ExtractByRules("not-json", new[] { new ExtractRule("$.a", "a") });
        Assert.False(hits[0].Ok);
        Assert.Equal("响应不是合法 JSON", hits[0].Error);
    }

    [Fact]
    public void 对象值序列化为JSON字符串()
    {
        var hits = JsonPathEvaluator.ExtractByRules("{\"user\":{\"id\":1}}", new[] { new ExtractRule("$.user", "user") });
        Assert.Equal("{\"id\":1}", hits[0].Value);
    }
}
