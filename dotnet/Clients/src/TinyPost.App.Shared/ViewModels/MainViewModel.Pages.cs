using System.Reflection;
using CommunityToolkit.Mvvm.Input;
using TinyPost.App.Shared.Display;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>应用内页面：工作台（请求调试）/ 设置 / 关于。</summary>
public enum AppPage
{
    Workspace = 0,
    Settings = 1,
    About = 2,
}

/// <summary>P-06 设置页 / P-07 关于页的导航、版本信息与设置步进命令。</summary>
public sealed partial class MainViewModel
{
    private AppPage _currentPage = AppPage.Workspace;
    private readonly string _appVersion = ResolveAppVersion();
    private readonly string _databasePathDisplay = AppPaths.GetDefaultDatabasePath();

    private void InitializePages()
    {
        OpenSettingsCommand = new RelayCommand(() => NavigateTo(AppPage.Settings));
        OpenAboutCommand = new RelayCommand(() => NavigateTo(AppPage.About));
        BackToWorkspaceCommand = new RelayCommand(() => NavigateTo(AppPage.Workspace));
        CopyRepositoryUrlCommand = new AsyncRelayCommand(CopyRepositoryUrlAsync);
        DecreaseTimeoutCommand = new RelayCommand(() => StepTimeout(-1));
        IncreaseTimeoutCommand = new RelayCommand(() => StepTimeout(+1));
    }

    public AppPage CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (!SetProperty(ref _currentPage, value)) return;
            OnPropertyChanged(nameof(IsWorkspacePage));
            OnPropertyChanged(nameof(IsSettingsPage));
            OnPropertyChanged(nameof(IsAboutPage));
        }
    }

    public bool IsWorkspacePage => _currentPage == AppPage.Workspace;

    public bool IsSettingsPage => _currentPage == AppPage.Settings;

    public bool IsAboutPage => _currentPage == AppPage.About;

    public string AppVersion => _appVersion;

    public string AppVersionDisplay => $"版本 {_appVersion}";

    public string DatabasePathDisplay => _databasePathDisplay;

    public string RepositoryUrl => "https://github.com/xyztony999/TinyPost";

    public IRelayCommand OpenSettingsCommand { get; private set; } = null!;

    public IRelayCommand OpenAboutCommand { get; private set; } = null!;

    public IRelayCommand BackToWorkspaceCommand { get; private set; } = null!;

    public IAsyncRelayCommand CopyRepositoryUrlCommand { get; private set; } = null!;

    public IRelayCommand DecreaseTimeoutCommand { get; private set; } = null!;

    public IRelayCommand IncreaseTimeoutCommand { get; private set; } = null!;

    public void NavigateTo(AppPage page)
    {
        if (Modal != ActiveModal.None) return;
        CurrentPage = page;
    }

    private void StepTimeout(int delta)
    {
        UpdateTimeoutSecondsFromUi(Math.Clamp(TimeoutSeconds + delta, 1, 300));
    }

    /// <summary>把设置页超时输入框文本（1–300）写入设置；非法文本则重通知当前值以复位显示。</summary>
    public void ApplyTimeoutText(string? text)
    {
        if (int.TryParse((text ?? "").Trim(), out var seconds))
        {
            UpdateTimeoutSecondsFromUi(Math.Clamp(seconds, 1, 300));
        }
        OnPropertyChanged(nameof(TimeoutSeconds));
    }

    private async Task CopyRepositoryUrlAsync()
    {
        try
        {
            await _clipboard.SetTextAsync(RepositoryUrl);
            ShowToast("已复制项目链接", UiTone.Success);
        }
        catch
        {
            ShowToast("复制失败，请手动复制项目地址", UiTone.Danger);
        }
    }

    private static string ResolveAppVersion()
    {
        var assembly = typeof(MainViewModel).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+');
            return plus > 0 ? informational[..plus] : informational;
        }
        var version = assembly.GetName().Version;
        return version is null ? "0.0.0" : $"{version.Major}.{version.Minor}.{version.Build}";
    }
}
