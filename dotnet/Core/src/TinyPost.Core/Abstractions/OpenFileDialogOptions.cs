namespace TinyPost.Core.Abstractions;

/// <summary>打开文件对话框选项。</summary>
public sealed record OpenFileDialogOptions(string? Title = null, IReadOnlyList<FileDialogFilter>? Filters = null);
