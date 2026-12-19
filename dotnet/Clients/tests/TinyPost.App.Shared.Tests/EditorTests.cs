using TinyPost.App.Shared.ViewModels;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Xunit;

namespace TinyPost.App.Shared.Tests;

public sealed class EditorTests
{
    [Fact]
    public void Editor_UrlAndQueryRowsStayInSync()
    {
        var editor = new RequestEditorViewModel();
        editor.Url = "https://api.example.test/v1/items?a=1&b=hello%20world#top";
        var items = editor.QueryRows.Where(r => !r.IsEmpty).ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("a", items[0].Key);
        Assert.Equal("1", items[0].Value);
        Assert.Equal("b", items[1].Key);
        Assert.Equal("hello world", items[1].Value);
        Assert.True(editor.QueryRows[^1].IsEmpty);

        // 通过参数行修改 URL（A-17）
        editor.QueryRows[0].Value = "2";
        Assert.Equal("https://api.example.test/v1/items?a=2&b=hello%20world#top", editor.Url);

        // 追加新参数
        var last = editor.QueryRows[^1];
        last.Key = "c";
        last.Value = "{{token}}";
        Assert.Equal(4, editor.QueryRows.Count);
        Assert.True(editor.QueryRows[^1].IsEmpty);
        Assert.Contains("c={{token}}", editor.Url);

        // 禁用参数不进入 URL
        editor.QueryRows[0].Enabled = false;
        Assert.DoesNotContain("a=2", editor.Url);
        Assert.Contains("b=hello%20world", editor.Url);

        // 删除参数行
        editor.QueryRows[1].RemoveCommand.Execute(null);
        Assert.DoesNotContain("b=", editor.Url);
        Assert.Contains("c={{token}}", editor.Url);

        // 在 URL 中输入 query 时保留被禁用且不在 URL 中的 key
        editor.Url = "https://api.example.test/v1/items?d=4";
        Assert.Contains(editor.QueryRows, r => r.Key == "a" && !r.Enabled);
        Assert.Contains(editor.QueryRows, r => r.Key == "d" && r.Value == "4");
    }

    [Fact]
    public void Editor_TrailingRowsAndBuildDefinition()
    {
        var editor = new RequestEditorViewModel();
        editor.Method = HttpMethod.POST;
        Assert.False(editor.IsBodyDisabled);
        editor.Method = HttpMethod.GET;
        Assert.True(editor.IsBodyDisabled);
        editor.Method = HttpMethod.POST;

        editor.HeaderRows[0].Key = "X-Trace";
        editor.HeaderRows[0].Value = "{{trace}}";
        Assert.Equal(2, editor.HeaderRows.Count);
        Assert.True(editor.HeaderRows[^1].IsEmpty);

        editor.BodyMode = BodyMode.FormData;
        Assert.True(editor.IsFormDataBody);
        var field = editor.FormFieldRows[^1];
        field.Key = "file";
        field.Type = FormFieldType.File;
        field.Value = "/tmp/a.txt";
        field.FileName = "a.txt";
        field.ContentType = "text/plain";
        Assert.Equal(2, editor.FormFieldRows.Count);

        editor.BodyMode = BodyMode.UrlEncoded;
        var encoded = editor.UrlEncodedRows[^1];
        encoded.Key = "user";
        encoded.Value = "tiny";
        Assert.Equal(2, editor.UrlEncodedRows.Count);

        editor.AuthType = AuthType.ApiKey;
        editor.ApiKeyKey = "X-API-Key";
        editor.ApiKeyValue = "{{token}}";
        editor.RunEnabled = false;

        editor.ExtractorRows[0].Path = "$.data.token";
        editor.ExtractorRows[0].Variable = "token";

        var definition = editor.BuildDefinition();
        Assert.Equal(HttpMethod.POST, definition.Method);
        Assert.Contains(definition.Headers, h => h.Key == "X-Trace" && h.Value == "{{trace}}");
        Assert.Single(definition.Headers);
        Assert.Equal(BodyMode.UrlEncoded, definition.Meta.BodyMode);
        Assert.Single(definition.Meta.FormFields);
        Assert.Equal("file", definition.Meta.FormFields[0].Key);
        Assert.Equal(FormFieldType.File, definition.Meta.FormFields[0].Type);
        Assert.Equal("a.txt", definition.Meta.FormFields[0].FileName);
        Assert.Single(definition.Meta.UrlEncodedFields);
        Assert.Equal(AuthType.ApiKey, definition.Auth.Type);
        Assert.Equal("X-API-Key", definition.Auth.ApiKeyKey);
        Assert.Equal("{{token}}", definition.Auth.ApiKeyValue);
        Assert.False(definition.Meta.RunEnabled);
        Assert.Single(definition.Meta.Extractors);
        Assert.Equal("$.data.token", definition.Meta.Extractors[0].Path);
        Assert.Equal("token", definition.Meta.Extractors[0].Variable);
    }

