using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class UrlEncodedTests
{
    [Fact]
    public void 把空格编成加号_并覆盖ContentType()
    {
        Assert.Equal(
            "user=a+b&n=1",
            UrlEncodedBuilder.Encode(new[]
            {
                new UrlEncodedField("user", "a b"),
                new UrlEncodedField("n", "1"),
            }));
        var headers = UrlEncodedBuilder.ApplyContentType(new[]
        {
            new HeaderItem("Accept", "application/json"),
            new HeaderItem("Content-Type", "text/plain"),
        });
        Assert.Equal(2, headers.Count);
        Assert.Contains(headers, h => h.Key == "Accept" && h.Value == "application/json");
        Assert.Contains(headers, h => h.Key == "Content-Type" && h.Value == "application/x-www-form-urlencoded");
        Assert.DoesNotContain(headers, h => h.Key == "Content-Type" && h.Value == "text/plain");
    }

    [Fact]
    public void 只把key等于value正文还原成字段()
    {
        Assert.Equal(
            new[]
            {
                new UrlEncodedField("a", "1", true),
                new UrlEncodedField("b", "hello world", true),
            },
            UrlEncodedBuilder.ParseBody("a=1&b=hello+world")!.ToArray());
        Assert.Null(UrlEncodedBuilder.ParseBody("{\"a\":1}"));
        Assert.Null(UrlEncodedBuilder.ParseBody("plain"));
        Assert.Null(UrlEncodedBuilder.ParseBody(""));
        Assert.Null(UrlEncodedBuilder.ParseBody("a=1\nb=2"));
    }
}
