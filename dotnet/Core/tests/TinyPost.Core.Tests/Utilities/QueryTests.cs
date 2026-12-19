using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class QueryTests
{
    [Fact]
    public void 拆分hash和查询串()
    {
        Assert.Equal(
            new SplitUrlResult("https://example.com/a", "q=1", "#top"),
            QueryBuilder.SplitUrl("https://example.com/a?q=1#top"));
        Assert.Equal(new SplitUrlResult("https://example.com/a", "", ""), QueryBuilder.SplitUrl("https://example.com/a"));
    }

    [Fact]
    public void 编码普通值_保留变量占位()
    {
        var url = QueryBuilder.BuildUrl("https://example.com/a#top", new[]
        {
            new QueryItem("q", "a b", true),
            new QueryItem("token", "{{token}}", true),
            new QueryItem("off", "x", false),
        });
        Assert.Equal("https://example.com/a?q=a%20b&token={{token}}#top", url);
    }

    [Fact]
    public void 从URL回填时保留已禁用的参数()
    {
        var merged = QueryBuilder.MergeQueryFromUrl("https://example.com?q=1", new[]
        {
            new QueryItem("q", "old", true),
            new QueryItem("off", "x", false),
        });
        Assert.Equal(
            new[]
            {
                ("q", "1", true),
                ("off", "x", false),
                ("", "", true),
            },
            merged.Select(item => (item.Key, item.Value, item.Enabled)).ToArray());
    }

    [Fact]
    public void 解析和序列化查询JSON()
    {
        Assert.Null(QueryBuilder.ParseQueryJson(""));
        Assert.Null(QueryBuilder.ParseQueryJson("[]"));
        var items = QueryBuilder.ParseQueryJson("[{\"key\":\"a\",\"value\":\"b\",\"enabled\":false}]");
        Assert.NotNull(items);
        Assert.Equal("a", items![0].Key);
        Assert.Equal("b", items[0].Value);
        Assert.False(items[0].Enabled);
        Assert.Contains("\"key\":\"a\"", QueryBuilder.SerializeQuery(QueryBuilder.QueryFromUrl("https://example.com?a=b")));
    }

    [Fact]
    public void 解析查询串与末尾空行()
    {
        Assert.Equal(
            new[]
            {
                new QueryItem("a", "1", true),
                new QueryItem("b", "x y", true),
                new QueryItem("empty", "", true),
                new QueryItem("raw", "", true),
            },
            QueryBuilder.ParseQuery("a=1&b=x+y&empty=&raw").ToArray());
        Assert.Equal(new[] { new QueryItem("", "", true) }, QueryBuilder.QueryFromUrl("https://example.com").ToArray());
        Assert.Equal(
            new[]
            {
                new QueryItem("a", "1", true),
                new QueryItem("", "", true),
            },
            QueryBuilder.QueryFromUrl("https://example.com?a=1").ToArray());
        var serialized = QueryBuilder.SerializeQuery(new[]
        {
            new QueryItem("a", "1"),
            new QueryItem("b", "x y"),
            new QueryItem("", "", true),
        });
        Assert.Contains("\"key\":\"a\"", serialized);
        Assert.Contains("\"key\":\"b\"", serialized);
        Assert.DoesNotContain("\"key\":\"\"", serialized);
    }
}