    [Fact]
    public void Editor_ExtractionPreviewRecomputesFromResponse()
    {
        var editor = new RequestEditorViewModel();
        editor.SetPreviewResponse("{\"data\":{\"token\":\"abc\"}}", isBinary: false);
        editor.ExtractorRows[0].Path = "$.data.token";
        editor.ExtractorRows[0].Variable = "token";
        Assert.True(editor.HasExtractionPreview);
        Assert.Contains("已写入 token = abc", editor.ExtractionPreviewText);

        editor.ExtractorRows[0].Path = "$.data.missing";
        Assert.Contains("属性不存在", editor.ExtractionPreviewText);

        editor.SetPreviewResponse(null, isBinary: false);
        Assert.False(editor.HasExtractionPreview);
        Assert.Equal("", editor.ExtractionPreviewText);
    }

    [Fact]
    public void Editor_LoadFromCurlPreservesExtractorsAndRunEnabled()
    {
        var editor = new RequestEditorViewModel();
        editor.ExtractorRows[0].Path = "$.token";
        editor.ExtractorRows[0].Variable = "token";
        editor.RunEnabled = false;

        var parsed = CurlParser.Parse("curl -k -X POST 'https://example.test/api?x=1' -H 'Content-Type: application/json' -H 'X-A: b' -d '{\"a\":1}'");
        editor.LoadFromCurl(parsed);

        Assert.Equal(HttpMethod.POST, editor.Method);
        Assert.Equal("https://example.test/api?x=1", editor.Url);
        Assert.Equal("{\"a\":1}", editor.Body);
        Assert.Equal(BodyMode.Raw, editor.BodyMode);
        Assert.Contains(editor.HeaderRows, h => h.Key == "X-A" && h.Value == "b");
        Assert.Equal(RequestEditorViewModel.BodyTab, editor.SelectedTabIndex);
        Assert.Single(editor.ExtractorRows, r => !r.IsEmpty);
        Assert.Equal("$.token", editor.ExtractorRows[0].Path);
        Assert.False(editor.RunEnabled);
    }

    [Fact]
    public async Task AsyncRelayCommand_DisablesItselfWhileRunning()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var command = new CommunityToolkit.Mvvm.Input.AsyncRelayCommand(async () => await gate.Task);
        Assert.True(command.CanExecute(null));
        var running = command.ExecuteAsync(null);
        Assert.False(command.CanExecute(null));
        gate.SetResult(true);
        await running;
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public async Task Editor_FormDataFilePickerCancelDoesNotChangeDraft()
    {
        var dialog = new FakeFileDialogService();
        var editor = new RequestEditorViewModel(async () =>
        {
            var options = new TinyPost.Core.Abstractions.OpenFileDialogOptions("选择文件", null);
            return await dialog.OpenFileAsync(options);
        });
        editor.BodyMode = BodyMode.FormData;
        var row = editor.FormFieldRows[^1];
        row.Key = "file";
        row.Type = FormFieldType.File;

        // 取消对话框
        await row.PickFileCommand.ExecuteAsync(null);
        Assert.Equal("", row.Value);
        Assert.Equal("", row.FileName);

        // 选择文件
        dialog.OpenResults.Enqueue("/tmp/report.pdf");
        await row.PickFileCommand.ExecuteAsync(null);
        Assert.Equal("/tmp/report.pdf", row.Value);
        Assert.Equal("report.pdf", row.FileName);
        Assert.Equal(FormFieldType.File, row.Type);
    }
}
