using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyPost.App.Shared.Display;
using TinyPost.Core.Models;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>P-02 环境编辑器（名称 / 变量 / 客户端证书 TLS / Cookie 罐）。</summary>
public sealed class EnvEditorViewModel : ObservableObject
{
    private long? _editingId;
    private string _name = "";
    private string _certPath = "";
    private string _keyPath = "";
    private string _caPath = "";
    private string _passphrase = "";
    private bool _cookiesEnabled = true;
    private string _errorText = "";
    private string _infoText = "";

    public EnvEditorViewModel(
        Func<EnvEditorViewModel, Task> save,
        Func<EnvEditorViewModel, Task> delete,
        Func<EnvEditorViewModel, Task> export,
        Action cancel,
        Func<EnvEditorViewModel, Task> pickCert,
        Func<EnvEditorViewModel, Task> pickKey,
        Func<EnvEditorViewModel, Task> pickCa)
    {
        SaveCommand = new AsyncRelayCommand(() => save(this));
        DeleteCommand = new AsyncRelayCommand(() => delete(this), () => !IsNew);
        ExportCommand = new AsyncRelayCommand(() => export(this));
        CloseCommand = new RelayCommand(cancel);
        PickCertCommand = new AsyncRelayCommand(() => pickCert(this));
        PickKeyCommand = new AsyncRelayCommand(() => pickKey(this));
        PickCaCommand = new AsyncRelayCommand(() => pickCa(this));
        LoadForNew();
    }

    public ObservableCollection<VariableRowViewModel> Variables { get; } = new();

    public ObservableCollection<CookieRowViewModel> Cookies { get; } = new();

