using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyPost.App.Shared.Display;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>集合运行步骤行（A-30 运行结果面板 / A-33 提取结果查看）。</summary>
public sealed class RunStepViewModel : ObservableObject
{
    private long _savedId;
    private string _name = "";
    private HttpMethod _method = HttpMethod.GET;
    private RunStepStatus _stepStatus = RunStepStatus.Pending;
    private int? _status;
    private long? _durationMs;
    private long? _sizeBytes;
    private bool _binary;
    private string _contentType = "";
    private string _error = "";
    private bool _stopped;
    private bool _isExtractExpanded;

    public RunStepViewModel(RunStepResult step)
    {
        ToggleExtractCommand = new RelayCommand(ToggleExtract);
        Apply(step);
    }

    public ObservableCollection<ExtractionHitViewModel> ExtractionHits { get; } = new();

    public IRelayCommand ToggleExtractCommand { get; }

    public long SavedId { get => _savedId; private set => SetProperty(ref _savedId, value); }

    public string Name { get => _name; private set => SetProperty(ref _name, value); }

    public HttpMethod Method { get => _method; private set => SetProperty(ref _method, value); }

    public string MethodLabel => EnumLabels.Label(_method);

    public UiTone MethodTone => EnumLabels.Tone(_method);

    public RunStepStatus StepStatus { get => _stepStatus; private set => SetProperty(ref _stepStatus, value); }

    public string StepStatusLabel => EnumLabels.Label(_stepStatus);

    public UiTone StepStatusTone => EnumLabels.Tone(_stepStatus);

    public int? Status { get => _status; private set => SetProperty(ref _status, value); }

    public string StatusText => _status.HasValue ? _status.Value.ToString() : "—";

    public long? DurationMs { get => _durationMs; private set => SetProperty(ref _durationMs, value); }

    public string DurationText => DisplayFormats.Duration(_durationMs);

    public long? SizeBytes { get => _sizeBytes; private set => SetProperty(ref _sizeBytes, value); }

    public bool Binary { get => _binary; private set => SetProperty(ref _binary, value); }

    public string ContentType { get => _contentType; private set => SetProperty(ref _contentType, value); }

    public string Error { get => _error; private set => SetProperty(ref _error, value); }

    public bool HasError => !string.IsNullOrEmpty(_error);

    public bool Stopped { get => _stopped; private set => SetProperty(ref _stopped, value); }

    public string BinaryInfo =>
        _binary
            ? $"二进制 {(_contentType.Length == 0 ? "application/octet-stream" : ContentTypeHelper.GetMediaType(_contentType))} · {DisplayFormats.Size(_sizeBytes)}"
            : "";

    public bool HasBinaryInfo => _binary;

    public bool HasExtractionHits => ExtractionHits.Count > 0;

    public bool IsExtractExpanded
    {
        get => _isExtractExpanded;
        set
        {
            if (SetProperty(ref _isExtractExpanded, value))
            {
                OnPropertyChanged(nameof(ShowExtractEmpty));
                OnPropertyChanged(nameof(ExtractToggleLabel));
            }
        }
    }

    public string ExtractToggleLabel => _isExtractExpanded ? "收起提取" : "提取结果";

    public bool ShowExtractEmpty => _isExtractExpanded && ExtractionHits.Count == 0;

    public void Apply(RunStepResult step)
    {
        SavedId = step.SavedId;
        Name = step.Name ?? "";
        Method = step.Method;
        StepStatus = step.StepStatus;
        Status = step.Status;
        DurationMs = step.DurationMs;
        SizeBytes = step.SizeBytes;
        Binary = step.Binary;
        ContentType = step.ContentType ?? "";
        Error = step.Error ?? "";
        Stopped = step.Stopped;
        ExtractionHits.Clear();
        foreach (var hit in step.ExtractionHits ?? Array.Empty<ExtractionHit>())
        {
            ExtractionHits.Add(new ExtractionHitViewModel(hit));
        }
        OnPropertyChanged(nameof(MethodLabel));
        OnPropertyChanged(nameof(MethodTone));
        OnPropertyChanged(nameof(StepStatusLabel));
        OnPropertyChanged(nameof(StepStatusTone));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(BinaryInfo));
        OnPropertyChanged(nameof(HasBinaryInfo));
        OnPropertyChanged(nameof(HasExtractionHits));
        OnPropertyChanged(nameof(ShowExtractEmpty));
    }

    private void ToggleExtract()
    {
        IsExtractExpanded = !IsExtractExpanded;
    }
}

/// <summary>运行结果面板（A-30 / A-31 中止运行 / A-33 每步提取结果）。</summary>
public sealed class RunPanelViewModel : ObservableObject
{
    private readonly object _gate = new();
    private List<RunStepViewModel> _steps = new();
    private volatile IReadOnlyList<RunStepViewModel> _stepsView = Array.Empty<RunStepViewModel>();
    private bool _isVisible;
    private long _collectionId;
    private string _collectionName = "";
    private CollectionRunStatus _status = CollectionRunStatus.Pending;
    private bool _cancelled;
    private string _summary = "";
    private bool _isRunning;

    public IReadOnlyList<RunStepViewModel> Steps => _stepsView;

    public bool IsVisible => _isVisible;

    public long CollectionId => _collectionId;

