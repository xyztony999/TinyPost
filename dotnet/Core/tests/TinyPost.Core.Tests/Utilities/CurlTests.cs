using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class CurlTests
{
    [Fact]
    public void 解析方法_URL_请求头_body和续行()
    {
        var parsed = CurlParser.Parse("curl -X POST 'https://example.com/v1' \\\n  -H 'Accept: application/json' \\\n  -H \"X-Name: a\\\"b\" \\\n  --data-raw '{\"a\":1}'");
        Assert.Equal(HttpMethod.POST, parsed.Method);
        Assert.Equal("https://example.com/v1", parsed.Url);
        Assert.Equal(
            new[] { ("Accept", "application/json"), ("X-Name", "a\"b"), ("Content-Type", "application/x-www-form-urlencoded") },
            parsed.Headers.Select(header => (header.Key, header.Value)).ToArray());
        Assert.Equal("{\"a\":1}", parsed.Body);
        Assert.Equal(BodyMode.Raw, parsed.BodyMode);
    }

    [Fact]
    public void 支持url参数_单引号转义和F文件字段()
    {
        var parsed = CurlParser.Parse(
            "curl --url https://up.example/file -u 'ann:p'\\''w' -F 'title=hi' -F 'file=@\"C:/a b.txt\";type=text/plain;filename=b.txt'");
        Assert.Equal("https://up.example/file", parsed.Url);
        Assert.Equal(HttpMethod.POST, parsed.Method);
        Assert.Equal(AuthType.Basic, parsed.Auth.Type);
        Assert.Equal("ann", parsed.Auth.BasicUsername);
        Assert.Equal("p'w", parsed.Auth.BasicPassword);
        Assert.Equal(BodyMode.FormData, parsed.BodyMode);
        Assert.Equal(
            new[]
            {
                new FormField("title", FormFieldType.Text, "hi", null, null, true),
                new FormField("file", FormFieldType.File, "C:/a b.txt", "b.txt", "text/plain", true),
            },
            parsed.FormFields.ToArray());
    }

    [Fact]
    public void 无X的d默认为POST_G把数据放到查询串()
    {
        var posted = CurlParser.Parse("curl https://example.com -d a=1&b=two");
        Assert.Equal(HttpMethod.POST, posted.Method);
        Assert.Equal(BodyMode.UrlEncoded, posted.BodyMode);
        Assert.Equal(
            new[]
            {
                new UrlEncodedField("a", "1", true),
                new UrlEncodedField("b", "two", true),
            },
            posted.UrlEncodedFields.ToArray());

        var got = CurlParser.Parse("curl -G https://example.com/search -d q=tinypost");
        Assert.Equal(HttpMethod.GET, got.Method);
        Assert.Equal("https://example.com/search?q=tinypost", got.Url);
        Assert.Equal("", got.Body);
    }

    [Fact]
    public void dataUrlencode变成字段_JSON的dataRaw保持原文()
    {
        var encoded = CurlParser.Parse("curl https://example.com --data-urlencode 'user=a b'");
        Assert.Equal(BodyMode.UrlEncoded, encoded.BodyMode);
        Assert.Equal(new[] { new UrlEncodedField("user", "a b", true) }, encoded.UrlEncodedFields.ToArray());
        var json = CurlParser.Parse("curl https://example.com -H 'Content-Type: application/json' -d '{\"a\":1}'");
        Assert.Equal(BodyMode.Raw, json.BodyMode);
        Assert.Equal("{\"a\":1}", json.Body);
    }

    [Fact]
    public async Task 无效命令给出明确错误()
    {
        Assert.Contains("curl", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(CurlParser.Parse("wget https://example.com")))).Message);
        Assert.Contains("没有 URL", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(CurlParser.Parse("curl -X POST")))).Message);
        Assert.Contains("不能同时使用", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(CurlParser.Parse("curl https://example.com -d a=1 -F b=2")))).Message);
        Assert.Contains("不支持的 curl 参数", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(CurlParser.Parse("curl https://example.com --unknown")))).Message);
        Assert.Contains("单引号未闭合", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(CurlParser.Parse("curl 'https://example.com")))).Message);
    }

    [Fact]
    public void 导出替换后的请求_multipart使用F()
    {
        var curl = CurlBuilder.Build(new CurlExportInput
        {
            Method = HttpMethod.POST,
            Url = "https://example.com/up",
            Headers = new[]
            {
                new HeaderItem("Accept", "application/json"),
                new HeaderItem("Content-Type", "multipart/form-data; boundary=x"),
            },
            BodyMode = BodyMode.FormData,
            FormFields = new[]
            {
                new FormField("title", FormFieldType.Text, "a'b"),
                new FormField("file", FormFieldType.File, "D:\\a.txt", "a.txt", "text/plain"),
            },
        });
        Assert.Contains("curl -X POST 'https://example.com/up'", curl);
        Assert.Contains("-H 'Accept: application/json'", curl);
        Assert.DoesNotContain("multipart/form-data", curl);
        Assert.Contains("-F 'title=a'\\''b'", curl);
        Assert.Contains("-F 'file=@D:\\a.txt;filename=a.txt;type=text/plain'", curl);
    }

    [Fact]
    public void urlencoded导出为dataUrlencode并去掉ContentType()
    {
        var curl = CurlBuilder.Build(new CurlExportInput
        {
            Method = HttpMethod.POST,
            Url = "https://example.com/login",
            Headers = new[] { new HeaderItem("Content-Type", "application/x-www-form-urlencoded") },
            BodyMode = BodyMode.UrlEncoded,
            UrlEncodedFields = new[]
            {
                new UrlEncodedField("user", "a b"),
                new UrlEncodedField("pass", "x"),
            },
        });
        Assert.Contains("--data-urlencode 'user=a b'", curl);
        Assert.Contains("--data-urlencode 'pass=x'", curl);
        Assert.DoesNotContain("Content-Type", curl);
    }

    [Fact]
    public void GET不带body()
    {
        var curl = CurlBuilder.Build(new CurlExportInput
        {
            Method = HttpMethod.GET,
            Url = "https://example.com",
            Headers = Array.Empty<HeaderItem>(),
            Body = "ignored",
        });
        Assert.Equal("curl -X GET 'https://example.com'", curl);
    }
}
