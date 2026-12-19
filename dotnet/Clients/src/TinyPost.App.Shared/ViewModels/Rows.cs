using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TinyPost.App.Shared.Display;
using TinyPost.Core.Models;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>可编辑行基类：属性变化时通知所属表单补齐尾行或同步 URL。</summary>
public abstract class RowViewModel : ObservableObject
{
    public event EventHandler? Changed;

    protected bool SetRow<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}

public sealed class HeaderRowViewModel : RowViewModel
{
    private string _key = "";
    private string _value = "";
    private bool _enabled = true;

    public HeaderRowViewModel(Action<HeaderRowViewModel>? remove = null)
    {
        RemoveCommand = new RelayCommand(() => remove?.Invoke(this));
    }

    public string Key { get => _key; set => SetRow(ref _key, value ?? ""); }

    public string Value { get => _value; set => SetRow(ref _value, value ?? ""); }

    public bool Enabled { get => _enabled; set => SetRow(ref _enabled, value); }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Key) && string.IsNullOrEmpty(Value);

    public IRelayCommand RemoveCommand { get; }
}

public sealed class QueryRowViewModel : RowViewModel
{
    private string _key = "";
    private string _value = "";
    private bool _enabled = true;

    public QueryRowViewModel(Action<QueryRowViewModel>? remove = null)
    {
        RemoveCommand = new RelayCommand(() => remove?.Invoke(this));
    }

    public string Key { get => _key; set => SetRow(ref _key, value ?? ""); }

    public string Value { get => _value; set => SetRow(ref _value, value ?? ""); }

    public bool Enabled { get => _enabled; set => SetRow(ref _enabled, value); }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Key) && string.IsNullOrEmpty(Value) && Enabled;

    public IRelayCommand RemoveCommand { get; }

    public QueryItem ToItem() => new(Key, Value, Enabled);
}

public sealed class FormFieldRowViewModel : RowViewModel
{
    private string _key = "";
    private FormFieldType _type = FormFieldType.Text;
    private string _value = "";
    private string _fileName = "";
    private string _contentType = "";
    private bool _enabled = true;

    public FormFieldRowViewModel(Action<FormFieldRowViewModel>? remove = null, Func<FormFieldRowViewModel, Task>? pickFile = null)
    {
        RemoveCommand = new RelayCommand(() => remove?.Invoke(this));
        PickFileCommand = new AsyncRelayCommand(() => pickFile?.Invoke(this) ?? Task.CompletedTask);
    }

    public IReadOnlyList<string> TypeLabels => EnumLabels.FormFieldTypeLabels;

    public string Key { get => _key; set => SetRow(ref _key, value ?? ""); }

    public FormFieldType Type
    {
        get => _type;
        set
        {
            if (SetRow(ref _type, value))
            {
                OnPropertyChanged(nameof(TypeIndex));
                OnPropertyChanged(nameof(IsFile));
                OnPropertyChanged(nameof(IsText));
            }
        }
    }

    public int TypeIndex
    {
        get => EnumLabels.IndexOf(EnumLabels.FormFieldTypes, _type);
        set
        {
            if (value >= 0 && value < EnumLabels.FormFieldTypes.Count) Type = EnumLabels.FormFieldTypes[value];
        }
    }

    public bool IsFile => _type == FormFieldType.File;

    public bool IsText => _type != FormFieldType.File;

    public string Value { get => _value; set => SetRow(ref _value, value ?? ""); }

    public string FileName { get => _fileName; set => SetRow(ref _fileName, value ?? ""); }

    public string ContentType { get => _contentType; set => SetRow(ref _contentType, value ?? ""); }

    public bool Enabled { get => _enabled; set => SetRow(ref _enabled, value); }

    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Key) &&
        string.IsNullOrEmpty(Value) &&
        string.IsNullOrWhiteSpace(FileName) &&
        string.IsNullOrWhiteSpace(ContentType);

    public IRelayCommand RemoveCommand { get; }

    public IAsyncRelayCommand PickFileCommand { get; }

    public FormField ToModel() => new(
        Key,
        Type,
        Value,
        string.IsNullOrEmpty(FileName) ? null : FileName,
        string.IsNullOrEmpty(ContentType) ? null : ContentType,
        Enabled);
}