    public string CollectionName => _collectionName;

    public CollectionRunStatus Status => _status;

    public string StatusLabel => EnumLabels.Label(_status);

    public UiTone Tone => EnumLabels.Tone(_status);

    public bool Cancelled => _cancelled;

    public string Summary => _summary;

    public bool IsRunning => _isRunning;

    public bool CanAbort => _isRunning;

    public bool CanClose => !_isRunning;

    public bool HasSteps => _stepsView.Count > 0;

    public bool ShowNoSteps => _isVisible && _stepsView.Count == 0;

    public void BeginRun(long collectionId, string collectionName)
    {
        lock (_gate)
        {
            _collectionId = collectionId;
            _collectionName = collectionName ?? "";
            _status = CollectionRunStatus.Running;
            _cancelled = false;
            _summary = $"正在运行「{_collectionName}」";
            _steps = new List<RunStepViewModel>();
            _stepsView = Array.Empty<RunStepViewModel>();
            _isVisible = true;
            _isRunning = true;
        }
        NotifyAllState();
    }

    public void ApplyProgress(RunProgressEvent progressEvent)
    {
        if (progressEvent is null) return;
        var changed = false;
        lock (_gate)
        {
            if (!_isRunning) return;
            if (!_isVisible)
            {
                _isVisible = true;
                _collectionId = progressEvent.CollectionId;
                _collectionName = progressEvent.CollectionName ?? "";
                changed = true;
            }
            if (_status != progressEvent.Status)
            {
                _status = progressEvent.Status;
                changed = true;
            }
            var step = progressEvent.Step;
            if (step is not null)
            {
                var index = _steps.FindIndex(s => s.SavedId == step.SavedId);
                var expanded = index >= 0 && _steps[index].IsExtractExpanded;
                var vm = new RunStepViewModel(step) { IsExtractExpanded = expanded };
                if (index >= 0)
                {
                    _steps[index] = vm;
                }
                else
                {
                    _steps.Add(vm);
                }
                _stepsView = _steps.ToArray();
                changed = true;
            }
        }
        if (!changed) return;
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(CollectionId));
        OnPropertyChanged(nameof(CollectionName));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(Tone));
        OnPropertyChanged(nameof(Steps));
        OnPropertyChanged(nameof(HasSteps));
        OnPropertyChanged(nameof(ShowNoSteps));
    }

    public void Complete(CollectionRunResult result)
    {
        lock (_gate)
        {
            _collectionId = result.CollectionId;
            _collectionName = result.CollectionName ?? "";
            _status = result.Status;
            _cancelled = result.Cancelled;
            _summary = result.Summary ?? "";
            _isRunning = false;
            _isVisible = true;
            _steps = (result.Steps ?? Array.Empty<RunStepResult>())
                .Select(step => new RunStepViewModel(step))
                .ToList();
            _stepsView = _steps.ToArray();
        }
        NotifyAllState();
    }

    public void CompleteCancelled(string collectionName)
    {
        lock (_gate)
        {
            _status = CollectionRunStatus.Cancelled;
            _cancelled = true;
            _summary = $"已取消「{collectionName}」";
            _isRunning = false;
            _isVisible = true;
            for (var i = 0; i < _steps.Count; i++)
            {
                var step = _steps[i];
                if (step.StepStatus != RunStepStatus.Sending) continue;
                var cancelledStep = new RunStepResult
                {
                    SavedId = step.SavedId,
                    Name = step.Name,
                    Method = step.Method,
                    Status = step.Status,
                    DurationMs = step.DurationMs,
                    Binary = step.Binary,
                    ContentType = step.ContentType,
                    SizeBytes = step.SizeBytes,
                    Error = "已取消",
                    Stopped = true,
                    StepStatus = RunStepStatus.Cancelled,
                    ExtractionHits = step.ExtractionHits
                        .Select(h => new ExtractionHit(h.Variable, h.Path, h.Ok, h.Value, h.Error))
                        .ToArray(),
                };
                var replacement = new RunStepViewModel(cancelledStep) { IsExtractExpanded = step.IsExtractExpanded };
                _steps[i] = replacement;
            }
            _stepsView = _steps.ToArray();
        }
        NotifyAllState();
    }

    public void Hide()
    {
        lock (_gate)
        {
            _isRunning = false;
            _isVisible = false;
        }
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(CanAbort));
        OnPropertyChanged(nameof(CanClose));
        OnPropertyChanged(nameof(ShowNoSteps));
    }

    public void Reset()
    {
        lock (_gate)
        {
            _isRunning = false;
            _isVisible = false;
            _status = CollectionRunStatus.Pending;
            _cancelled = false;
            _summary = "";
            _collectionName = "";
            _collectionId = 0;
            _steps = new List<RunStepViewModel>();
            _stepsView = Array.Empty<RunStepViewModel>();
        }
        NotifyAllState();
    }

    private void NotifyAllState()
    {
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(CollectionId));
        OnPropertyChanged(nameof(CollectionName));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(Tone));
        OnPropertyChanged(nameof(Cancelled));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(CanAbort));
        OnPropertyChanged(nameof(CanClose));
        OnPropertyChanged(nameof(Steps));
        OnPropertyChanged(nameof(HasSteps));
        OnPropertyChanged(nameof(ShowNoSteps));
    }
}
