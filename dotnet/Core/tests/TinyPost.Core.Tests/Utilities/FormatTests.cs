using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class FormatTests
{
    [Fact]
    public void 字节大小格式化()
    {
        Assert.Equal("0 B", ByteSizeFormatter.Format(-5));
        Assert.Equal("0 B", ByteSizeFormatter.Format(0));
        Assert.Equal("1023 B", ByteSizeFormatter.Format(1023));
        Assert.Equal("1.0 KB", ByteSizeFormatter.Format(1024));
        Assert.Equal("1.5 KB", ByteSizeFormatter.Format(1536));
        Assert.Equal("1.0 MB", ByteSizeFormatter.Format(1024 * 1024));
        Assert.Equal("1.2 MB", ByteSizeFormatter.Format((long)(1.2 * 1024 * 1024)));
    }

    [Fact]
    public void 响应正文展示_JSON缩进与XML格式化_失败回退原文()
    {
        var json = ResponseBodyFormatter.PresentBody("{\"a\":1}", pretty: true);
        Assert.Equal("json", json.Language);
        Assert.Equal("{\n  \"a\": 1\n}", json.Text);
        Assert.Null(json.Error);

        var invalidJson = ResponseBodyFormatter.PresentBody("{not-json}", pretty: true);
        Assert.Equal("text", invalidJson.Language);
        Assert.Equal("{not-json}", invalidJson.Text);

        var xml = ResponseBodyFormatter.PresentBody("<a><b>1</b></a>", pretty: true);
        Assert.Equal("xml", xml.Language);
        Assert.Equal("<a>\n  <b>1</b>\n</a>", xml.Text);

        var badXml = ResponseBodyFormatter.PresentBody("<a><b></a>", pretty: true);
        Assert.Equal("xml", badXml.Language);
        Assert.Equal("<a><b></a>", badXml.Text);
        Assert.NotNull(badXml.Error);
        Assert.Contains("XML", badXml.Error);

        var raw = ResponseBodyFormatter.PresentBody("<a><b>1</b></a>", pretty: false);
        Assert.Equal("<a><b>1</b></a>", raw.Text);
        Assert.Equal("xml", raw.Language);
        Assert.True(ResponseBodyFormatter.LooksLikeJson("  [1]  "));
        Assert.False(ResponseBodyFormatter.LooksLikeJson("plain"));
    }

    [Fact]
    public void 文本搜索与偏移定位()
    {
        var spans = TextSearch.FindSpans("banana", "AN");
        Assert.Equal(new[] { new TextSpan(1, 3), new TextSpan(3, 5) }, spans.ToArray());
        Assert.Empty(TextSearch.FindSpans("abc", ""));
        Assert.Equal(new TextPos(1, 2), TextSearch.IndexToPos("ab\ncd", 5));
        Assert.Equal(new TextPos(0, 0), TextSearch.IndexToPos("ab\ncd", -3));
        Assert.Equal(new TextPos(1, 2), TextSearch.IndexToPos("ab\ncd", 99));
    }

    [Fact]
    public void 默认路径遵循平台约定()
    {
        Assert.EndsWith(Path.Combine("tinypost"), AppPaths.GetDefaultDataDirectory());
        Assert.EndsWith(Path.Combine("tinypost", "tinypost.db"), AppPaths.GetDefaultDatabasePath());
    }

    [Fact]
    public void 数据目录可由环境变量覆盖()
    {
        var previous = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryOverrideEnvVar);
        var overrideDir = Path.Combine(Path.GetTempPath(), "tinypost-path-override-test");
        try
        {
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryOverrideEnvVar, overrideDir);
            Assert.Equal(Path.GetFullPath(overrideDir), AppPaths.GetDefaultDataDirectory());
            Assert.Equal(Path.Combine(Path.GetFullPath(overrideDir), "tinypost.db"), AppPaths.GetDefaultDatabasePath());
        }
        finally
        {
            Environment.SetEnvironmentVariable(AppPaths.DataDirectoryOverrideEnvVar, previous);
        }
    }
}
