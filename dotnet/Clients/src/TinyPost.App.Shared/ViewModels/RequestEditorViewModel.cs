using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TinyPost.App.Shared.Display;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>请求编辑器草稿（方法 / URL / 查询参数 / Headers / Body / Auth / 提取规则 / 保存绑定）。</summary>
public sealed class RequestEditorViewModel : ObservableObject
{
    public const int AuthTab = 0;
    public const int ParamsTab = 1;
    public const int HeadersTab = 2;
    public const int BodyTab = 3;
    public const int ExtractTab = 4;

    private readonly Func<Task<string?>>? _pickFilePath;

    private string _url = "";
    private HttpMethod _method = HttpMethod.GET;
    private string _body = "";
    private BodyMode _bodyMode = BodyMode.Raw;
    private AuthType _authType = AuthType.None;
    private string _bearerToken = "";
    private string _basicUsername = "";
    private string _basicPassword = "";
    private string _apiKeyKey = "";
    private string _apiKeyValue = "";
    private bool _runEnabled = true;
    private int _selectedTabIndex = HeadersTab;

    private long? _boundSavedId;
    private long? _boundCollectionId;
    private string _boundName = "";
    private string _boundCollectionName = "";

    private bool _loading;
    private bool _syncingUrl;

    private bool _hasPreviewResponse;
    private string _previewBody = "";
    private string _extractionPreviewText = "";

    public RequestEditorViewModel(Func<Task<string?>>? pickFilePath = null)
    {
        _pickFilePath = pickFilePath;
        ResetToInitialDraft();
    }

    public event EventHandler<bool>? RunEnabledChangedByUser;

    public ObservableCollection<QueryRowViewModel> QueryRows { get; } = new();

    public ObservableCollection<HeaderRowViewModel> HeaderRows { get; } = new();

    public ObservableCollection<FormFieldRowViewModel> FormFieldRows { get; } = new();

    public ObservableCollection<UrlEncodedRowViewModel> UrlEncodedRows { get; } = new();

    public ObservableCollection<ExtractRuleRowViewModel> ExtractorRows { get; } = new();

    public IReadOnlyList<string> MethodLabels => EnumLabels.MethodLabels;

    public IReadOnlyList<string> AuthTypeLabels => EnumLabels.AuthTypeLabels;

    public IReadOnlyList<string> BodyModeLabels => EnumLabels.BodyModeLabels;

    public HttpMethod Method
    {
        get => _method;
        set
        {
            if (SetProperty(ref _method, value))
            {
                OnPropertyChanged(nameof(SelectedMethodIndex));
                OnPropertyChanged(nameof(IsBodyDisabled));
                OnPropertyChanged(nameof(IsBodyEnabled));
            }
        }
    }

    public int SelectedMethodIndex
    {
        get => EnumLabels.IndexOf(EnumLabels.Methods, _method);
        set
        {
            if (value >= 0 && value < EnumLabels.Methods.Count) Method = EnumLabels.Methods[value];
        }
    }

    /// <summary>GET / HEAD 不发送请求体（Body Tab 体控件禁用并显示提示）。</summary>
    public bool IsBodyDisabled => _method is HttpMethod.GET or HttpMethod.HEAD;

    public bool IsBodyEnabled => !IsBodyDisabled;

    public string Url
    {
        get => _url;
        set
        {
            var next = value ?? "";
            if (_url == next) return;
            _url = next;
            OnPropertyChanged();
            if (!_loading && !_syncingUrl)
            {
                _syncingUrl = true;
                try
                {
                    RebuildQueryFromUrl();
                }
                finally
                {
                    _syncingUrl = false;
                }
            }
        }
    }

    public string Body
    {
        get => _body;
        set => SetProperty(ref _body, value ?? "");
    }

    public BodyMode BodyMode
    {
        get => _bodyMode;
        set
        {
            if (SetProperty(ref _bodyMode, value))
            {
                OnPropertyChanged(nameof(SelectedBodyModeIndex));
                OnPropertyChanged(nameof(IsRawBody));
                OnPropertyChanged(nameof(IsFormDataBody));
                OnPropertyChanged(nameof(IsUrlEncodedBody));
            }
        }
    }

