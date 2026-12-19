using System.Text.Json;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class RequestMetaTests
{
    [Fact]
    public void 往返保存multipart字段和提取规则_并丢掉空行()
    {
        var raw = RequestMetaCodec.Serialize(new RequestMeta
        {
            BodyMode = BodyMode.FormData,
            FormFields = new[]
            {
                new FormField("note", FormFieldType.Text, "hi", null, null, true),
                new FormField("", FormFieldType.Text, "", null, null, true),
                new FormField("file", FormFieldType.File, "D:/a.txt", "a.txt", null, true),
            },
            UrlEncodedFields = new[]
            {
                new UrlEncodedField("user", "ann", true),
                new UrlEncodedField("", "", true),
            },
            Extractors = new[]
            {
                new ExtractRule("$.token", "token", true),
                new ExtractRule("", "", true),
            },
            RunEnabled = true,
        });
        var parsed = RequestMetaCodec.Parse(raw);
        Assert.Equal(BodyMode.FormData, parsed.BodyMode);
        Assert.Equal(
            new[]
            {
                new FormField("note", FormFieldType.Text, "hi", null, null, true),
                new FormField("file", FormFieldType.File, "D:/a.txt", "a.txt", null, true),
            },
            parsed.FormFields.ToArray());
        Assert.Equal(new[] { new UrlEncodedField("user", "ann", true) }, parsed.UrlEncodedFields.ToArray());
        Assert.Equal(new[] { new ExtractRule("$.token", "token", true) }, parsed.Extractors.ToArray());
        Assert.True(parsed.RunEnabled);
    }

    [Fact]
    public void 损坏或空数据回到raw()
    {
        var empty = RequestMetaCodec.Parse("");
        Assert.Equal(BodyMode.Raw, empty.BodyMode);
        Assert.Empty(empty.FormFields);
        Assert.Empty(empty.UrlEncodedFields);
        Assert.Empty(empty.Extractors);
        Assert.True(empty.RunEnabled);
        var broken = RequestMetaCodec.Parse("{");
        Assert.Equal(BodyMode.Raw, broken.BodyMode);
        Assert.Empty(broken.FormFields);
    }

    [Fact]
    public void 缺省runEnabled时参与运行_显式关闭后保持关闭()
    {
        Assert.True(RequestMetaCodec.Parse("{\"bodyMode\":\"raw\"}").RunEnabled);
        Assert.True(RequestMetaCodec.Parse("{}").RunEnabled);
        var raw = RequestMetaCodec.Serialize(new RequestMeta { RunEnabled = false });
        using var doc = JsonDocument.Parse(raw);
        Assert.False(doc.RootElement.GetProperty("runEnabled").GetBoolean());
        Assert.False(RequestMetaCodec.Parse(raw).RunEnabled);
    }
}
