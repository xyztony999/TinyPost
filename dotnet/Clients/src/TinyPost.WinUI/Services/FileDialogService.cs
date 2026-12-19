using Microsoft.UI.Xaml;
using TinyPost.Core.Abstractions;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace TinyPost.WinUI.Services;

/// <summary>WinUI 3 平台文件对话框实现（FileOpenPicker / FileSavePicker，绑定主窗口 HWND；取消返回 null）。</summary>
public sealed class FileDialogService : IFileDialogService
{
    private readonly Window _window;
    private nint _hwnd;

    public FileDialogService(Window window)
    {
        _window = window;
    }

    private nint Hwnd
    {
        get
        {
            if (_hwnd == 0) _hwnd = WindowNative.GetWindowHandle(_window);
            return _hwnd;
        }
    }

    public async Task<string?> OpenFileAsync(OpenFileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            };
            InitializeWithWindow.Initialize(picker, Hwnd);
            foreach (var extension in NormalizeOpenExtensions(options?.Filters))
            {
                picker.FileTypeFilter.Add(extension);
            }
            if (picker.FileTypeFilter.Count == 0) picker.FileTypeFilter.Add("*");
            var file = await picker.PickSingleFileAsync();
            return file?.Path;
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
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName = options?.SuggestedFileName ?? "",
            };
            InitializeWithWindow.Initialize(picker, Hwnd);
            var filters = options?.Filters;
            if (filters is not null && filters.Count > 0)
            {
                foreach (var filter in filters)
                {
                    var extensions = filter.Extensions
                        .Select(NormalizeExtension)
                        .Where(e => e.Length > 0)
                        .Distinct()
                        .ToList();
                    if (extensions.Count == 0 || filter.Name.Length == 0) continue;
                    picker.FileTypeChoices.Add(filter.Name, extensions);
                }
            }
            if (picker.FileTypeChoices.Count == 0)
            {
                picker.FileTypeChoices.Add("所有文件", new List<string> { "*" });
            }
            var file = await picker.PickSaveFileAsync();
            return file?.Path;
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> NormalizeOpenExtensions(IReadOnlyList<FileDialogFilter>? filters)
    {
        if (filters is null) yield break;
        foreach (var filter in filters)
        {
            foreach (var extension in filter.Extensions)
            {
                var normalized = NormalizeExtension(extension);
                if (normalized.Length > 0) yield return normalized;
            }
        }
    }

    private static string NormalizeExtension(string? extension)
    {
        var value = (extension ?? "").Trim();
        if (value.Length == 0) return "";
        if (value == "*") return "*";
        return value.StartsWith('.') ? value : "." + value;
    }
}