    public int SelectedBodyModeIndex
    {
        get => EnumLabels.IndexOf(EnumLabels.BodyModes, _bodyMode);
        set
        {
            if (value >= 0 && value < EnumLabels.BodyModes.Count) BodyMode = EnumLabels.BodyModes[value];
        }
    }

    public bool IsRawBody => _bodyMode == BodyMode.Raw;

    public bool IsFormDataBody => _bodyMode == BodyMode.FormData;

    public bool IsUrlEncodedBody => _bodyMode == BodyMode.UrlEncoded;

    public AuthType AuthType
    {
        get => _authType;
        set
        {
            if (SetProperty(ref _authType, value))
            {
                OnPropertyChanged(nameof(SelectedAuthTypeIndex));
                OnPropertyChanged(nameof(IsBearerAuth));
                OnPropertyChanged(nameof(IsBasicAuth));
                OnPropertyChanged(nameof(IsApiKeyAuth));
            }
        }
    }

    public int SelectedAuthTypeIndex
    {
        get => EnumLabels.IndexOf(EnumLabels.AuthTypes, _authType);
        set
        {
            if (value >= 0 && value < EnumLabels.AuthTypes.Count) AuthType = EnumLabels.AuthTypes[value];
        }
    }

    public bool IsBearerAuth => _authType == AuthType.Bearer;

    public bool IsBasicAuth => _authType == AuthType.Basic;

    public bool IsApiKeyAuth => _authType == AuthType.ApiKey;

    public string BearerToken
    {
        get => _bearerToken;
        set => SetProperty(ref _bearerToken, value ?? "");
    }

    public string BasicUsername
    {
        get => _basicUsername;
        set => SetProperty(ref _basicUsername, value ?? "");
    }

    public string BasicPassword
    {
        get => _basicPassword;
        set => SetProperty(ref _basicPassword, value ?? "");
    }

    public string ApiKeyKey
    {
        get => _apiKeyKey;
        set => SetProperty(ref _apiKeyKey, value ?? "");
    }

    public string ApiKeyValue
    {
        get => _apiKeyValue;
        set => SetProperty(ref _apiKeyValue, value ?? "");
    }

