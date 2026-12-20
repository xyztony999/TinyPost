using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using TinyPost.App.Shared.Display;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

public sealed class ExtractionHitViewModel
{
    public ExtractionHitViewModel(ExtractionHit hit)
    {
        Variable = hit.Variable ?? "";
        Path = hit.Path ?? "";
        Ok = hit.Ok;
        Value = hit.Value ?? "";
        Error = hit.Error ?? "";
        Text = DisplayFormats.Hit(hit);
    }

    public string Variable { get; }

    public string Path { get; }

    public bool Ok { get; }

    public string Value { get; }

    public string Error { get; }

    public string Text { get; }

    public UiTone Tone => Ok ? UiTone.Success : UiTone.Danger;
}

/// <summary>响应区状态（A-23 响应查看 / A-24 搜索 / A-25 提取提示 / 历史快照回填）。</summary>
public sealed class ResponseViewModel : ObservableObject
{
    private HttpResponsePayload? _payload;
    private bool _isSending;
    private string _errorText = "";
    private string _cancelNotice = "";

    private string _statusLine = "";
    private string _statusBadgeText = "";
    private UiTone _statusTone = UiTone.Neutral;
    private string _durationText = "—";
    private string _sizeText = "—";
    private string _finalUrl = "";
    private string _contentType = "";
    private bool _isBinary;
    private string _bodyText = "";
    private string _bodyError = "";
    private string _headersText = "";
    private string _binaryMediaType = "";
    private string _binarySizeText = "";
    private IReadOnlyList<string> _redirectLines = Array.Empty<string>();
    private IReadOnlyList<string> _setCookieLines = Array.Empty<string>();
    private bool _hasRedirects;
    private bool _hasSetCookies;
    private bool _pretty = true;
    private int _selectedTabIndex;
    private string _searchQuery = "";
    private IReadOnlyList<TextSpan> _searchSpans = Array.Empty<TextSpan>();
    private int _searchCurrentIndex = -1;
    private string _searchMatchText = "0/0";
    private string _searchPositionText = "";
    private bool _hasExtractionHits;
    private int _version;

    public ObservableCollection<ExtractionHitViewModel> ExtractionHits { get; } = new();

    public HttpResponsePayload? Payload => _payload;

    /// <summary>每次新响应（成功 / 失败 / 历史回填）写入后自增；壳层用它触发「响应到达」动效。</summary>
    public int Version => _version;

    public bool HasResponse => _payload is not null;

    public bool IsSending
    {
        get => _isSending;
        private set
        {
            if (SetProperty(ref _isSending, value))
            {
                OnPropertyChanged(nameof(ShowEmptyState));
                OnPropertyChanged(nameof(CanExtract));
            }
        }
    }

