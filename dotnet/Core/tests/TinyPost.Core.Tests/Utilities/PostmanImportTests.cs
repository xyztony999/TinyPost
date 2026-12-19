using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class PostmanImportTests
{
    [Fact]
    public void 导入嵌套请求_认证和变量()
    {
        var result = PostmanParser.ParseCollection(
            "{\"info\":{\"name\":\"Demo\",\"schema\":\"https://schema.getpostman.com/json/collection/v2.1.0/collection.json\"}," +
            "\"auth\":{\"type\":\"bearer\",\"bearer\":[{\"key\":\"token\",\"value\":\"{{token}}\"}]}," +
            "\"variable\":[{\"key\":\"baseUrl\",\"value\":\"http://localhost\"}]," +
            "\"item\":[{\"name\":\"用户\",\"item\":[{\"name\":\"登录\",\"request\":{\"method\":\"post\"," +
            "\"header\":[{\"key\":\"Accept\",\"value\":\"application/json\"},{\"key\":\"X-Skip\",\"value\":\"0\",\"disabled\":true}]," +
            "\"body\":{\"mode\":\"raw\",\"raw\":\"{\\\"a\\\":1}\"},\"url\":\"{{baseUrl}}/login\"}}]}]}");
        Assert.Equal("Demo", result.CollectionName);
        Assert.Equal(new[] { new VariableItem("baseUrl", "http://localhost") }, result.Variables.ToArray());
        var request = result.Requests[0];
        Assert.Equal("用户 / 登录", request.Name);
        Assert.Equal(HttpMethod.POST, request.Method);
        Assert.Equal("{{baseUrl}}/login", request.Url);
        Assert.Equal("{\"a\":1}", request.Body);
        Assert.Equal(AuthType.Bearer, request.Auth.Type);
        Assert.Equal("{{token}}", request.Auth.BearerToken);
        Assert.False(request.Headers[1].Enabled);
        Assert.Equal(BodyMode.Raw, request.BodyMode);
    }

    [Fact]
    public void 导入urlencoded和formdata_文件路径留空()
    {
        var result = PostmanParser.ParseCollection(
            "{\"info\":{\"name\":\"表单\",\"schema\":\"https://schema.getpostman.com/json/collection/v2.1.0/collection.json\"}," +
            "\"item\":[{\"name\":\"登录\",\"request\":{\"method\":\"POST\",\"body\":{\"mode\":\"urlencoded\"," +
            "\"urlencoded\":[{\"key\":\"user\",\"value\":\"ann\"},{\"key\":\"skip\",\"value\":\"x\",\"disabled\":true}]}," +
            "\"url\":\"http://127.0.0.1/login\"}},{\"name\":\"上传\",\"request\":{\"method\":\"POST\"," +
            "\"body\":{\"mode\":\"formdata\",\"formdata\":[{\"key\":\"note\",\"type\":\"text\",\"value\":\"hi\"}," +
            "{\"key\":\"file\",\"type\":\"file\",\"src\":\"/tmp/a.txt\"}]},\"url\":\"http://127.0.0.1/upload\"}}]}");
        Assert.Equal(BodyMode.UrlEncoded, result.Requests[0].BodyMode);
        Assert.Equal("", result.Requests[0].Body);
        Assert.Equal(
            new[]
            {
                new UrlEncodedField("user", "ann", true),
                new UrlEncodedField("skip", "x", false),
            },
            result.Requests[0].UrlEncodedFields.ToArray());
        Assert.Equal(BodyMode.FormData, result.Requests[1].BodyMode);
        Assert.Equal(
            new[]
            {
                new FormField("note", FormFieldType.Text, "hi", null, null, true),
                new FormField("file", FormFieldType.File, "", null, null, true),
            },
            result.Requests[1].FormFields.ToArray());
    }

    [Fact]
    public async Task 拒绝环境和空集合()
    {
        var envError = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            PostmanParser.ParseCollection(
                "{\"info\":{\"schema\":\"https://schema.getpostman.com/json/collection/v2.1.0/environment.json\"}}")));
        Assert.Contains("Environment", envError.Message);
        var emptyError = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            PostmanParser.ParseCollection("{\"info\":{\"name\":\"空\"},\"item\":[]}")));
        Assert.Contains("没有可导入的请求", emptyError.Message);
    }

    [Fact]
    public void 读取环境values_并跳过未启用项()
    {
        var result = PostmanParser.ParseEnvironment(
            "{\"name\":\"本地\",\"values\":[{\"key\":\"baseUrl\",\"value\":\"http://127.0.0.1\",\"enabled\":true}," +
            "{\"key\":\"token\",\"value\":\"secret\",\"enabled\":false},{\"key\":\"empty\",\"value\":\"\"}]}");
        Assert.Equal("本地", result.Name);
        Assert.Equal(
            new[]
            {
                new VariableItem("baseUrl", "http://127.0.0.1"),
                new VariableItem("empty", ""),
            },
            result.Variables.ToArray());
    }

    [Fact]
    public async Task 拒绝集合文件()
    {
        var ex = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            PostmanParser.ParseEnvironment(
                "{\"info\":{\"schema\":\"https://schema.getpostman.com/json/collection/v2.1.0/collection.json\"},\"item\":[]}")));
        Assert.Contains("Collection", ex.Message);
    }

    [Fact]
    public void 解析URL对象与apikey_basic认证()
    {
        var result = PostmanParser.ParseCollection(
            "{\"info\":{\"name\":\"C\"},\"item\":[{\"name\":\"R\",\"request\":{\"method\":\"PUT\"," +
            "\"auth\":{\"type\":\"apikey\",\"apikey\":[{\"key\":\"key\",\"value\":\"X-Key\"},{\"key\":\"value\",\"value\":\"v\"}]}," +
            "\"url\":{\"protocol\":\"https\",\"host\":[\"api\",\"example\",\"com\"],\"path\":[\"v1\",\"users\"]," +
            "\"query\":[{\"key\":\"page\",\"value\":\"1\"},{\"key\":\"skip\",\"value\":\"x\",\"disabled\":true}]}}}]}");
        var request = result.Requests[0];
        Assert.Equal(HttpMethod.PUT, request.Method);
        Assert.Equal("https://api.example.com/v1/users?page=1", request.Url);
        Assert.Equal(AuthType.ApiKey, request.Auth.Type);
        Assert.Equal("X-Key", request.Auth.ApiKeyKey);
        Assert.Equal("v", request.Auth.ApiKeyValue);
    }
}