public sealed class UrlEncodedRowViewModel : RowViewModel
{
    private string _key = "";
    private string _value = "";
    private bool _enabled = true;

    public UrlEncodedRowViewModel(Action<UrlEncodedRowViewModel>? remove = null)
    {
        RemoveCommand = new RelayCommand(() => remove?.Invoke(this));
    }

    public string Key { get => _key; set => SetRow(ref _key, value ?? ""); }

    public string Value { get => _value; set => SetRow(ref _value, value ?? ""); }

    public bool Enabled { get => _enabled; set => SetRow(ref _enabled, value); }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Key) && string.IsNullOrEmpty(Value);

    public IRelayCommand RemoveCommand { get; }

    public UrlEncodedField ToModel() => new(Key, Value, Enabled);
}

public sealed class ExtractRuleRowViewModel : RowViewModel
{
    private string _path = "";
    private string _variable = "";
    private bool _enabled = true;

    public ExtractRuleRowViewModel(Action<ExtractRuleRowViewModel>? remove = null)
    {
        RemoveCommand = new RelayCommand(() => remove?.Invoke(this));
    }

    public string Path { get => _path; set => SetRow(ref _path, value ?? ""); }

    public string Variable { get => _variable; set => SetRow(ref _variable, value ?? ""); }

    public bool Enabled { get => _enabled; set => SetRow(ref _enabled, value); }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Path) && string.IsNullOrWhiteSpace(Variable);

    public IRelayCommand RemoveCommand { get; }

    public ExtractRule ToModel() => new(Path, Variable, Enabled);
}

public sealed class VariableRowViewModel : RowViewModel
{
    private string _key = "";
    private string _value = "";

    public VariableRowViewModel(Action<VariableRowViewModel>? remove = null)
    {
        RemoveCommand = new RelayCommand(() => remove?.Invoke(this));
    }

    public string Key { get => _key; set => SetRow(ref _key, value ?? ""); }

    public string Value { get => _value; set => SetRow(ref _value, value ?? ""); }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Key) && string.IsNullOrEmpty(Value);

    public IRelayCommand RemoveCommand { get; }

    public VariableItem ToModel() => new(Key, Value);
}

public sealed class CookieRowViewModel : RowViewModel
{
    private string _name = "";
    private string _value = "";
    private string _domain = "";
    private string _path = "/";
    private string _expiresText = "";
    private bool _secure;
    private bool _hostOnly = true;

    public CookieRowViewModel(Action<CookieRowViewModel>? remove = null)
    {
        RemoveCommand = new RelayCommand(() => remove?.Invoke(this));
    }

    public string Name { get => _name; set => SetRow(ref _name, value ?? ""); }

    public string Value { get => _value; set => SetRow(ref _value, value ?? ""); }

    public string Domain { get => _domain; set => SetRow(ref _domain, value ?? ""); }

    public string Path { get => _path; set => SetRow(ref _path, value ?? ""); }

    /// <summary>过期时间（毫秒时间戳）文本输入；空或非法值保存为 null。</summary>
    public string ExpiresText { get => _expiresText; set => SetRow(ref _expiresText, value ?? ""); }

    public bool Secure { get => _secure; set => SetRow(ref _secure, value); }

    public bool HostOnly { get => _hostOnly; set => SetRow(ref _hostOnly, value); }

    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Name) &&
        string.IsNullOrEmpty(Value) &&
        string.IsNullOrWhiteSpace(Domain) &&
        (string.IsNullOrEmpty(Path) || Path == "/") &&
        string.IsNullOrWhiteSpace(ExpiresText) &&
        !Secure &&
        HostOnly;

    public IRelayCommand RemoveCommand { get; }

    public long? ParsedExpires => long.TryParse(ExpiresText.Trim(), out var value) ? value : null;

    public StoredCookie ToModel() => new(
        Name,
        Value,
        Domain,
        string.IsNullOrWhiteSpace(Path) ? "/" : Path,
        ParsedExpires,
        Secure,
        HostOnly);
}
