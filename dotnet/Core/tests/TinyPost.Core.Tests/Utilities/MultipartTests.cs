using System.Text;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.Core.Tests.Utilities;

public class MultipartTests
{
    private static int IndexOfBytes(byte[] haystack, byte[] needle, int from)
    {
        for (var i = from; i <= haystack.Length - needle.Length; i++)
        {
            var ok = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    ok = false;
                    break;
                }
            }
            if (ok) return i;
        }
        return -1;
    }

    [Fact]
    public void 组装文本字段和二进制文件()
    {
        var binary = new byte[] { 0, 255, 10, 13 };
        var built = MultipartBuilder.Build(
            new[]
            {
                new MultipartPart("title", Encoding.UTF8.GetBytes("你好")),
                new MultipartPart("file\"1", binary, "a.bin", "application/octet-stream"),
            },
            "BOUND");
        var text = Encoding.UTF8.GetString(built.Body);
        Assert.Equal("multipart/form-data; boundary=BOUND", built.ContentType);
        Assert.Contains("Content-Disposition: form-data; name=\"title\"", text);
        Assert.Contains("你好", text);
        Assert.Contains("name=\"file%221\"; filename=\"a.bin\"", text);
        Assert.Contains("Content-Type: application/octet-stream", text);
        Assert.EndsWith("--BOUND--\r\n", text);

        var marker = Encoding.UTF8.GetBytes("\r\n\r\n");
        var fileHeader = IndexOfBytes(built.Body, Encoding.UTF8.GetBytes("filename=\"a.bin\""), 0);
        Assert.True(fileHeader > 0);
        var headerEnd = IndexOfBytes(built.Body, marker, fileHeader);
        Assert.True(headerEnd > 0);
        var fileBytes = built.Body[(headerEnd + marker.Length)..(headerEnd + marker.Length + binary.Length)];
        Assert.Equal(binary, fileBytes);
    }

    [Fact]
    public async Task 内容含boundary时拒绝固定boundary()
    {
        var ex = await Assert.ThrowsAnyAsync<TinyPostException>(() => Task.FromResult(
            MultipartBuilder.Build(new[] { new MultipartPart("a", Encoding.UTF8.GetBytes("xxBOUNDyy")) }, "BOUND")));
        Assert.Equal(ErrorCodes.RequestMultipartBoundaryConflict, ex.Code);
        Assert.Contains("boundary", ex.Message);
    }

    [Fact]
    public void 覆盖用户手写的ContentType保留boundary()
    {
        var headers = MultipartBuilder.ApplyContentType(
            new[]
            {
                new HeaderItem("Accept", "application/json"),
                new HeaderItem("content-type", "multipart/form-data"),
                new HeaderItem("Content-Type", "text/plain"),
            },
            "multipart/form-data; boundary=BOUND");
        Assert.Contains(headers, header => header.Key == "Accept" && header.Value == "application/json");
        Assert.Contains(headers, header => header.Key == "Content-Type" && header.Value == "multipart/form-data; boundary=BOUND");
        Assert.DoesNotContain(headers, header => header.Key == "content-type");
    }

    [Fact]
    public void 随机boundary与空字段名校验()
    {
        var built = MultipartBuilder.Build(new[] { new MultipartPart("a", Encoding.UTF8.GetBytes("x")) });
        Assert.StartsWith("TinyPost", built.Boundary);
        Assert.Equal(32, built.Boundary.Length);
        var ex = Assert.Throws<TinyPostException>(() => MultipartBuilder.Build(new[] { new MultipartPart("", Array.Empty<byte>()) }));
        Assert.Equal(ErrorCodes.RequestMultipartFieldNameEmpty, ex.Code);
    }
}
