using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyPost.App.Shared.Display;
using TinyPost.Core.Models;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>侧栏请求项行（A-09 加载 / A-12 重命名 / A-13 复制 / A-14 删除 / A-16 参与运行 / A-15 拖拽排序）。</summary>
public sealed class RequestNodeViewModel : ObservableObject
{
    private readonly Action<RequestNodeViewModel, bool> _runToggled;
    private bool _runEnabled;
    private bool _isSelected;
    private bool _suppressRunNotify;

    private readonly Func<bool> _canExecute;

    public RequestNodeViewModel(
        SavedRequest request,
        bool isSelected,
        bool dragDisabled,
        string searchQuery,
        Action<RequestNodeViewModel> open,
        Action<RequestNodeViewModel> rename,
        Action<RequestNodeViewModel> duplicate,
        Action<RequestNodeViewModel> delete,
        Action<RequestNodeViewModel, bool> runToggled,
        Func<bool>? canExecute = null)
    {
        Request = request;
        _isSelected = isSelected;
        DragDisabled = dragDisabled;
        SearchQuery = searchQuery ?? "";
        _runEnabled = request.Meta?.RunEnabled ?? true;
        _runToggled = runToggled;
        _canExecute = canExecute ?? (() => true);

        OpenCommand = new RelayCommand(() => open(this), _canExecute);
        RenameCommand = new RelayCommand(() => rename(this), _canExecute);
        DuplicateCommand = new RelayCommand(() => duplicate(this), _canExecute);
        DeleteCommand = new RelayCommand(() => delete(this), _canExecute);
    }

    public SavedRequest Request { get; }

    public long Id => Request.Id;

    public long? CollectionId => Request.CollectionId;

    public string Name => Request.Name ?? "";

    public string Url => Request.Url ?? "";

    public HttpMethod Method => Request.Method;

    public string MethodLabel => EnumLabels.Label(Request.Method);

    public UiTone MethodTone => EnumLabels.Tone(Request.Method);

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool DragDisabled { get; }

    public string DragTooltip => DragDisabled ? "清除搜索后再排序" : "拖拽排序";

    public string SearchQuery { get; }

    public string RunTooltip => "关闭后仍留在集合中，集合运行时跳过";

    public bool RunEnabled
    {
        get => _runEnabled;
        set
        {
            if (!SetProperty(ref _runEnabled, value)) return;
            if (!_suppressRunNotify) _runToggled(this, value);
        }
    }

    public IRelayCommand OpenCommand { get; }

    public IRelayCommand RenameCommand { get; }

    public IRelayCommand DuplicateCommand { get; }

    public IRelayCommand DeleteCommand { get; }

    public bool IsEnabled => _canExecute();

    public void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(IsEnabled));
        OpenCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        DuplicateCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    /// <summary>外部刷新时同步参与运行状态，不触发回写。</summary>
    public void SetRunEnabledSilently(bool value)
    {
        _suppressRunNotify = true;
        try
        {
            RunEnabled = value;
        }
        finally
        {
            _suppressRunNotify = false;
        }
    }
}

/// <summary>侧栏集合节点（A-03 集合列表 / A-05 重命名 / A-06 删除 / A-07 导出 / A-29 运行）。</summary>
public sealed class CollectionNodeViewModel : ObservableObject
{
    private readonly Func<bool> _canExecute;
    private bool _isExpanded;

    public CollectionNodeViewModel(
        CollectionInfo collection,
        int requestCount,
        bool isExpanded,
        bool isVisible,
        bool searchActive,
        IEnumerable<RequestNodeViewModel> requests,
        Action<CollectionNodeViewModel> toggleExpand,
        Action<CollectionNodeViewModel> run,
        Action<CollectionNodeViewModel> export,
        Action<CollectionNodeViewModel> rename,
        Action<CollectionNodeViewModel> delete,
        Func<bool>? canExecute = null)
    {
        Collection = collection;
        RequestCount = requestCount;
        _isExpanded = isExpanded;
        IsVisible = isVisible;
        SearchActive = searchActive;
        Requests = new ObservableCollection<RequestNodeViewModel>(requests);
        _canExecute = canExecute ?? (() => true);

        ToggleExpandCommand = new RelayCommand(() => toggleExpand(this), () => !SearchActive);
        RunCommand = new RelayCommand(() => run(this), _canExecute);
        ExportCommand = new RelayCommand(() => export(this), _canExecute);
        RenameCommand = new RelayCommand(() => rename(this), _canExecute);
        DeleteCommand = new RelayCommand(() => delete(this), _canExecute);
    }

