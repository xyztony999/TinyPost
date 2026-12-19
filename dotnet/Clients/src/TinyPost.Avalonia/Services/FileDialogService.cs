using Avalonia.Controls;
using Avalonia.Platform.Storage;
using TinyPost.Core.Abstractions;
using CoreFileDialogFilter = TinyPost.Core.Abstractions.FileDialogFilter;

namespace TinyPost.Avalonia.Services;

/// <summary>Avalonia 平台文件对话框实现（StorageProvider；取消返回 null）。</summary>
public sealed class FileDialogService : IFileDialogService
{
    private readonly Window _window;

    public FileDialogService(Window window)
    {
        _window = window;
    }

    public async Task<string?> OpenFileAsync(OpenFileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var files = await _window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = options?.Title,
                AllowMultiple = false,
                FileTypeFilter = BuildTypes(options?.Filters),
            });
            return files.Count > 0 ? files[0].TryGetLocalPath() : null;
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> SaveFileAsync(SaveFileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var file = await _window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = options?.Title,
                SuggestedFileName = options?.SuggestedFileName,
                FileTypeChoices = BuildTypes(options?.Filters),
                ShowOverwritePrompt = true,
            });
            return file?.TryGetLocalPath();
        }
        catch
        {
            return null;
        }
    }

    private static IReadOnlyList<FilePickerFileType>? BuildTypes(IReadOnlyList<CoreFileDialogFilter>? filters)
    {
        if (filters is null || filters.Count == 0) return null;
        var types = new List<FilePickerFileType>();
        foreach (var filter in filters)
        {
            var patterns = new List<string>();
            foreach (var extension in filter.Extensions)
            {
                var value = (extension ?? "").Trim();
                if (value.Length == 0) continue;
                if (value == "*")
                {
                    patterns.Add("*");
                }
                else
                {
                    var ext = value.StartsWith('.') ? value : "." + value;
                    patterns.Add("*" + ext);
                }
            }
            if (patterns.Count == 0 || string.IsNullOrWhiteSpace(filter.Name)) continue;
            types.Add(new FilePickerFileType(filter.Name) { Patterns = patterns });
        }
        return types.Count > 0 ? types : null;
    }
}