    public IAsyncRelayCommand SaveCommand { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    public IAsyncRelayCommand ExportCommand { get; }

    public IRelayCommand CloseCommand { get; }

    public IAsyncRelayCommand PickCertCommand { get; }

    public IAsyncRelayCommand PickKeyCommand { get; }

    public IAsyncRelayCommand PickCaCommand { get; }

    public long? EditingId
    {
        get => _editingId;
        private set
        {
            if (SetProperty(ref _editingId, value))
            {
                OnPropertyChanged(nameof(IsNew));
                OnPropertyChanged(nameof(Title));
                DeleteCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool IsNew => !_editingId.HasValue;

    public string Title => IsNew ? "新建环境" : "编辑环境";

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value ?? "");
    }

    public string CertPath
    {
        get => _certPath;
        set => SetProperty(ref _certPath, value ?? "");
    }

    public string KeyPath
    {
        get => _keyPath;
        set => SetProperty(ref _keyPath, value ?? "");
    }

    public string CaPath
    {
        get => _caPath;
        set => SetProperty(ref _caPath, value ?? "");
    }

    /// <summary>客户端证书口令（仅内存，不写入数据库；TP-BR-02）。</summary>
    public string Passphrase
    {
        get => _passphrase;
        set => SetProperty(ref _passphrase, value ?? "");
    }

    public bool CookiesEnabled
    {
        get => _cookiesEnabled;
        set => SetProperty(ref _cookiesEnabled, value);
    }

    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorText);

    public string InfoText
    {
        get => _infoText;
        private set
        {
            if (SetProperty(ref _infoText, value)) OnPropertyChanged(nameof(HasInfo));
        }
    }

    public bool HasInfo => !string.IsNullOrEmpty(_infoText);

    public void SetError(string message)
    {
        InfoText = "";
        ErrorText = message ?? "";
    }

    public void SetInfo(string message)
    {
        ErrorText = "";
        InfoText = message ?? "";
    }

    public void ClearError()
    {
        ErrorText = "";
        InfoText = "";
    }

    public void LoadForEdit(EnvironmentInfo environment, string? passphrase)
    {
        EditingId = environment.Id;
        Name = environment.Name ?? "";
        CertPath = environment.Tls?.CertPath ?? "";
        KeyPath = environment.Tls?.KeyPath ?? "";
        CaPath = environment.Tls?.CaPath ?? "";
        Passphrase = passphrase ?? "";
        CookiesEnabled = environment.Cookies?.Enabled ?? true;

        ReplaceVariables(environment.Variables ?? Array.Empty<VariableItem>());
        ReplaceCookies(environment.Cookies?.Items ?? Array.Empty<StoredCookie>());
        ErrorText = "";
    }

    public void LoadForNew()
    {
        EditingId = null;
        Name = "新环境";
        CertPath = "";
        KeyPath = "";
        CaPath = "";
        Passphrase = "";
        CookiesEnabled = true;

        ReplaceVariables(new[]
        {
            new VariableItem("baseUrl", "http://127.0.0.1:8080"),
            new VariableItem("token", ""),
        });
        ReplaceCookies(Array.Empty<StoredCookie>());
        ErrorText = "";
    }

    public IReadOnlyList<VariableItem> BuildVariables() =>
        Variables.Select(r => r.ToModel()).ToList();

    public TlsConfig BuildTls() => new(CertPath, KeyPath, CaPath);

    public CookieJar BuildCookies() =>
        new(CookiesEnabled, Cookies.Select(r => r.ToModel()).ToList());

    public SaveEnvironmentInput BuildSaveInput() => new()
    {
        Id = EditingId,
        Name = Name,
        Variables = BuildVariables(),
        Tls = BuildTls(),
        Cookies = BuildCookies(),
        MakeActive = true,
    };

    public ExportEnvironmentInput BuildExportInput() =>
        new(Name.Trim(), BuildVariables(), BuildTls(), BuildCookies());

    public string SuggestedExportFileName
    {
        get
        {
            var name = Name.Trim();
            return (string.IsNullOrEmpty(name) ? "environment" : name) + ".json";
        }
    }

    private void ReplaceVariables(IEnumerable<VariableItem> items)
    {
        foreach (var row in Variables) row.Changed -= OnVariableChanged;
        Variables.Clear();
        foreach (var item in items)
        {
            var row = new VariableRowViewModel(RemoveVariable)
            {
                Key = item.Key ?? "",
                Value = item.Value ?? "",
            };
            row.Changed += OnVariableChanged;
            Variables.Add(row);
        }
        EnsureVariableTrailing();
    }

    private void EnsureVariableTrailing()
    {
        if (Variables.Count == 0 || !Variables[^1].IsEmpty) AddVariableRow();
    }

    private void AddVariableRow()
    {
        var row = new VariableRowViewModel(RemoveVariable);
        row.Changed += OnVariableChanged;
        Variables.Add(row);
    }

    private void OnVariableChanged(object? sender, EventArgs e) => EnsureVariableTrailing();

    private void RemoveVariable(VariableRowViewModel row)
    {
        row.Changed -= OnVariableChanged;
        Variables.Remove(row);
        EnsureVariableTrailing();
    }

    private void ReplaceCookies(IEnumerable<StoredCookie> items)
    {
        foreach (var row in Cookies) row.Changed -= OnCookieChanged;
        Cookies.Clear();
        foreach (var item in items)
        {
            var row = new CookieRowViewModel(RemoveCookie)
            {
                Name = item.Name ?? "",
                Value = item.Value ?? "",
                Domain = item.Domain ?? "",
                Path = string.IsNullOrEmpty(item.Path) ? "/" : item.Path,
                ExpiresText = item.Expires?.ToString() ?? "",
                Secure = item.Secure,
                HostOnly = item.HostOnly,
            };
            row.Changed += OnCookieChanged;
            Cookies.Add(row);
        }
        EnsureCookieTrailing();
    }

    private void EnsureCookieTrailing()
    {
        if (Cookies.Count == 0 || !Cookies[^1].IsEmpty) AddCookieRow();
    }

    private void AddCookieRow()
    {
        var row = new CookieRowViewModel(RemoveCookie);
        row.Changed += OnCookieChanged;
        Cookies.Add(row);
    }

    private void OnCookieChanged(object? sender, EventArgs e) => EnsureCookieTrailing();

    private void RemoveCookie(CookieRowViewModel row)
    {
        row.Changed -= OnCookieChanged;
        Cookies.Remove(row);
        EnsureCookieTrailing();
    }
}

/// <summary>P-03 cURL 导入弹窗（A-28）。</summary>
public sealed class CurlImportViewModel : ObservableObject
{
    private string _command = "";
    private string _errorText = "";

