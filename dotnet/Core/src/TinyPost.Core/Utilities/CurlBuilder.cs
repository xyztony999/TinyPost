using System.Text;
using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>cURL 导出与 shell 单引号转义（等价 curl.ts 的 shellQuote / buildCurl）。</summary>
public static class CurlBuilder
{
    /// <summary>用单引号包裹并把单引号替换为 `'\''`。</summary>
    public static string ShellQuote(string? value)
    {
        return "'" + (value ?? "").Replace("'", "'\\''") + "'";
    }

    /// <summary>把请求定义导出为 curl 命令文本。</summary>
    public static string Build(CurlExportInput input)
    {
        input ??= new CurlExportInput();
        var method = input.Method.ToString().ToUpperInvariant();
        var skipBody = method == "GET" || method == "HEAD";
        var multipart = !skipBody && input.BodyMode == BodyMode.FormData;
        var urlencoded = !skipBody && input.BodyMode == BodyMode.UrlEncoded;
        var lines = new List<string> { $"curl -X {method} {ShellQuote(input.Url)}" };
        foreach (var header in input.Headers ?? Array.Empty<HeaderItem>())
        {
            if (header == null || !header.Enabled || string.IsNullOrWhiteSpace(header.Key)) continue;
            if ((multipart || urlencoded) && string.Equals(header.Key.Trim(), "content-type", StringComparison.OrdinalIgnoreCase)) continue;
            lines.Add($"-H {ShellQuote($"{header.Key}: {header.Value}")}");
        }
        if (multipart)
        {
            foreach (var field in input.FormFields ?? Array.Empty<FormField>())
            {
                if (field == null || !field.Enabled || string.IsNullOrWhiteSpace(field.Key)) continue;
                lines.Add($"-F {ShellQuote(FormatFormField(field))}");
            }
        }
        else if (urlencoded)
        {
            foreach (var field in input.UrlEncodedFields ?? Array.Empty<UrlEncodedField>())
            {
                if (field == null || !field.Enabled || string.IsNullOrWhiteSpace(field.Key)) continue;
                lines.Add($"--data-urlencode {ShellQuote($"{field.Key}={field.Value}")}");
            }
        }
        else if (!skipBody && !string.IsNullOrEmpty(input.Body))
        {
            lines.Add($"--data-raw {ShellQuote(input.Body)}");
        }
        return string.Join(" \\\n  ", lines);
    }

    private static string FormatFormField(FormField field)
    {
        if (field.Type == FormFieldType.File)
        {
            var parameters = new List<string>();
            if (!string.IsNullOrEmpty(field.FileName)) parameters.Add($"filename={field.FileName}");
            if (!string.IsNullOrEmpty(field.ContentType)) parameters.Add($"type={field.ContentType}");
            var suffix = parameters.Count > 0 ? ";" + string.Join(";", parameters) : "";
            return $"{field.Key}=@{field.Value}{suffix}";
        }
        return $"{field.Key}={field.Value}";
    }
}
