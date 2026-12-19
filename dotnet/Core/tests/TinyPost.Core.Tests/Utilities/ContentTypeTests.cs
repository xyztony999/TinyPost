using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class ContentTypeTests
{
    [Fact]
    public void 文本和JSON进编辑器_PDF保留为二进制()
    {
        Assert.True(ContentTypeHelper.IsTextContentType(null));
        Assert.True(ContentTypeHelper.IsTextContentType("application/json; charset=utf-8"));
        Assert.True(ContentTypeHelper.IsTextContentType("text/html"));
        Assert.True(ContentTypeHelper.IsTextContentType("application/xml"));
        Assert.False(ContentTypeHelper.IsTextContentType("application/pdf"));
        Assert.False(ContentTypeHelper.IsTextContentType("application/octet-stream"));
    }

    [Fact]
    public void 给出扩展名和历史说明()
    {
        Assert.Equal("pdf", ContentTypeHelper.ExtensionForContentType("application/pdf"));
        Assert.Equal("png", ContentTypeHelper.ExtensionForContentType("image/png"));
        Assert.Equal("[二进制响应 application/pdf，12 字节]", ContentTypeHelper.BinaryHistoryNote("application/pdf", 12));
    }

    [Fact]
    public void 媒体类型与响应类型推断()
    {
        Assert.Equal("application/json", ContentTypeHelper.GetMediaType(" Application/JSON ; charset=utf-8"));
        Assert.Equal("", ContentTypeHelper.GetMediaType(null));
        Assert.Equal(ResponseBodyKind.Json, ContentTypeHelper.GetBodyKind("application/json"));
        Assert.Equal(ResponseBodyKind.Xml, ContentTypeHelper.GetBodyKind("application/xml"));
        Assert.Equal(ResponseBodyKind.Html, ContentTypeHelper.GetBodyKind("text/html"));
        Assert.Equal(ResponseBodyKind.Text, ContentTypeHelper.GetBodyKind(""));
        Assert.Equal(ResponseBodyKind.Binary, ContentTypeHelper.GetBodyKind("application/pdf"));
        Assert.Equal("svg", ContentTypeHelper.ExtensionForContentType("image/svg+xml"));
        Assert.Equal("webp", ContentTypeHelper.ExtensionForContentType("image/webp"));
        Assert.Equal("bin", ContentTypeHelper.ExtensionForContentType("application/x-unknown"));
    }
}