    public bool ShowEmptyState =>
        _payload is null && !_isSending && string.IsNullOrEmpty(_errorText) && string.IsNullOrEmpty(_cancelNotice);

    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value))
            {
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(ShowEmptyState));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorText);

    public string CancelNotice
    {
        get => _cancelNotice;
        private set
        {
            if (SetProperty(ref _cancelNotice, value))
            {
                OnPropertyChanged(nameof(HasCancelNotice));
                OnPropertyChanged(nameof(ShowEmptyState));
            }
        }
    }

    public bool HasCancelNotice => !string.IsNullOrEmpty(_cancelNotice);

    public string StatusLine { get => _statusLine; private set => SetProperty(ref _statusLine, value); }

    public string StatusBadgeText { get => _statusBadgeText; private set => SetProperty(ref _statusBadgeText, value); }

    public UiTone StatusTone { get => _statusTone; private set => SetProperty(ref _statusTone, value); }

    public string DurationText { get => _durationText; private set => SetProperty(ref _durationText, value); }

    public string SizeText { get => _sizeText; private set => SetProperty(ref _sizeText, value); }

    public string FinalUrl { get => _finalUrl; private set => SetProperty(ref _finalUrl, value); }

    public bool HasFinalUrl => !string.IsNullOrEmpty(_finalUrl);

    public string ContentType { get => _contentType; private set => SetProperty(ref _contentType, value); }

    public bool IsBinary
    {
        get => _isBinary;
        private set
        {
            if (SetProperty(ref _isBinary, value))
            {
                OnPropertyChanged(nameof(CanSearch));
                OnPropertyChanged(nameof(CanExtract));
                OnPropertyChanged(nameof(SaveButtonLabel));
            }
        }
    }

    public string BodyText { get => _bodyText; private set => SetProperty(ref _bodyText, value); }

    public string BodyError
    {
        get => _bodyError;
        private set
        {
            if (SetProperty(ref _bodyError, value)) OnPropertyChanged(nameof(HasBodyError));
        }
    }

    public bool HasBodyError => !string.IsNullOrEmpty(_bodyError);

    public string HeadersText { get => _headersText; private set => SetProperty(ref _headersText, value); }

    public string BinaryMediaType { get => _binaryMediaType; private set => SetProperty(ref _binaryMediaType, value); }

    public string BinarySizeText { get => _binarySizeText; private set => SetProperty(ref _binarySizeText, value); }

    public IReadOnlyList<string> RedirectLines { get => _redirectLines; private set => SetProperty(ref _redirectLines, value); }

    public IReadOnlyList<string> SetCookieLines { get => _setCookieLines; private set => SetProperty(ref _setCookieLines, value); }

    public bool HasRedirects
    {
        get => _hasRedirects;
        private set => SetProperty(ref _hasRedirects, value);
    }

    public bool HasSetCookies
    {
        get => _hasSetCookies;
        private set => SetProperty(ref _hasSetCookies, value);
    }

    public bool Pretty
    {
        get => _pretty;
        private set
        {
            if (SetProperty(ref _pretty, value)) OnPropertyChanged(nameof(PrettyToggleLabel));
        }
    }

    public string PrettyToggleLabel => _pretty ? "Raw" : "Pretty";

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, Math.Clamp(value, 0, 3));
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            var next = value ?? "";
            if (!SetProperty(ref _searchQuery, next)) return;
            RecomputeSearch(resetCurrent: true);
        }
    }

    public string SearchMatchText { get => _searchMatchText; private set => SetProperty(ref _searchMatchText, value); }

    public string SearchPositionText { get => _searchPositionText; private set => SetProperty(ref _searchPositionText, value); }

    /// <summary>当前选中匹配（0 基）供高亮控件强调；无匹配为 -1。</summary>
    public int HighlightCurrentIndex => _searchCurrentIndex;

    public bool HasSearchMatches => _searchSpans.Count > 0 && _searchCurrentIndex >= 0;

    public bool CanSearch => HasResponse && !_isBinary && !string.IsNullOrEmpty(_bodyText);

    public bool CanExtract => HasResponse && !_isBinary && !_isSending;

    public string SaveButtonLabel => _isBinary ? "保存原始响应" : "存文件";

    public bool HasExtractionHits
    {
        get => _hasExtractionHits;
        private set => SetProperty(ref _hasExtractionHits, value);
    }

    public void BeginSending()
    {
        ErrorText = "";
        CancelNotice = "";
        IsSending = true;
    }

    public void ShowResponse(HttpResponsePayload response)
    {
        _payload = response;
        ErrorText = "";
        CancelNotice = "";
        Pretty = true;
        SelectedTabIndex = 0;
        ApplyPayload(response, historyFailed: false);
        BumpVersion();
        RecomputeSearch(resetCurrent: true);
    }

    public void LoadFromHistory(HistoryEntry entry)
    {
        var body = entry.ResponseBody ?? "";
        var payload = new HttpResponsePayload
        {
            Status = entry.Status ?? 0,
            StatusText = "",
            Headers = entry.ResponseHeaders ?? new Dictionary<string, string>(),
            Body = body,
            DurationMs = entry.DurationMs ?? 0,
            Url = entry.Url,
            SizeBytes = Encoding.UTF8.GetByteCount(body),
            Binary = false,
            ContentType = null,
            Redirects = null,
            SetCookies = null,
        };
        _payload = payload;
        ErrorText = "";
        CancelNotice = "";
        Pretty = true;
        SelectedTabIndex = 0;
        ApplyPayload(payload, historyFailed: entry.Status is null);
        BumpVersion();
        if (entry.DurationMs is null) DurationText = "—";
        RecomputeSearch(resetCurrent: true);
    }

    public void ShowError(string message)
    {
        _payload = null;
        ErrorText = message ?? "";
        CancelNotice = "";
        ClearPayloadFields();
        ClearExtractionHits();
        RecomputeSearch(resetCurrent: true);
        OnPropertyChanged(nameof(HasResponse));
        OnPropertyChanged(nameof(Payload));
        OnPropertyChanged(nameof(CanSearch));
        BumpVersion();
        OnPropertyChanged(nameof(CanExtract));
        OnPropertyChanged(nameof(SaveButtonLabel));
    }

    public void ShowCancelled()
    {
        ErrorText = "";
        CancelNotice = "已取消";
    }

    public void Reset()
    {
        _payload = null;
        ErrorText = "";
        CancelNotice = "";
        ClearPayloadFields();
        ClearExtractionHits();
        SearchQuery = "";
        RecomputeSearch(resetCurrent: true);
        OnPropertyChanged(nameof(HasResponse));
        OnPropertyChanged(nameof(Payload));
    }

    private void BumpVersion()
    {
        _version++;
        OnPropertyChanged(nameof(Version));
    }

    public void SetSending(bool sending) => IsSending = sending;

    public void TogglePretty()
    {
        if (_payload is null || _isBinary) return;
        Pretty = !_pretty;
        ApplyPresentation();
        RecomputeSearch(resetCurrent: false);
    }

    public void SetExtractionHits(IEnumerable<ExtractionHit> hits)
    {
        ExtractionHits.Clear();
        foreach (var hit in hits)
        {
            ExtractionHits.Add(new ExtractionHitViewModel(hit));
        }
        HasExtractionHits = ExtractionHits.Count > 0;
    }

    public void ClearExtractionHits()
    {
        ExtractionHits.Clear();
        HasExtractionHits = false;
    }

    public void SearchNext()
    {
        if (_searchSpans.Count == 0) return;
        var next = _searchCurrentIndex < 0 ? 0 : (_searchCurrentIndex + 1) % _searchSpans.Count;
        SetSearchCurrent(next);
    }

    public void SearchPrevious()
    {
        if (_searchSpans.Count == 0) return;
        var prev = _searchCurrentIndex <= 0 ? _searchSpans.Count - 1 : _searchCurrentIndex - 1;
        SetSearchCurrent(prev);
    }

    private void ApplyPayload(HttpResponsePayload response, bool historyFailed)
    {
        _payload = response;
        var status = response.Status;
        StatusBadgeText = historyFailed ? "失败" : status.ToString();
        StatusLine = historyFailed
            ? "失败"
            : string.IsNullOrWhiteSpace(response.StatusText)
                ? status.ToString()
                : $"{status} {response.StatusText}";
        StatusTone = historyFailed ? UiTone.Neutral : EnumLabels.Tone(status);
        DurationText = DisplayFormats.Duration(response.DurationMs);
        var sizeBytes = response.SizeBytes ?? Encoding.UTF8.GetByteCount(response.Body ?? "");
        SizeText = DisplayFormats.Size(sizeBytes);
        FinalUrl = response.Url ?? "";
        ContentType = response.ContentType ?? "";
        IsBinary = response.Binary;
        BinaryMediaType = string.IsNullOrWhiteSpace(response.ContentType)
            ? "application/octet-stream"
            : ContentTypeHelper.GetMediaType(response.ContentType);
        BinarySizeText = SizeText;

        HeadersText = response.Headers is null
            ? ""
            : string.Join("\n", response.Headers.Select(kv => $"{kv.Key}: {kv.Value}"));

        HasRedirects = response.Redirects is { Count: > 0 };
        RedirectLines = response.Redirects is null
            ? Array.Empty<string>()
            : response.Redirects
                .Select((hop, index) => $"{index + 1}. {hop.Status} {hop.Url} → {hop.Location}")
                .ToList();

        HasSetCookies = response.SetCookies is { Count: > 0 };
        SetCookieLines = response.SetCookies is null
            ? Array.Empty<string>()
            : response.SetCookies.Select(ev => $"{ev.Url} · {ev.Line}").ToList();

        ApplyPresentation();
        OnPropertyChanged(nameof(HasResponse));
        OnPropertyChanged(nameof(Payload));
        OnPropertyChanged(nameof(HasFinalUrl));
        OnPropertyChanged(nameof(CanSearch));
        OnPropertyChanged(nameof(CanExtract));
        OnPropertyChanged(nameof(SaveButtonLabel));
    }

    private void ApplyPresentation()
    {
        if (_payload is null || _isBinary)
        {
            BodyText = "";
            BodyError = "";
            return;
        }
        var text = _payload.Body ?? "";
        var presented = ResponseBodyFormatter.PresentBody(text, _pretty);
        BodyText = presented.Text ?? "";
        BodyError = presented.Error ?? "";
    }

    private void ClearPayloadFields()
    {
        StatusLine = "";
        StatusBadgeText = "";
        StatusTone = UiTone.Neutral;
        DurationText = "—";
        SizeText = "—";
        FinalUrl = "";
        ContentType = "";
        IsBinary = false;
        BodyText = "";
        BodyError = "";
        HeadersText = "";
        BinaryMediaType = "";
        BinarySizeText = "";
        RedirectLines = Array.Empty<string>();
        SetCookieLines = Array.Empty<string>();
        HasRedirects = false;
        HasSetCookies = false;
    }

    private void RecomputeSearch(bool resetCurrent)
    {
        if (CanSearch && !string.IsNullOrEmpty(_searchQuery))
        {
            _searchSpans = TextSearch.FindSpans(_bodyText, _searchQuery);
        }
        else
        {
            _searchSpans = Array.Empty<TextSpan>();
        }
        if (_searchSpans.Count == 0)
        {
            _searchCurrentIndex = -1;
        }
        else if (resetCurrent)
        {
            _searchCurrentIndex = 0;
        }
        else if (_searchCurrentIndex < 0 || _searchCurrentIndex >= _searchSpans.Count)
        {
            _searchCurrentIndex = 0;
        }
        NotifySearchState();
    }

    private void SetSearchCurrent(int index)
    {
        if (_searchSpans.Count == 0)
        {
            _searchCurrentIndex = -1;
        }
        else
        {
            _searchCurrentIndex = ((index % _searchSpans.Count) + _searchSpans.Count) % _searchSpans.Count;
        }
        NotifySearchState();
    }

    private void NotifySearchState()
    {
        var total = _searchSpans.Count;
        SearchMatchText = total == 0 || _searchCurrentIndex < 0
            ? "0/0"
            : $"{_searchCurrentIndex + 1}/{total}";
        if (total > 0 && _searchCurrentIndex >= 0 && _searchCurrentIndex < total)
        {
            var span = _searchSpans[_searchCurrentIndex];
            var pos = TextSearch.IndexToPos(_bodyText, span.From);
            SearchPositionText = $"第 {pos.Line + 1} 行 第 {pos.Ch + 1} 列";
        }
        else
        {
            SearchPositionText = "";
        }
        OnPropertyChanged(nameof(HighlightCurrentIndex));
        OnPropertyChanged(nameof(HasSearchMatches));
    }
}