    public bool RunEnabled
    {
        get => _runEnabled;
        set
        {
            if (SetProperty(ref _runEnabled, value) && !_loading)
            {
                RunEnabledChangedByUser?.Invoke(this, value);
            }
        }
    }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set
        {
            var next = Math.Clamp(value, 0, 4);
            SetProperty(ref _selectedTabIndex, next);
        }
    }

    public long? BoundSavedId => _boundSavedId;

    public long? BoundCollectionId => _boundCollectionId;

    public string BoundName => _boundName;

    public string BoundCollectionName => _boundCollectionName;

    public bool IsBound => _boundSavedId.HasValue;

    public string BindingSummary =>
        IsBound && !string.IsNullOrEmpty(_boundName)
            ? string.IsNullOrEmpty(_boundCollectionName)
                ? $"正在编辑：{_boundName}"
                : $"正在编辑：{_boundName} · {_boundCollectionName}"
            : "";

    public string SaveButtonLabel => IsBound ? "覆盖保存" : "保存";

    public string ExtractionPreviewText
    {
        get => _extractionPreviewText;
        private set
        {
            if (SetProperty(ref _extractionPreviewText, value))
            {
                OnPropertyChanged(nameof(HasExtractionPreview));
            }
        }
    }

    public bool HasExtractionPreview => !string.IsNullOrEmpty(_extractionPreviewText);

    /// <summary>恢复 PageSpec 约定的编辑器初始草稿（新请求）。</summary>
    public void ResetToInitialDraft()
    {
        _loading = true;
        try
        {
            ClearBindingCore();
            Method = HttpMethod.GET;
            var initialUrl = "{{baseUrl}}/api/health";
            Url = initialUrl;
            ReplaceQuery(QueryBuilder.QueryFromUrl(initialUrl));

            ReplaceHeaders(new[]
            {
                new HeaderItem("Accept", "application/json", true),
            });

            Body = "";
            BodyMode = BodyMode.Raw;
            ReplaceFormFields(Array.Empty<FormField>());
            ReplaceUrlEncoded(Array.Empty<UrlEncodedField>());
            ReplaceExtractors(Array.Empty<ExtractRule>());
            RunEnabled = true;

            AuthType = AuthType.None;
            BearerToken = "";
            BasicUsername = "";
            BasicPassword = "";
            ApiKeyKey = "";
            ApiKeyValue = "";

            _selectedTabIndex = HeadersTab;
            OnPropertyChanged(nameof(SelectedTabIndex));
        }
        finally
        {
            _loading = false;
        }
        RecomputeExtractionPreview();
        NotifyBindingChanged();
    }

    /// <summary>把已保存请求项 / 历史条目的请求定义载入编辑器（已加载 DTO 绑定，无新服务调用）。</summary>
    public void LoadDefinition(RequestDefinition definition)
    {
        _loading = true;
        try
        {
            Method = definition.Method;

            IReadOnlyList<QueryItem> queryItems;
            if (definition.Query is { Count: > 0 })
            {
                queryItems = QueryBuilder.WithTrailingEmpty(definition.Query);
                Url = QueryBuilder.BuildUrl(definition.Url ?? "", queryItems);
            }
            else
            {
                Url = definition.Url ?? "";
                queryItems = QueryBuilder.QueryFromUrl(definition.Url ?? "");
            }
            ReplaceQuery(queryItems);

            ReplaceHeaders(definition.Headers ?? Array.Empty<HeaderItem>());
            Body = definition.Body ?? "";
            var meta = definition.Meta ?? RequestMeta.Default;
            BodyMode = meta.BodyMode;
            ReplaceFormFields(meta.FormFields ?? Array.Empty<FormField>());
            ReplaceUrlEncoded(meta.UrlEncodedFields ?? Array.Empty<UrlEncodedField>());
            ReplaceExtractors(meta.Extractors ?? Array.Empty<ExtractRule>());
            RunEnabled = meta.RunEnabled;

            AuthType = definition.Auth?.Type ?? AuthType.None;
            BearerToken = definition.Auth?.BearerToken ?? "";
            BasicUsername = definition.Auth?.BasicUsername ?? "";
            BasicPassword = definition.Auth?.BasicPassword ?? "";
            ApiKeyKey = definition.Auth?.ApiKeyKey ?? "";
            ApiKeyValue = definition.Auth?.ApiKeyValue ?? "";

            _selectedTabIndex = HeadersTab;
            OnPropertyChanged(nameof(SelectedTabIndex));
        }
        finally
        {
            _loading = false;
        }
        RecomputeExtractionPreview();
    }

    /// <summary>把 cURL 解析结果回填编辑器（保留当前提取规则 / 参与运行标记 / 已保存绑定）。</summary>
    public void LoadFromCurl(ParsedCurl parsed)
    {
        _loading = true;
        try
        {
            Method = parsed.Method;
            Url = parsed.Url ?? "";
            ReplaceQuery(QueryBuilder.QueryFromUrl(parsed.Url ?? ""));
            ReplaceHeaders(parsed.Headers ?? Array.Empty<HeaderItem>());
            Body = parsed.Body ?? "";
            BodyMode = parsed.BodyMode;
            ReplaceFormFields(parsed.FormFields ?? Array.Empty<FormField>());
            ReplaceUrlEncoded(parsed.UrlEncodedFields ?? Array.Empty<UrlEncodedField>());

            var auth = parsed.Auth ?? new AuthConfig();
            AuthType = auth.Type;
            BearerToken = auth.BearerToken ?? "";
            BasicUsername = auth.BasicUsername ?? "";
            BasicPassword = auth.BasicPassword ?? "";
            ApiKeyKey = auth.ApiKeyKey ?? "";
            ApiKeyValue = auth.ApiKeyValue ?? "";

            _selectedTabIndex = parsed.BodyMode != BodyMode.Raw || !string.IsNullOrEmpty(parsed.Body)
                ? BodyTab
                : HeadersTab;
            OnPropertyChanged(nameof(SelectedTabIndex));
        }
        finally
        {
            _loading = false;
        }
        RecomputeExtractionPreview();
    }

    /// <summary>根据当前编辑器草稿构造请求定义（用于保存 / 发送 / 复制 cURL）。</summary>
    public RequestDefinition BuildDefinition() => new()
    {
        Method = _method,
        Url = _url,
        Headers = HeaderRows
            .Where(r => !string.IsNullOrWhiteSpace(r.Key))
            .Select(r => new HeaderItem(r.Key, r.Value, r.Enabled))
            .ToList(),
        Body = _body,
        Auth = BuildAuth(),
        Query = QueryRows
            .Where(r => !string.IsNullOrWhiteSpace(r.Key) || !string.IsNullOrEmpty(r.Value) || !r.Enabled)
            .Select(r => new QueryItem(r.Key, r.Value, r.Enabled))
            .ToList(),
        Meta = new RequestMeta
        {
            BodyMode = _bodyMode,
            FormFields = FormFieldRows.Where(r => !r.IsEmpty).Select(r => r.ToModel()).ToList(),
            UrlEncodedFields = UrlEncodedRows.Where(r => !r.IsEmpty).Select(r => r.ToModel()).ToList(),
            Extractors = ExtractorRows.Where(r => !r.IsEmpty).Select(r => r.ToModel()).ToList(),
            RunEnabled = _runEnabled,
        },
    };

    public AuthConfig BuildAuth() => new()
    {
        Type = _authType,
        BearerToken = NullIfEmpty(_bearerToken),
        BasicUsername = NullIfEmpty(_basicUsername),
        BasicPassword = NullIfEmpty(_basicPassword),
        ApiKeyKey = NullIfEmpty(_apiKeyKey),
        ApiKeyValue = NullIfEmpty(_apiKeyValue),
    };

    public void SetBinding(long savedId, long? collectionId, string name, string collectionName)
    {
        _boundSavedId = savedId;
        _boundCollectionId = collectionId;
        _boundName = name ?? "";
        _boundCollectionName = collectionName ?? "";
        NotifyBindingChanged();
    }

    public void ClearBinding()
    {
        ClearBindingCore();
        NotifyBindingChanged();
    }

    public void UpdateBoundName(string name)
    {
        if (!IsBound) return;
        _boundName = name ?? "";
        NotifyBindingChanged();
    }

    public void UpdateBoundCollectionName(string collectionName)
    {
        if (!IsBound) return;
        _boundCollectionName = collectionName ?? "";
        NotifyBindingChanged();
    }

    public void UpdateBoundCollection(long? collectionId, string collectionName)
    {
        _boundCollectionId = collectionId;
        _boundCollectionName = collectionName ?? "";
        NotifyBindingChanged();
    }

    /// <summary>外部持久化（如侧栏「参与运行」开关）后同步编辑器开关，不触发用户变更回写。</summary>
    public void SetRunEnabledSilently(bool value)
    {
        _loading = true;
        try
        {
            RunEnabled = value;
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>响应区当前响应体变化时更新提取规则试算结果（A-32；二进制/无响应不试算）。</summary>
    public void SetPreviewResponse(string? body, bool isBinary)
    {
        _hasPreviewResponse = body is not null && !isBinary;
        _previewBody = body ?? "";
        RecomputeExtractionPreview();
    }

    private void ClearBindingCore()
    {
        _boundSavedId = null;
        _boundCollectionId = null;
        _boundName = "";
        _boundCollectionName = "";
    }

    private void NotifyBindingChanged()
    {
        OnPropertyChanged(nameof(BoundSavedId));
        OnPropertyChanged(nameof(BoundCollectionId));
        OnPropertyChanged(nameof(BoundName));
        OnPropertyChanged(nameof(BoundCollectionName));
        OnPropertyChanged(nameof(IsBound));
        OnPropertyChanged(nameof(BindingSummary));
        OnPropertyChanged(nameof(SaveButtonLabel));
    }

    // ---------- URL / Query 双向同步（A-17） ----------

    private IReadOnlyList<QueryItem> CurrentQueryItems() =>
        QueryRows.Select(r => r.ToItem()).ToList();

    private void RebuildQueryFromUrl()
    {
        var merged = QueryBuilder.MergeQueryFromUrl(_url, CurrentQueryItems());
        ReplaceQuery(merged);
    }

    private void ReplaceQuery(IEnumerable<QueryItem> items)
    {
        foreach (var row in QueryRows) row.Changed -= OnQueryRowChanged;
        QueryRows.Clear();
        foreach (var item in items)
        {
            var row = new QueryRowViewModel(RemoveQueryRow)
            {
                Key = item.Key ?? "",
                Value = item.Value ?? "",
                Enabled = item.Enabled,
            };
            row.Changed += OnQueryRowChanged;
            QueryRows.Add(row);
        }
        EnsureQueryTrailingEmpty();
    }

    private void EnsureQueryTrailingEmpty()
    {
        if (QueryRows.Count == 0 || !QueryRows[^1].IsEmpty)
        {
            var row = new QueryRowViewModel(RemoveQueryRow);
            row.Changed += OnQueryRowChanged;
            QueryRows.Add(row);
        }
    }

    private void OnQueryRowChanged(object? sender, EventArgs e)
    {
        if (_loading || _syncingUrl) return;
        EnsureQueryTrailingEmpty();
        _syncingUrl = true;
        try
        {
            SyncUrlFromQuery();
        }
        finally
        {
            _syncingUrl = false;
        }
    }

    private void RemoveQueryRow(QueryRowViewModel row)
    {
        row.Changed -= OnQueryRowChanged;
        QueryRows.Remove(row);
        EnsureQueryTrailingEmpty();
        _syncingUrl = true;
        try
        {
            SyncUrlFromQuery();
        }
        finally
        {
            _syncingUrl = false;
        }
    }

    private void SyncUrlFromQuery()
    {
        var built = QueryBuilder.BuildUrl(_url, CurrentQueryItems());
        if (built == _url) return;
        _url = built;
        OnPropertyChanged(nameof(Url));
    }

    // ---------- Headers ----------

    private void ReplaceHeaders(IEnumerable<HeaderItem> items)
    {
        foreach (var row in HeaderRows) row.Changed -= OnHeaderRowChanged;
        HeaderRows.Clear();
        foreach (var item in items)
        {
            var row = new HeaderRowViewModel(RemoveHeaderRow)
            {
                Key = item.Key ?? "",
                Value = item.Value ?? "",
                Enabled = item.Enabled,
            };
            row.Changed += OnHeaderRowChanged;
            HeaderRows.Add(row);
        }
        EnsureHeaderTrailingEmpty();
    }

    private void EnsureHeaderTrailingEmpty()
    {
        if (HeaderRows.Count == 0 || !HeaderRows[^1].IsEmpty)
        {
            var row = new HeaderRowViewModel(RemoveHeaderRow);
            row.Changed += OnHeaderRowChanged;
            HeaderRows.Add(row);
        }
    }

    private void OnHeaderRowChanged(object? sender, EventArgs e) => EnsureHeaderTrailingEmpty();

    private void RemoveHeaderRow(HeaderRowViewModel row)
    {
        row.Changed -= OnHeaderRowChanged;
        HeaderRows.Remove(row);
        EnsureHeaderTrailingEmpty();
    }

    // ---------- Form fields ----------

    private void ReplaceFormFields(IEnumerable<FormField> items)
    {
        foreach (var row in FormFieldRows) row.Changed -= OnFormFieldRowChanged;
        FormFieldRows.Clear();
        foreach (var item in items)
        {
            var row = new FormFieldRowViewModel(RemoveFormFieldRow, PickFormFileAsync)
            {
                Key = item.Key ?? "",
                Type = item.Type,
                Value = item.Value ?? "",
                FileName = item.FileName ?? "",
                ContentType = item.ContentType ?? "",
                Enabled = item.Enabled,
            };
            row.Changed += OnFormFieldRowChanged;
            FormFieldRows.Add(row);
        }
        EnsureFormFieldTrailingEmpty();
    }

    private void EnsureFormFieldTrailingEmpty()
    {
        if (FormFieldRows.Count == 0 || !FormFieldRows[^1].IsEmpty)
        {
            var row = new FormFieldRowViewModel(RemoveFormFieldRow, PickFormFileAsync);
            row.Changed += OnFormFieldRowChanged;
            FormFieldRows.Add(row);
        }
    }

    private void OnFormFieldRowChanged(object? sender, EventArgs e) => EnsureFormFieldTrailingEmpty();

    private void RemoveFormFieldRow(FormFieldRowViewModel row)
    {
        row.Changed -= OnFormFieldRowChanged;
        FormFieldRows.Remove(row);
        EnsureFormFieldTrailingEmpty();
    }

    private async Task PickFormFileAsync(FormFieldRowViewModel row)
    {
        if (_pickFilePath is null) return;
        var path = await _pickFilePath();
        if (string.IsNullOrEmpty(path)) return;
        row.Type = FormFieldType.File;
        row.Value = path;
        if (string.IsNullOrWhiteSpace(row.FileName))
        {
            row.FileName = FileBaseName(path);
        }
    }

    private static string FileBaseName(string path)
    {
        var parts = path.Split('/', '\\');
        return parts.Length == 0 ? path : parts[^1];
    }

    // ---------- urlencoded fields ----------

    private void ReplaceUrlEncoded(IEnumerable<UrlEncodedField> items)
    {
        foreach (var row in UrlEncodedRows) row.Changed -= OnUrlEncodedRowChanged;
        UrlEncodedRows.Clear();
        foreach (var item in items)
        {
            var row = new UrlEncodedRowViewModel(RemoveUrlEncodedRow)
            {
                Key = item.Key ?? "",
                Value = item.Value ?? "",
                Enabled = item.Enabled,
            };
            row.Changed += OnUrlEncodedRowChanged;
            UrlEncodedRows.Add(row);
        }
        EnsureUrlEncodedTrailingEmpty();
    }

    private void EnsureUrlEncodedTrailingEmpty()
    {
        if (UrlEncodedRows.Count == 0 || !UrlEncodedRows[^1].IsEmpty)
        {
            var row = new UrlEncodedRowViewModel(RemoveUrlEncodedRow);
            row.Changed += OnUrlEncodedRowChanged;
            UrlEncodedRows.Add(row);
        }
    }

    private void OnUrlEncodedRowChanged(object? sender, EventArgs e) => EnsureUrlEncodedTrailingEmpty();

    private void RemoveUrlEncodedRow(UrlEncodedRowViewModel row)
    {
        row.Changed -= OnUrlEncodedRowChanged;
        UrlEncodedRows.Remove(row);
        EnsureUrlEncodedTrailingEmpty();
    }

    // ---------- Extract rules ----------

    private void ReplaceExtractors(IEnumerable<ExtractRule> items)
    {
        foreach (var row in ExtractorRows) row.Changed -= OnExtractorRowChanged;
        ExtractorRows.Clear();
        foreach (var item in items)
        {
            var row = new ExtractRuleRowViewModel(RemoveExtractorRow)
            {
                Path = item.Path ?? "",
                Variable = item.Variable ?? "",
                Enabled = item.Enabled,
            };
            row.Changed += OnExtractorRowChanged;
            ExtractorRows.Add(row);
        }
        EnsureExtractorTrailingEmpty();
    }

    private void EnsureExtractorTrailingEmpty()
    {
        if (ExtractorRows.Count == 0 || !ExtractorRows[^1].IsEmpty)
        {
            var row = new ExtractRuleRowViewModel(RemoveExtractorRow);
            row.Changed += OnExtractorRowChanged;
            ExtractorRows.Add(row);
        }
    }

    private void OnExtractorRowChanged(object? sender, EventArgs e)
    {
        EnsureExtractorTrailingEmpty();
        RecomputeExtractionPreview();
    }

    private void RemoveExtractorRow(ExtractRuleRowViewModel row)
    {
        row.Changed -= OnExtractorRowChanged;
        ExtractorRows.Remove(row);
        EnsureExtractorTrailingEmpty();
        RecomputeExtractionPreview();
    }

    private void RecomputeExtractionPreview()
    {
        try
        {
            var rules = ExtractorRows.Where(r => !r.IsEmpty).Select(r => r.ToModel()).ToList();
            if (rules.Count == 0 || !_hasPreviewResponse)
            {
                ExtractionPreviewText = "";
                return;
            }
            var hits = JsonPathEvaluator.ExtractByRules(_previewBody, rules);
            ExtractionPreviewText = string.Join("\n", hits.Select(DisplayFormats.Hit));
        }
        catch (Exception)
        {
            ExtractionPreviewText = "";
        }
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;
}
