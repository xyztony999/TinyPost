namespace TinyPost.Core.Abstractions;

/// <summary>文件对话框过滤器。</summary>
public sealed record FileDialogFilter(string Name, IReadOnlyList<string> Extensions);
