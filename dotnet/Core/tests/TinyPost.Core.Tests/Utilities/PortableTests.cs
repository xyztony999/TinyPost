using TinyPost.Core.Abstractions;
using TinyPost.Core.ImportExport;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class PortableTests
{
    [Fact]
    public void 校验集合()
    {
        var doc = PortableCodec.Parse(
            "{\"version\":1,\"kind\":\"tinypost.collection\",\"name\":\"演示\",\"requests\":[" +
            "{\"name\":\"登录\",\"method\":\"POST\",\"url\":\"{{baseUrl}}/login\",\"headers\":[{\"key\":\"Accept\",\"value\":\"application/json\"}]," +
            "\"body\":\"{}\",\"bodyMode\":\"form-data\",\"formFields\":[{\"key\":\"file\",\"type\":\"file\",\"value\":\"D:/a.txt\"}]," +
            "\"extractors\":[{\"path\":\"$.token\",\"variable\":\"token\"}]}]}");
        var parsed = Assert.IsType<ParsedPortableCollection>(doc);
        Assert.Equal("tinypost.collection", parsed.Data.Kind);
        Assert.Equal(BodyMode.FormData, parsed.Data.Requests[0].BodyMode);
        Assert.Equal(AuthType.None, parsed.Data.Requests[0].Auth.Type);
        Assert.Equal("D:/a.txt", parsed.Data.Requests[0].FormFields[0].Value);
        Assert.True(parsed.Data.Requests[0].RunEnabled);
    }

    [Fact]
    public void 旧文件没有参与运行字段时视为参与_显式关闭则保留()
    {
        var doc = PortableCodec.Parse(
            "{\"version\":1,\"kind\":\"tinypost.collection\",\"name\":\"演示\",\"requests\":[" +
            "{\"name\":\"开\",\"method\":\"GET\",\"url\":\"http://a\"}," +
            "{\"name\":\"关\",\"method\":\"GET\",\"url\":\"http://b\",\"runEnabled\":false}]}");
        var parsed = Assert.IsType<ParsedPortableCollection>(doc);
        Assert.Equal(new[] { true, false }, parsed.Data.Requests.Select(item => item.RunEnabled).ToArray());
    }

    [Fact]
    public void 校验环境()
    {
        var doc = PortableCodec.Parse(
            "{\"version\":1,\"kind\":\"tinypost.environment\",\"name\":\"本地\"," +
            "\"variables\":[{\"key\":\"baseUrl\",\"value\":\"http://127.0.0.1\"}]," +
            "\"tls\":{\"certPath\":\"c.pem\",\"keyPath\":\"k.pem\"}}");
        var parsed = Assert.IsType<ParsedPortableEnvironment>(doc);
        Assert.Equal(new[] { new VariableItem("baseUrl", "http://127.0.0.1") }, parsed.Data.Variables.ToArray());
        Assert.Equal("", parsed.Data.Tls.CaPath);
        Assert.True(parsed.Data.Cookies.Enabled);
    }

    [Fact]
    public async Task 拒绝缺版本_错误版本_错误kind和非法JSON()
    {
        var invalidJson = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(PortableCodec.Parse("{")));
        Assert.Equal(ErrorCodes.ImportPortableInvalidJson, invalidJson.Code);
        Assert.Contains("JSON", invalidJson.Message);

        var missingVersion = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            PortableCodec.Parse("{\"kind\":\"tinypost.collection\",\"name\":\"a\",\"requests\":[]}")));
        Assert.Equal(ErrorCodes.ImportPortableVersionMissing, missingVersion.Code);
        Assert.Contains("version", missingVersion.Message);

        var wrongVersion = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            PortableCodec.Parse("{\"version\":2,\"kind\":\"tinypost.collection\",\"name\":\"a\",\"requests\":[]}")));
        Assert.Equal(ErrorCodes.ImportPortableVersionUnsupported, wrongVersion.Code);
        Assert.Contains("不支持的文件版本", wrongVersion.Message);

        var wrongKind = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            PortableCodec.Parse("{\"version\":1,\"kind\":\"other\"}")));
        Assert.Equal(ErrorCodes.ImportPortableKindUnknown, wrongKind.Code);
        Assert.Contains("kind", wrongKind.Message);

        var missingUrl = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            PortableCodec.Parse("{\"version\":1,\"kind\":\"tinypost.collection\",\"name\":\"a\",\"requests\":[{\"name\":\"x\",\"method\":\"GET\"}]}")));
        Assert.Equal(ErrorCodes.ImportPortableFieldInvalid, missingUrl.Code);
        Assert.Contains("缺少 URL", missingUrl.Message);
    }

    [Fact]
    public void 校验便携备份结构与设置()
    {
        var doc = PortableCodec.Parse(
            "{\"version\":1,\"kind\":\"tinypost.backup\",\"collections\":[{\"name\":\"C\",\"requests\":[]}]," +
            "\"environments\":[{\"name\":\"E\",\"variables\":[{\"key\":\"a\",\"value\":\"1\"}],\"isActive\":true}]," +
            "\"settings\":{\"timeoutMs\":5000,\"insecure\":true,\"followRedirects\":false}}");
        var parsed = Assert.IsType<ParsedPortableBackup>(doc);
        Assert.Single(parsed.Data.Collections);
        Assert.True(parsed.Data.Environments[0].IsActive);
        Assert.Equal(5000, parsed.Data.Settings!.TimeoutMs);
        Assert.True(parsed.Data.Settings.Insecure);
        Assert.False(parsed.Data.Settings.FollowRedirects);

        var settingsError = Assert.Throws<TinyPostException>(() => PortableCodec.Parse(
            "{\"version\":1,\"kind\":\"tinypost.backup\",\"collections\":[],\"environments\":[],\"settings\":{\"timeoutMs\":500}}"));
        Assert.Equal(ErrorCodes.ImportPortableFieldInvalid, settingsError.Code);
        Assert.Contains("settings.timeoutMs 无效", settingsError.Message);
    }
}