    public CurlImportViewModel(Func<CurlImportViewModel, Task> submit, Action cancel)
    {
        SubmitCommand = new AsyncRelayCommand(() => submit(this));
        CancelCommand = new RelayCommand(cancel);
    }

    public IAsyncRelayCommand SubmitCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public string Command
    {
        get => _command;
        set => SetProperty(ref _command, value ?? "");
    }

    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorText);

    public void SetError(string message) => ErrorText = message ?? "";

    public void ClearError() => ErrorText = "";

    public void Reset()
    {
        Command = "";
        ErrorText = "";
    }
}

/// <summary>P-04 提取到变量弹窗（A-25）。</summary>
public sealed class ExtractDialogViewModel : ObservableObject
{
    private string _path = "";
    private string _variable = "";
    private string _errorText = "";

    public ExtractDialogViewModel(Func<ExtractDialogViewModel, Task> submit, Action cancel)
    {
        SubmitCommand = new AsyncRelayCommand(() => submit(this));
        CancelCommand = new RelayCommand(cancel);
    }

    public IAsyncRelayCommand SubmitCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public string Path
    {
        get => _path;
        set => SetProperty(ref _path, value ?? "");
    }

    public string Variable
    {
        get => _variable;
        set => SetProperty(ref _variable, value ?? "");
    }

    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorText);

    public void SetError(string message) => ErrorText = message ?? "";

    public void ClearError() => ErrorText = "";

    public void Reset()
    {
        Path = "";
        Variable = "";
        ErrorText = "";
    }
}

/// <summary>P-05 确认对话框（A-06 / A-14 / A-44 / A-47 / A-45 便携备份合并）。</summary>
public sealed class ConfirmDialogViewModel : ObservableObject
{
    private string _title = "确认操作";
    private string _message = "";
    private string _confirmLabel = "确定";
    private string _cancelLabel = "取消";
    private bool _isDanger;

    public ConfirmDialogViewModel(Action confirm, Action cancel)
    {
        ConfirmCommand = new RelayCommand(confirm);
        CancelCommand = new RelayCommand(cancel);
    }

    public IRelayCommand ConfirmCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public string Title { get => _title; private set => SetProperty(ref _title, value); }

    public string Message { get => _message; private set => SetProperty(ref _message, value); }

    public string ConfirmLabel { get => _confirmLabel; private set => SetProperty(ref _confirmLabel, value); }

    public string CancelLabel { get => _cancelLabel; private set => SetProperty(ref _cancelLabel, value); }

    /// <summary>危险确认按钮使用 danger 语义；A-45 便携备份合并使用主按钮语义。</summary>
    public bool IsDanger
    {
        get => _isDanger;
        private set
        {
            if (SetProperty(ref _isDanger, value)) OnPropertyChanged(nameof(ConfirmTone));
        }
    }

    public UiTone ConfirmTone => _isDanger ? UiTone.Danger : UiTone.Accent;

    public void Configure(string title, string message, string confirmLabel, string cancelLabel, bool isDanger)
    {
        Title = title;
        Message = message;
        ConfirmLabel = confirmLabel;
        CancelLabel = cancelLabel;
        IsDanger = isDanger;
    }
}

/// <summary>通用文本/选择输入弹窗模型（A-04/A-05/A-11/A-12 的输入名称与选择集合）。</summary>
public sealed class PromptDialogModel
{
    public string Title { get; set; } = "输入";
    public string Message { get; set; } = "";
    public bool HasInput { get; set; } = true;
    public string InputLabel { get; set; } = "";
    public string InputValue { get; set; } = "";
    public string InputPlaceholder { get; set; } = "";
    public bool HasChoice { get; set; }
    public string ChoiceLabel { get; set; } = "";
    public IReadOnlyList<string> ChoiceOptions { get; set; } = Array.Empty<string>();
    public int SelectedChoiceIndex { get; set; }
    public string ConfirmLabel { get; set; } = "确定";
    public string CancelLabel { get; set; } = "取消";
    public bool IsDanger { get; set; }
}

