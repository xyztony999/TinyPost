using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class VarsTests
{
    [Fact]
    public void 解析数组和对象两种变量JSON()
    {
        Assert.Equal(
            new[] { new VariableItem("baseUrl", "http://a") },
            VariablesCodec.ParseJson("[{\"key\":\"baseUrl\",\"value\":\"http://a\"}]").ToArray());
        Assert.Equal(
            new[] { new VariableItem("token", "abc") },
            VariablesCodec.ParseJson("{\"token\":\"abc\"}").ToArray());
        Assert.Empty(VariablesCodec.ParseJson("nope"));
        Assert.Empty(VariablesCodec.ParseJson("[]"));
    }

    [Fact]
    public void 替换变量_缺失时保留占位()
    {
        var map = VariableRenderer.ToMap(new[]
        {
            new VariableItem("baseUrl", "http://127.0.0.1"),
            new VariableItem("", "skip"),
            new VariableItem("empty", ""),
        });
        Assert.Equal(
            "http://127.0.0.1/{{missing}}/",
            VariableRenderer.Render("{{ baseUrl }}/{{missing}}/{{empty}}", map));
        Assert.Equal("", VariableRenderer.Render("", map));
        Assert.Equal("https://b", VariableRenderer.Render("https://{{k}}", new Dictionary<string, string> { ["k"] = "b" }));
        Assert.Equal("{{k}}", VariableRenderer.Render("{{k}}", new Dictionary<string, string>()));
    }

    [Fact]
    public void 序列化变量列表为数组()
    {
        var json = VariablesCodec.Serialize(new[]
        {
            new VariableItem("baseUrl", "http://127.0.0.1:8080"),
            new VariableItem("token", ""),
        });
        Assert.Equal("[{\"key\":\"baseUrl\",\"value\":\"http://127.0.0.1:8080\"},{\"key\":\"token\",\"value\":\"\"}]", json);
    }
}
