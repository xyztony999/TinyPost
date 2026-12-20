using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyPost.App.Shared.Display;
using TinyPost.App.Shared.Platform;
using TinyPost.Core;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

public enum SidebarTab
{
    Collections = 0,
    History = 1,
}

public enum ActiveModal
{
    None,
    EnvEditor,
    CurlImport,
    Extract,
    Confirm,
    Prompt,
}

/// <summary>
/// 主窗口共享表现层：单窗口多区块 + 侧栏 Tab + 编辑器五 Tab + 模态框（P-01~P-05）。
/// 双端壳绑定同一 ViewModel，保证行为、文案、确认规则与快捷键一致。
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly ITinyPostCore _core;
    private readonly IFileDialogService _fileDialog;
    private readonly IClipboardService _clipboard;
    private readonly List<IRelayCommand> _guardedCommands = new();

    private readonly Dictionary<long, string> _tlsPassphrases = new();
    private readonly List<EnvironmentInfo> _environments = new();
    private readonly List<CollectionInfo> _collections = new();
    private readonly List<SavedRequest> _savedRequests = new();
    private readonly List<HistoryEntry> _history = new();
    private readonly HashSet<long> _expandedCollectionIds = new();

    private AppSettings _settings = AppSettings.Default;
    private long? _selectedRequestId;
    private long? _selectedHistoryId;

    private ActiveModal _modal = ActiveModal.None;
    private int _selectedSidebarTabIndex;
    private int _selectedEnvironmentIndex = -1;
    private string _sidebarSearch = "";
    private int _timeoutSeconds = 60;
    private bool _followRedirects = true;
    private bool _insecure;
    private bool _isInitialized;
    private string _startupError = "";
    private bool _initializing;

    private bool _isSending;
    private bool _isRunRunning;
    private bool _isRestoring;
    private bool _isMutating;
    private bool _savingSettings;
    private bool _switchingEnvironment;
    private CancellationTokenSource? _sendCts;
    private CancellationTokenSource? _runCts;
    private bool _suppressEnvSelection;
    private bool _suppressSettingsSave;
    private bool _modalBusy;

    private string _toastMessage = "";
    private UiTone _toastTone = UiTone.Neutral;
    private bool _isToastVisible;
    private int _toastVersion;

    private string _activeTlsSummary = "";
    private TaskCompletionSource<bool>? _confirmTcs;
    private TaskCompletionSource<PromptDialogResult?>? _promptTcs;

    public MainViewModel(ITinyPostCore core, IFileDialogService fileDialog, IClipboardService clipboard)
    {
        _core = core ?? throw new ArgumentNullException(nameof(core));
        _fileDialog = fileDialog ?? throw new ArgumentNullException(nameof(fileDialog));
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));

        Editor = new RequestEditorViewModel(PickFormFilePathAsync);
        Response = new ResponseViewModel();
        RunPanel = new RunPanelViewModel();
        EnvEditor = new EnvEditorViewModel(
            SaveEnvironmentAsync,
            DeleteEnvironmentAsync,
            ExportEnvironmentAsync,
            CloseModal,
            PickCertAsync,
            PickKeyAsync,
            PickCaAsync);
        CurlImport = new CurlImportViewModel(_ => SubmitCurlImportAsync(), CloseModal);
        ExtractDialog = new ExtractDialogViewModel(_ => SubmitExtractAsync(), CloseModal);
        Confirm = new ConfirmDialogViewModel(() => ResolveConfirm(true), () => ResolveConfirm(false));
        Prompt = new PromptDialogViewModel(ConfirmPrompt, CancelPrompt);

        Editor.RunEnabledChangedByUser += OnEditorRunEnabledChangedByUser;
        Response.PropertyChanged += OnResponsePropertyChanged;
        RunPanel.PropertyChanged += OnRunPanelPropertyChanged;

        RetryInitializeCommand = new AsyncRelayCommand(InitializeAsync);
        ExitCommand = new RelayCommand(() => ExitRequested?.Invoke(this, EventArgs.Empty));
        SendCommand = new AsyncRelayCommand(SendAsync, () => CanSend);
        CancelSendCommand = new RelayCommand(CancelSend, () => IsSending);
        SaveCommand = new AsyncRelayCommand(SaveCurrentAsync, () => CanMutate);
        SaveAsCommand = new AsyncRelayCommand(SaveAsAsync, () => CanMutate);
        CopyCurlCommand = new AsyncRelayCommand(CopyCurlAsync, () => CanMutate);
        OpenCurlImportCommand = new RelayCommand(OpenCurlImport, () => CanMutate);
        CreateCollectionCommand = new AsyncRelayCommand(CreateCollectionAsync, () => CanMutate);
        ImportFileCommand = new AsyncRelayCommand(ImportFileAsync, () => CanMutate);
        BackupCommand = new AsyncRelayCommand(BackupAsync, () => CanMutate);
        RestoreCommand = new AsyncRelayCommand(RestoreAsync, () => CanMutate);
        ClearHistoryCommand = new AsyncRelayCommand(ClearHistoryAsync, () => CanMutate);
        EditActiveEnvironmentCommand = new AsyncRelayCommand(EditActiveEnvironmentAsync, () => CanMutate);
        NewEnvironmentCommand = new RelayCommand(OpenNewEnvironment, () => CanMutate);
        TogglePrettyCommand = new RelayCommand(Response.TogglePretty, () => Response.HasResponse && !Response.IsBinary);
        SaveResponseFileCommand = new AsyncRelayCommand(SaveResponseFileAsync, () => CanMutate && Response.HasResponse);
        OpenExtractDialogCommand = new RelayCommand(OpenExtractDialog, () => CanMutate && Response.CanExtract);
        SearchNextCommand = new RelayCommand(Response.SearchNext);
        SearchPreviousCommand = new RelayCommand(Response.SearchPrevious);
        AbortRunCommand = new RelayCommand(AbortRun, () => IsRunRunning);
        CloseRunPanelCommand = new RelayCommand(CloseRunPanel, () => RunPanel.IsVisible && !RunPanel.IsRunning);
        DismissToastCommand = new RelayCommand(DismissToast);
        HandleEscapeCommand = new RelayCommand(HandleEscape);
        HandleCtrlSCommand = new RelayCommand(HandleCtrlS);
        HandleCtrlEnterCommand = new RelayCommand(HandleCtrlEnter);

        _guardedCommands.Add(SendCommand);
        _guardedCommands.Add(CancelSendCommand);
        _guardedCommands.Add(SaveCommand);
        _guardedCommands.Add(SaveAsCommand);
        _guardedCommands.Add(CopyCurlCommand);
        _guardedCommands.Add(OpenCurlImportCommand);
        _guardedCommands.Add(CreateCollectionCommand);
        _guardedCommands.Add(ImportFileCommand);
        _guardedCommands.Add(BackupCommand);
        _guardedCommands.Add(RestoreCommand);
        _guardedCommands.Add(ClearHistoryCommand);
        _guardedCommands.Add(EditActiveEnvironmentCommand);
        _guardedCommands.Add(NewEnvironmentCommand);

        InitializePages();
        UpdateActiveTlsSummary();
    }

    public event EventHandler? ExitRequested;

    // ---------- 子 ViewModel ----------

    public RequestEditorViewModel Editor { get; }

    public ResponseViewModel Response { get; }

    public RunPanelViewModel RunPanel { get; }

    public EnvEditorViewModel EnvEditor { get; }

    public CurlImportViewModel CurlImport { get; }

    public ExtractDialogViewModel ExtractDialog { get; }

    public ConfirmDialogViewModel Confirm { get; }

    public PromptDialogViewModel Prompt { get; }

    // ---------- 列表数据 ----------

    public ObservableCollection<EnvironmentOptionViewModel> Environments { get; } = new();

    public ObservableCollection<CollectionNodeViewModel> Collections { get; } = new();

    public ObservableCollection<HistoryNodeViewModel> History { get; } = new();

    public EnvironmentInfo? ActiveEnvironment => _environments.FirstOrDefault(e => e.IsActive);

    public string? GetSessionPassphrase(long environmentId) =>
        _tlsPassphrases.TryGetValue(environmentId, out var value) ? value : null;

    // ---------- 状态属性 ----------

    public bool IsInitialized
    {
        get => _isInitialized;
        private set
        {
            if (SetProperty(ref _isInitialized, value))
            {
                OnPropertyChanged(nameof(IsStartupLoadingVisible));
                OnPropertyChanged(nameof(IsStartupErrorVisible));
            }
        }
    }

    public string StartupError
    {
        get => _startupError;
        private set
        {
            if (SetProperty(ref _startupError, value))
            {
                OnPropertyChanged(nameof(IsStartupErrorVisible));
                OnPropertyChanged(nameof(IsStartupLoadingVisible));
            }
        }
    }

    public bool IsStartupErrorVisible => !string.IsNullOrEmpty(_startupError);

    public bool IsStartupLoadingVisible => !_isInitialized && string.IsNullOrEmpty(_startupError);

    public bool IsSending
    {
        get => _isSending;
        private set
        {
            if (SetProperty(ref _isSending, value)) NotifyGlobalCommandStates();
        }
    }

    public bool IsRunRunning
    {
        get => _isRunRunning;
        private set
        {
            if (SetProperty(ref _isRunRunning, value)) NotifyGlobalCommandStates();
        }
    }

    public bool IsExecuting => _isSending || _isRunRunning;

    public bool IsRestoring
    {
        get => _isRestoring;
        private set
        {
            if (SetProperty(ref _isRestoring, value)) NotifyGlobalCommandStates();
        }
    }

    public bool IsMutating
    {
        get => _isMutating;
        private set
        {
            if (SetProperty(ref _isMutating, value)) NotifyGlobalCommandStates();
        }
    }

    public bool CanSend => Modal == ActiveModal.None && !IsExecuting && !IsRestoring && !IsMutating;

    public bool CanMutate => Modal == ActiveModal.None && !IsExecuting && !IsRestoring && !IsMutating;

    public bool CanSwitchEnvironment => Modal == ActiveModal.None && !IsExecuting && !IsRestoring && !IsMutating;

    public bool ShowSendButton => !IsSending;

    public bool ShowCancelButton => IsSending;

    public ActiveModal Modal
    {
        get => _modal;
        private set
        {
            if (!SetProperty(ref _modal, value)) return;
            OnPropertyChanged(nameof(IsEnvEditorOpen));
            OnPropertyChanged(nameof(IsCurlImportOpen));
            OnPropertyChanged(nameof(IsExtractDialogOpen));
            OnPropertyChanged(nameof(IsConfirmOpen));
            OnPropertyChanged(nameof(IsPromptOpen));
            OnPropertyChanged(nameof(IsAnyModalOpen));
            NotifyGlobalCommandStates();
        }
    }

    public bool IsEnvEditorOpen => _modal == ActiveModal.EnvEditor;

    public bool IsCurlImportOpen => _modal == ActiveModal.CurlImport;

    public bool IsExtractDialogOpen => _modal == ActiveModal.Extract;

    public bool IsConfirmOpen => _modal == ActiveModal.Confirm;

    public bool IsPromptOpen => _modal == ActiveModal.Prompt;

    public bool IsAnyModalOpen => _modal != ActiveModal.None;

    public int SelectedSidebarTabIndex
    {
        get => _selectedSidebarTabIndex;
        set
        {
            var next = Math.Clamp(value, 0, 1);
            if (!SetProperty(ref _selectedSidebarTabIndex, next)) return;
            OnPropertyChanged(nameof(SidebarSearchPlaceholder));
            OnPropertyChanged(nameof(IsCollectionsTab));
            OnPropertyChanged(nameof(IsHistoryTab));
            if (next == (int)SidebarTab.History && IsInitialized && !IsExecuting && !IsRestoring && !IsMutating)
            {
                _ = RefreshHistoryOnTabAsync();
            }
        }
    }

    public bool IsCollectionsTab => _selectedSidebarTabIndex == 0;

    public bool IsHistoryTab => _selectedSidebarTabIndex == 1;

    public string SidebarSearchPlaceholder => IsHistoryTab ? "搜索历史" : "搜索集合或请求";

    public string SidebarSearch
    {
        get => _sidebarSearch;
        set
        {
            var next = value ?? "";
            if (!SetProperty(ref _sidebarSearch, next)) return;
            OnPropertyChanged(nameof(IsSearchActive));
            RebuildCollectionNodes();
            RebuildHistoryNodes();
            OnPropertyChanged(nameof(ShowCollectionsEmpty));
            OnPropertyChanged(nameof(ShowCollectionsNoMatch));
            OnPropertyChanged(nameof(ShowHistoryEmpty));
            OnPropertyChanged(nameof(ShowHistoryNoMatch));
        }
    }

    public bool IsSearchActive => !string.IsNullOrWhiteSpace(_sidebarSearch);

    public bool ShowCollectionsEmpty => _collections.Count == 0;

    public bool ShowCollectionsNoMatch =>
        _collections.Count > 0 && IsSearchActive && Collections.All(c => !c.IsVisible);

    public bool ShowHistoryEmpty => _history.Count == 0;

    public bool ShowHistoryNoMatch =>
        _history.Count > 0 && IsSearchActive && History.Count == 0;

    public string InsecureWarningText => "已允许不安全证书，TLS 证书校验已关闭——仅建议用于内网自签环境";

    public string ActiveTlsSummary
    {
        get => _activeTlsSummary;
        private set => SetProperty(ref _activeTlsSummary, value);
    }

    // ---------- 顶栏设置（A-02） ----------

    public int TimeoutSeconds
    {
        get => _timeoutSeconds;
        private set => SetProperty(ref _timeoutSeconds, value);
    }

    public bool FollowRedirects
    {
        get => _followRedirects;
        set
        {
            if (_followRedirects == value) return;
            if (_suppressSettingsSave || _savingSettings)
            {
                if (_suppressSettingsSave) SetProperty(ref _followRedirects, value);
                else OnPropertyChanged();
                return;
            }
            _ = SaveSettingsFromUiAsync(null, value, null);
        }
    }

    public bool Insecure
    {
        get => _insecure;
        set
        {
            if (_insecure == value) return;
            if (_suppressSettingsSave || _savingSettings)
            {
                if (_suppressSettingsSave) SetInsecureCore(value);
                else OnPropertyChanged();
                return;
            }
            _ = SaveSettingsFromUiAsync(null, null, value);
        }
    }

    public bool IsInsecureWarningVisible => _insecure;

    public void UpdateTimeoutSecondsFromUi(int seconds)
    {
        if (_suppressSettingsSave) return;
        _ = SaveSettingsFromUiAsync(seconds, null, null);
    }

    // ---------- 环境下拉（A-37） ----------

    public int SelectedEnvironmentIndex
    {
        get => _selectedEnvironmentIndex;
        set
        {
            if (value < 0) return;
            if (_selectedEnvironmentIndex == value) return;
            if (_suppressEnvSelection)
            {
                _selectedEnvironmentIndex = value;
                OnPropertyChanged();
                return;
            }
            if (!CanSwitchEnvironment)
            {
                OnPropertyChanged();
                return;
            }
            _ = SwitchEnvironmentAsync(value);
        }
    }

    // ---------- Toast ----------

    public string ToastMessage
    {
        get => _toastMessage;
        private set => SetProperty(ref _toastMessage, value);
    }

    public UiTone ToastTone
    {
        get => _toastTone;
        private set => SetProperty(ref _toastTone, value);
    }

    public bool IsToastVisible
    {
        get => _isToastVisible;
        private set => SetProperty(ref _isToastVisible, value);
    }

    // ---------- 命令 ----------

    public IAsyncRelayCommand RetryInitializeCommand { get; }

    public IRelayCommand ExitCommand { get; }

    public IAsyncRelayCommand SendCommand { get; }

    public IRelayCommand CancelSendCommand { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public IAsyncRelayCommand SaveAsCommand { get; }

    public IAsyncRelayCommand CopyCurlCommand { get; }

    public IRelayCommand OpenCurlImportCommand { get; }

    public IAsyncRelayCommand CreateCollectionCommand { get; }

    public IAsyncRelayCommand ImportFileCommand { get; }

    public IAsyncRelayCommand BackupCommand { get; }

    public IAsyncRelayCommand RestoreCommand { get; }

    public IAsyncRelayCommand ClearHistoryCommand { get; }

    public IAsyncRelayCommand EditActiveEnvironmentCommand { get; }

    public IRelayCommand NewEnvironmentCommand { get; }

    public IRelayCommand TogglePrettyCommand { get; }

    public IAsyncRelayCommand SaveResponseFileCommand { get; }

    public IRelayCommand OpenExtractDialogCommand { get; }

    public IRelayCommand SearchNextCommand { get; }

    public IRelayCommand SearchPreviousCommand { get; }

    public IRelayCommand AbortRunCommand { get; }

    public IRelayCommand CloseRunPanelCommand { get; }

    public IRelayCommand DismissToastCommand { get; }

    public IRelayCommand HandleEscapeCommand { get; }

    public IRelayCommand HandleCtrlSCommand { get; }

    public IRelayCommand HandleCtrlEnterCommand { get; }

    // ---------- 启动初始化（A-01） ----------

    public async Task InitializeAsync()
    {
        if (_initializing || IsInitialized) return;
        _initializing = true;
        StartupError = "";
        OnPropertyChanged(nameof(IsStartupLoadingVisible));
        try
        {
            await _core.InitializeAsync();
            var settings = await _core.Settings.GetAsync();
            ApplySettings(settings);
            var envs = await _core.Environments.EnsureDefaultEnvironmentAsync();
            ApplyEnvironments(envs);
            var cols = await _core.Collections.ListAsync();
            var requests = await _core.Collections.ListRequestsAsync(null);
            var history = await _core.History.ListAsync(50);
            ApplyCollections(cols);
            ApplySavedRequests(requests);
            ApplyHistory(history);
        }
        catch (TinyPostException ex)
        {
            StartupError = ex.Message;
        }
        catch (OperationCanceledException)
        {
            StartupError = "初始化已取消，请重试。";
        }
        catch (Exception)
        {
            StartupError = "初始化失败，请重试或退出。";
        }
        finally
        {
            _initializing = false;
            if (IsStartupErrorVisible)
            {
                IsInitialized = false;
            }
            else
            {
                IsInitialized = true;
            }
            NotifyGlobalCommandStates();
        }
    }

    // ---------- 快捷键（双端壳统一转交） ----------

    public void HandleEscape()
    {
        switch (_modal)
        {
            case ActiveModal.EnvEditor:
            case ActiveModal.CurlImport:
            case ActiveModal.Extract:
                CloseModal();
                break;
            case ActiveModal.Confirm:
                ResolveConfirm(false);
                break;
            case ActiveModal.Prompt:
                CancelPrompt();
                break;
        }
        if (_modal == ActiveModal.None && _currentPage != AppPage.Workspace)
        {
            CurrentPage = AppPage.Workspace;
        }
    }

    public void HandleCtrlS()
    {
        switch (_modal)
        {
            case ActiveModal.EnvEditor:
                if (EnvEditor.SaveCommand.CanExecute(null)) EnvEditor.SaveCommand.Execute(null);
                break;
            case ActiveModal.CurlImport:
                if (CurlImport.SubmitCommand.CanExecute(null)) CurlImport.SubmitCommand.Execute(null);
                break;
            case ActiveModal.None:
                if (SaveCommand.CanExecute(null)) SaveCommand.Execute(null);
                break;
        }
    }

    public void HandleCtrlEnter()
    {
        if (_modal != ActiveModal.None) return;
        if (SendCommand.CanExecute(null)) SendCommand.Execute(null);
    }

    // ---------- Toast / 模态框 / 弹窗辅助 ----------

    public void ShowToast(string message, UiTone tone = UiTone.Neutral)
    {
        ToastMessage = message ?? "";
        ToastTone = tone;
        IsToastVisible = !string.IsNullOrEmpty(ToastMessage);
        var version = ++_toastVersion;
        _ = HideToastLaterAsync(version);
    }

    private async Task HideToastLaterAsync(int version)
    {
        try
        {
            await Task.Delay(2600);
        }
        catch
        {
            return;
        }
        if (version != _toastVersion) return;
        IsToastVisible = false;
        ToastMessage = "";
    }

    private void DismissToast()
    {
        _toastVersion++;
        IsToastVisible = false;
        ToastMessage = "";
    }

    private void CloseModal()
    {
        if (_modal == ActiveModal.None) return;
        Modal = ActiveModal.None;
    }

    private async Task<bool> ConfirmAsync(string title, string message, string confirmLabel, string cancelLabel, bool isDanger)
    {
        if (_modal != ActiveModal.None) return false;
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _confirmTcs = tcs;
        Confirm.Configure(title, message, confirmLabel, cancelLabel, isDanger);
        Modal = ActiveModal.Confirm;
        return await tcs.Task;
    }

    private void ResolveConfirm(bool confirmed)
    {
        if (_modal != ActiveModal.Confirm) return;
        var tcs = _confirmTcs;
        _confirmTcs = null;
        Modal = ActiveModal.None;
        tcs?.TrySetResult(confirmed);
    }

    private async Task<PromptDialogResult?> PromptAsync(PromptDialogModel model)
    {
        if (_modal != ActiveModal.None) return null;
        var tcs = new TaskCompletionSource<PromptDialogResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _promptTcs = tcs;
        Prompt.Configure(model);
        Modal = ActiveModal.Prompt;
        return await tcs.Task;
    }

    private void ConfirmPrompt()
    {
        if (_modal != ActiveModal.Prompt) return;
        var tcs = _promptTcs;
        _promptTcs = null;
        var result = new PromptDialogResult(Prompt.InputValue ?? "", Prompt.SelectedChoiceIndex);
        Modal = ActiveModal.None;
        tcs?.TrySetResult(result);
    }

    private void CancelPrompt()
    {
        if (_modal != ActiveModal.Prompt) return;
        var tcs = _promptTcs;
        _promptTcs = null;
        Modal = ActiveModal.None;
        tcs?.TrySetResult(null);
    }

    // ---------- 命令可用性刷新 ----------

    private void NotifyGlobalCommandStates()
    {
        OnPropertyChanged(nameof(IsExecuting));
        OnPropertyChanged(nameof(IsSending));
        OnPropertyChanged(nameof(IsRunRunning));
        OnPropertyChanged(nameof(IsRestoring));
        OnPropertyChanged(nameof(IsMutating));
        OnPropertyChanged(nameof(CanSend));
        OnPropertyChanged(nameof(CanMutate));
        OnPropertyChanged(nameof(CanSwitchEnvironment));
        OnPropertyChanged(nameof(ShowSendButton));
        OnPropertyChanged(nameof(ShowCancelButton));
        foreach (var command in _guardedCommands) command.NotifyCanExecuteChanged();
        AbortRunCommand.NotifyCanExecuteChanged();
        CloseRunPanelCommand.NotifyCanExecuteChanged();
        TogglePrettyCommand.NotifyCanExecuteChanged();
        SaveResponseFileCommand.NotifyCanExecuteChanged();
        OpenExtractDialogCommand.NotifyCanExecuteChanged();
        foreach (var collection in Collections)
        {
            collection.NotifyStateChanged();
            foreach (var request in collection.Requests) request.NotifyStateChanged();
        }
        foreach (var item in History) item.NotifyStateChanged();
    }

    private void OnResponsePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ResponseViewModel.HasResponse)
            or nameof(ResponseViewModel.CanExtract)
            or nameof(ResponseViewModel.IsBinary)
            or nameof(ResponseViewModel.IsSending))
        {
            TogglePrettyCommand.NotifyCanExecuteChanged();
            SaveResponseFileCommand.NotifyCanExecuteChanged();
            OpenExtractDialogCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnRunPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RunPanelViewModel.IsRunning) or nameof(RunPanelViewModel.IsVisible))
        {
            AbortRunCommand.NotifyCanExecuteChanged();
            CloseRunPanelCommand.NotifyCanExecuteChanged();
        }
    }

    // ---------- 文档辅助 ----------

    private static IReadOnlyList<FileDialogFilter> JsonFilters() => new[]
    {
        new FileDialogFilter("JSON 文件", new[] { "json" }),
        new FileDialogFilter("所有文件", new[] { "*" }),
    };

    private static IReadOnlyList<FileDialogFilter> DbFilters() => new[]
    {
        new FileDialogFilter("TinyPost Backup", new[] { "db" }),
    };

    private static bool Matches(string? text, string query)
    {
        if (string.IsNullOrEmpty(query)) return true;
        if (string.IsNullOrEmpty(text)) return false;
        return TextSearch.FindSpans(text, query).Count > 0;
    }
}
