using TinyPost.Core.Abstractions;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class XmlTests
{
    [Fact]
    public void 缩进嵌套标签_短文本保持一行()
    {
        Assert.Equal(
            string.Join("\n", new[]
            {
                "<?xml version=\"1.0\"?>",
                "<root>",
                "  <child id=\"1\">hi</child>",
                "  <empty/>",
                "</root>",
            }),
            XmlFormatter.Format("<?xml version=\"1.0\"?><root><child id=\"1\">hi</child><empty/></root>"));
    }

    [Fact]
    public async Task 标签不匹配或未闭合时报错()
    {
        var mismatch = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(XmlFormatter.Format("<a></b>")));
        Assert.Equal(ErrorCodes.FormatXmlInvalid, mismatch.Code);
        Assert.Contains("标签不匹配", mismatch.Message);
        Assert.Contains("未闭合", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(XmlFormatter.Format("<a><b></b>")))).Message);
        Assert.Contains("引号未闭合", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(XmlFormatter.Format("<a title=\"oops></a>")))).Message);
        Assert.Contains("为空", (await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(XmlFormatter.Format("   ")))).Message);
    }

    [Fact]
    public void 识别看起来像XML的文本()
    {
        Assert.True(XmlFormatter.LooksLikeXml("  <root/>  "));
        Assert.False(XmlFormatter.LooksLikeXml("{\"a\":1}"));
    }
}
