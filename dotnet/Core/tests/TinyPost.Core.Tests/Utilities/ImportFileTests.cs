using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class ImportFileTests
{
    [Fact]
    public async Task 按内容区分TinyPost_Postman集合和环境()
    {
        await using var ctx = await TestCore.CreateAsync();
        var env = await ctx.Core.ImportExport.ParseImportJsonAsync(
            "{\"version\":1,\"kind\":\"tinypost.environment\",\"name\":\"本地\",\"variables\":[{\"key\":\"baseUrl\",\"value\":\"http://a\"}]}");
        var parsedEnv = Assert.IsType<ParsedPortableEnvironment>(env);
        Assert.Equal(ImportFormat.Portable, parsedEnv.Format);

        var postmanEnv = await ctx.Core.ImportExport.ParseImportJsonAsync(
            "{\"name\":\"Dev\",\"values\":[{\"key\":\"baseUrl\",\"value\":\"http://a\",\"enabled\":true}]}");
        var parsedPostmanEnv = Assert.IsType<ParsedPostmanEnvironment>(postmanEnv);
        Assert.Equal(ImportFormat.PostmanEnvironment, parsedPostmanEnv.Format);

        var postmanCollection = await ctx.Core.ImportExport.ParseImportJsonAsync(
            "{\"info\":{\"name\":\"C\",\"schema\":\"https://schema.getpostman.com/json/collection/v2.1.0/collection.json\"}," +
            "\"item\":[{\"name\":\"Ping\",\"request\":{\"method\":\"GET\",\"url\":\"http://a\"}}]}");
        var parsedCollection = Assert.IsType<ParsedPostmanCollection>(postmanCollection);
        Assert.Equal(ImportFormat.PostmanV21, parsedCollection.Format);
    }

    [Fact]
    public async Task TinyPost文件版本不对时失败()
    {
        await using var ctx = await TestCore.CreateAsync();
        var ex = await Assert.ThrowsAnyAsync<TinyPostException>(() =>
            ctx.Core.ImportExport.ParseImportJsonAsync("{\"version\":9,\"kind\":\"tinypost.collection\"}"));
        Assert.Equal(ErrorCodes.ImportPortableVersionUnsupported, ex.Code);
        Assert.Contains("版本", ex.Message);
    }

    [Fact]
    public async Task 非法JSON与非对象文件报错()
    {
        await using var ctx = await TestCore.CreateAsync();
        var badJson = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.ImportExport.ParseImportJsonAsync("{"));
        Assert.Equal(ErrorCodes.ImportInvalidJson, badJson.Code);
        var array = await Assert.ThrowsAnyAsync<TinyPostException>(() => ctx.Core.ImportExport.ParseImportJsonAsync("[]"));
        Assert.Equal(ErrorCodes.ImportUnrecognized, array.Code);
    }
}