public sealed record PromptDialogResult(string Value, int ChoiceIndex);

/// <summary>通用输入弹窗 ViewModel（与 P-02~P-05 同样受活动模态框互斥约束）。</summary>
public sealed class PromptDialogViewModel : ObservableObject
{
    private string _title = "输入";
    private string _message = "";
    private bool _hasInput = true;
    private string _inputLabel = "";
    private string _inputValue = "";
    private string _inputPlaceholder = "";
    private bool _hasChoice;
    private string _choiceLabel = "";
    private int _selectedChoiceIndex;
    private string _confirmLabel = "确定";
    private string _cancelLabel = "取消";
    private bool _isDanger;
    private string _errorText = "";

    public PromptDialogViewModel(Action confirm, Action cancel)
    {
        ConfirmCommand = new RelayCommand(confirm);
        CancelCommand = new RelayCommand(cancel);
    }

    public IRelayCommand ConfirmCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public ObservableCollection<string> ChoiceOptions { get; } = new();

    public string Title { get => _title; private set => SetProperty(ref _title, value); }

    public string Message
    {
        get => _message;
        private set
        {
            if (SetProperty(ref _message, value)) OnPropertyChanged(nameof(HasMessage));
        }
    }

    public bool HasMessage => !string.IsNullOrEmpty(_message);

    public bool HasInput { get => _hasInput; private set => SetProperty(ref _hasInput, value); }

    public string InputLabel
    {
        get => _inputLabel;
        private set
        {
            if (SetProperty(ref _inputLabel, value)) OnPropertyChanged(nameof(HasInputLabel));
        }
    }

    public bool HasInputLabel => !string.IsNullOrEmpty(_inputLabel);

    public string InputValue { get => _inputValue; set => SetProperty(ref _inputValue, value ?? ""); }

    public string InputPlaceholder { get => _inputPlaceholder; private set => SetProperty(ref _inputPlaceholder, value); }

    public bool HasChoice { get => _hasChoice; private set => SetProperty(ref _hasChoice, value); }

    public string ChoiceLabel
    {
        get => _choiceLabel;
        private set
        {
            if (SetProperty(ref _choiceLabel, value)) OnPropertyChanged(nameof(HasChoiceLabel));
        }
    }

    public bool HasChoiceLabel => !string.IsNullOrEmpty(_choiceLabel);

    public int SelectedChoiceIndex
    {
        get => _selectedChoiceIndex;
        set => SetProperty(ref _selectedChoiceIndex, value);
    }

    public string ConfirmLabel { get => _confirmLabel; private set => SetProperty(ref _confirmLabel, value); }

    public string CancelLabel { get => _cancelLabel; private set => SetProperty(ref _cancelLabel, value); }

    public bool IsDanger
    {
        get => _isDanger;
        private set
        {
            if (SetProperty(ref _isDanger, value)) OnPropertyChanged(nameof(ConfirmTone));
        }
    }

    public UiTone ConfirmTone => _isDanger ? UiTone.Danger : UiTone.Accent;

    public string ErrorText
    {
        get => _errorText;
        private set
        {
            if (SetProperty(ref _errorText, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(_errorText);

    public void Configure(PromptDialogModel model)
    {
        Title = model.Title;
        Message = model.Message;
        HasInput = model.HasInput;
        InputLabel = model.InputLabel;
        InputValue = model.InputValue;
        InputPlaceholder = model.InputPlaceholder;
        HasChoice = model.HasChoice;
        ChoiceLabel = model.ChoiceLabel;
        ChoiceOptions.Clear();
        foreach (var option in model.ChoiceOptions) ChoiceOptions.Add(option);
        SelectedChoiceIndex = model.ChoiceOptions.Count == 0
            ? 0
            : Math.Clamp(model.SelectedChoiceIndex, 0, model.ChoiceOptions.Count - 1);
        ConfirmLabel = model.ConfirmLabel;
        CancelLabel = model.CancelLabel;
        IsDanger = model.IsDanger;
        ErrorText = "";
    }

    public void SetError(string message) => ErrorText = message ?? "";
}
