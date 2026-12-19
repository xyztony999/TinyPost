namespace TinyPost.Core.Abstractions;

/// <summary>平台文件对话框端口（由双端壳实现注入；用户取消返回 null，不是错误）。</summary>
public interface IFileDialogService
{
    /// <summary>打开原生文件打开对话框，返回选中路径或 null。</summary>
    Task<string?> OpenFileAsync(OpenFileDialogOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>打开原生文件保存对话框，返回目标路径或 null（不自动写文件）。</summary>
    Task<string?> SaveFileAsync(SaveFileDialogOptions? options = null, CancellationToken cancellationToken = default);
}