    public CollectionInfo Collection { get; }

    public long Id => Collection.Id;

    public string Name => Collection.Name ?? "";

    public string CreatedAt => Collection.CreatedAt ?? "";

    public int RequestCount { get; }

    public string RequestCountText => RequestCount.ToString();

    public ObservableCollection<RequestNodeViewModel> Requests { get; }

    public bool IsVisible { get; }

    public bool SearchActive { get; }

    public string SearchQuery { get; set; } = "";

    public bool IsExpanded
    {
        get => _isExpanded;
        private set
        {
            if (SetProperty(ref _isExpanded, value)) OnPropertyChanged(nameof(ExpandGlyph));
        }
    }

    public string ExpandGlyph => _isExpanded ? "▾" : "▸";

    public bool CanToggleExpand => !SearchActive;

    public bool ShowEmptyRequests => !SearchActive && RequestCount == 0;

    public IRelayCommand ToggleExpandCommand { get; }

    public IRelayCommand RunCommand { get; }

    public IRelayCommand ExportCommand { get; }

    public IRelayCommand RenameCommand { get; }

    public IRelayCommand DeleteCommand { get; }

    public bool IsEnabled => _canExecute();

    public void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(IsEnabled));
        ToggleExpandCommand.NotifyCanExecuteChanged();
        RunCommand.NotifyCanExecuteChanged();
        ExportCommand.NotifyCanExecuteChanged();
        RenameCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    public void SetExpanded(bool expanded) => IsExpanded = expanded;
}

/// <summary>历史行（A-42 历史列表 / A-43 回填到编辑器）。</summary>
public sealed class HistoryNodeViewModel : ObservableObject
{
    private readonly Func<bool> _canExecute;
    private bool _isSelected;

    public HistoryNodeViewModel(
        HistoryEntry entry,
        bool isSelected,
        string searchQuery,
        Action<HistoryNodeViewModel> open,
        Func<bool>? canExecute = null)
    {
        Entry = entry;
        _isSelected = isSelected;
        SearchQuery = searchQuery ?? "";
        _canExecute = canExecute ?? (() => true);
        OpenCommand = new RelayCommand(() => open(this), _canExecute);
    }

    public HistoryEntry Entry { get; }

    public long Id => Entry.Id;

    public HttpMethod Method => Entry.Method;

    public string MethodLabel => EnumLabels.Label(Entry.Method);

    public UiTone MethodTone => EnumLabels.Tone(Entry.Method);

    public string Url => Entry.Url ?? "";

    public string StatusText => EnumLabels.HistoryStatusText(Entry.Status);

    public string StatusLabel => EnumLabels.Label(Entry.StatusKind);

    public UiTone StatusTone => EnumLabels.Tone(Entry.StatusKind);

    public string DurationText => DisplayFormats.Duration(Entry.DurationMs);

    public string CreatedAt => Entry.CreatedAt ?? "";

    public string TooltipText => $"{StatusLabel} · {CreatedAt}";

    public string SearchQuery { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsEnabled => _canExecute();

    public void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(IsEnabled));
        OpenCommand.NotifyCanExecuteChanged();
    }

    public IRelayCommand OpenCommand { get; }
}

/// <summary>顶栏环境下拉项。</summary>
public sealed class EnvironmentOptionViewModel
{
    public EnvironmentOptionViewModel(EnvironmentInfo environment)
    {
        Environment = environment;
    }

    public EnvironmentInfo Environment { get; }

    public long Id => Environment.Id;

    public string Name => Environment.Name ?? "";

    public bool IsActive => Environment.IsActive;

    public string StatusLabel => EnumLabels.Label(Environment.Status);

    public string DisplayName => $"{Name} · {StatusLabel}";
}
