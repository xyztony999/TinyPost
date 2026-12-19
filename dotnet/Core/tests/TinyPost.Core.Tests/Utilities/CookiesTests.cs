using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class CookiesTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

    [Fact]
    public void 同名同路径覆盖_过期的丢掉_Secure不发给http()
    {
        var jar = CookieJarCodec.MergeSetCookies(
            CookieJarCodec.Empty(),
            new[]
            {
                new SetCookieEvent("https://example.com/login", "sid=old; Path=/"),
                new SetCookieEvent("https://example.com/login", "sid=new; Path=/; Secure"),
                new SetCookieEvent("https://example.com/login", "gone=1; Path=/; Max-Age=0"),
            },
            Now);
        Assert.Equal(new[] { "sid" }, jar.Items.Select(item => item.Name).ToArray());
        Assert.Equal("new", jar.Items[0].Value);
        Assert.Equal("sid=new", CookieJarCodec.BuildCookieHeader(jar, "https://example.com/api", Now));
        Assert.Equal("", CookieJarCodec.BuildCookieHeader(jar, "http://example.com/api", Now));
    }

    [Fact]
    public void 按Path匹配_Domain覆盖子域()
    {
        var jar = CookieJarCodec.MergeSetCookies(
            CookieJarCodec.Empty(),
            new[]
            {
                new SetCookieEvent("https://example.com/app/login", "a=1; Path=/admin"),
                new SetCookieEvent("https://example.com/app/login", "b=2; Domain=example.com; Path=/"),
            },
            Now);
        Assert.Equal("a=1; b=2", CookieJarCodec.BuildCookieHeader(jar, "https://example.com/admin/users", Now));
        Assert.Equal("b=2", CookieJarCodec.BuildCookieHeader(jar, "https://api.example.com/health", Now));
        Assert.Equal("", CookieJarCodec.BuildCookieHeader(jar, "https://other.test/admin", Now));
    }

    [Fact]
    public void 关闭开关后不再合并_损坏JSON回到空罐()
    {
        var off = CookieJarCodec.MergeSetCookies(
            new CookieJar(false, Array.Empty<StoredCookie>()),
            new[] { new SetCookieEvent("https://example.com/", "sid=1") },
            Now);
        Assert.Empty(off.Items);
        var parsed = CookieJarCodec.ParseJson("{");
        Assert.True(parsed.Enabled);
        Assert.Empty(parsed.Items);
    }

    [Fact]
    public void 解析与序列化往返_过期清理与MaxAge优先()
    {
        var raw = "{\"enabled\":true,\"items\":[{\"name\":\" sid \",\"value\":\"1\",\"domain\":\"Example.COM\",\"path\":\"/\",\"expires\":null,\"secure\":false,\"hostOnly\":true}]}";
        var jar = CookieJarCodec.ParseJson(raw);
        Assert.Single(jar.Items);
        Assert.Equal("sid", jar.Items[0].Name);
        Assert.Equal("example.com", jar.Items[0].Domain);
        Assert.Null(jar.Items[0].Expires);

        var merged = CookieJarCodec.ApplySetCookie(
            CookieJarCodec.Empty(),
            "k=v; Path=/; Max-Age=60; Expires=Thu, 01 Jan 1970 00:00:00 GMT",
            "https://example.com/",
            Now);
        Assert.Single(merged.Items);
        Assert.Equal(Now.AddSeconds(60).ToUnixTimeMilliseconds(), merged.Items[0].Expires);
        var serialized = CookieJarCodec.Serialize(merged);
        Assert.Contains("\"name\":\"k\"", serialized);
        Assert.Empty(CookieJarCodec.ParseJson(CookieJarCodec.Serialize(new CookieJar(true, new[] { new StoredCookie("  ", "1", "") }))).Items);
    }
}
