namespace TinyPost.Core.Abstractions;

/// <summary>保存文件对话框选项。</summary>
public sealed record SaveFileDialogOptions(
    string? Title = null,
    string? SuggestedFileName = null,
    IReadOnlyList<FileDialogFilter>? Filters = null);
