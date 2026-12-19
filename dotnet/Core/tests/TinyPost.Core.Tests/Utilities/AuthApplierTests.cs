using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class AuthApplierTests
{
    [Fact]
    public void Bearer_Basic_ApiKey覆盖同名头()
    {
        var vars = new Dictionary<string, string> { ["token"] = "t-1", ["user"] = "ann", ["pass"] = "p" };
        var bearer = AuthApplier.Apply(
            new[] { new HeaderItem("Authorization", "old"), new HeaderItem("Accept", "*/*") },
            new AuthConfig { Type = AuthType.Bearer, BearerToken = "{{token}}" },
            vars);
        Assert.Contains(bearer, h => h.Key == "Authorization" && h.Value == "Bearer t-1");
        Assert.DoesNotContain(bearer, h => h.Value == "old");
        Assert.Contains(bearer, h => h.Key == "Accept");

        var basic = AuthApplier.Apply(
            Array.Empty<HeaderItem>(),
            new AuthConfig { Type = AuthType.Basic, BasicUsername = "{{user}}", BasicPassword = "{{pass}}" },
            vars);
        var expected = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("ann:p"));
        Assert.Contains(basic, h => h.Key == "Authorization" && h.Value == "Basic " + expected);

        var apiKey = AuthApplier.Apply(
            new[] { new HeaderItem("x-api-key", "old") },
            new AuthConfig { Type = AuthType.ApiKey, ApiKeyKey = "", ApiKeyValue = "secret" },
            vars);
        Assert.Contains(apiKey, h => h.Key == "X-API-Key" && h.Value == "secret");
        Assert.DoesNotContain(apiKey, h => h.Value == "old");

        var none = AuthApplier.Apply(new[] { new HeaderItem("Accept", "*/*") }, new AuthConfig(), vars);
        Assert.Single(none);
    }

    [Fact]
    public void 解析authJSON容错()
    {
        var parsed = AuthApplier.ParseJson("{\"type\":\"bearer\",\"bearerToken\":\"t\"}");
        Assert.Equal(AuthType.Bearer, parsed.Type);
        Assert.Equal("t", parsed.BearerToken);
        Assert.Empty(AuthApplier.Serialize(new AuthConfig { Type = AuthType.None }).Replace("{", "").Replace("}", "").Replace("\"type\":\"none\"", ""));
        Assert.Equal("{\"type\":\"none\"}", AuthApplier.Serialize(new AuthConfig()));
        Assert.Equal(AuthType.None, AuthApplier.ParseJson("{").Type);
        Assert.Equal(AuthType.None, AuthApplier.ParseJson("{}").Type);
    }
}
