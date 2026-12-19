using TinyPost.App.Shared.Display;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>顶栏设置（A-02）、环境切换（A-37）、环境编辑器（A-34~A-41）与平台文件对话框调用。</summary>
public sealed partial class MainViewModel
{
    // ---------- 设置（A-02） ----------

    private void ApplySettings(AppSettings settings)
    {
        _settings = settings ?? AppSettings.Default;
        _suppressSettingsSave = true;
        try
        {
            TimeoutSeconds = Math.Clamp((int)Math.Round(_settings.TimeoutMs / 1000.0), 1, 300);
            FollowRedirects = _settings.FollowRedirects;
            Insecure = _settings.Insecure;
        }
        finally
        {
            _suppressSettingsSave = false;
        }
        UpdateActiveTlsSummary();
    }

    private void SetInsecureCore(bool value)
    {
        if (SetProperty(ref _insecure, value, nameof(Insecure)))
        {
            OnPropertyChanged(nameof(IsInsecureWarningVisible));
            UpdateActiveTlsSummary();
        }
    }

    private async Task SaveSettingsFromUiAsync(int? timeoutSeconds, bool? followRedirects, bool? insecure)
    {
        if (IsRestoring) return;
        if (_savingSettings)
        {
            RevertSettingsUiFromState();
            return;
        }
        var current = _settings;
        var nextTimeout = timeoutSeconds.HasValue
            ? Math.Clamp(timeoutSeconds.Value, 1, 300)
            : Math.Clamp((int)Math.Round(current.TimeoutMs / 1000.0), 1, 300);
        var next = new AppSettings(
            nextTimeout * 1000,
            insecure ?? current.Insecure,
            followRedirects ?? current.FollowRedirects);

        _savingSettings = true;
        try
        {
            await _core.Settings.SaveAsync(next);
            _settings = next;
            _suppressSettingsSave = true;
            try
            {
                TimeoutSeconds = nextTimeout;
                FollowRedirects = next.FollowRedirects;
                Insecure = next.Insecure;
            }
            finally
            {
                _suppressSettingsSave = false;
            }
            UpdateActiveTlsSummary();
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
            RevertSettingsUiFromState();
        }
        catch (Exception)
        {
            ShowToast("设置保存失败，请重试", UiTone.Danger);
            RevertSettingsUiFromState();
        }
        finally
        {
            _savingSettings = false;
        }
    }

    private void RevertSettingsUiFromState()
    {
        _suppressSettingsSave = true;
        try
        {
            TimeoutSeconds = Math.Clamp((int)Math.Round(_settings.TimeoutMs / 1000.0), 1, 300);
            FollowRedirects = _settings.FollowRedirects;
            Insecure = _settings.Insecure;
        }
        finally
        {
            _suppressSettingsSave = false;
        }
        OnPropertyChanged(nameof(TimeoutSeconds));
        OnPropertyChanged(nameof(FollowRedirects));
        OnPropertyChanged(nameof(Insecure));
        OnPropertyChanged(nameof(IsInsecureWarningVisible));
        UpdateActiveTlsSummary();
    }

    // ---------- 环境刷新与切换（A-37） ----------

    private async Task RefreshEnvironmentsAsync()
    {
        try
        {
            var list = await _core.Environments.ListAsync();
            ApplyEnvironments(list);
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
        }
        catch (Exception)
        {
            ShowToast("环境列表读取失败，请重试", UiTone.Danger);
        }
    }

    private async Task SwitchEnvironmentAsync(int index)
    {
        if (_switchingEnvironment)
        {
            RevertEnvironmentSelection();
            return;
        }
        if (index < 0 || index >= _environments.Count)
        {
            RevertEnvironmentSelection();
            return;
        }
        var target = _environments[index];
        if (target.IsActive)
        {
            ApplyEnvironments(_environments.ToList());
            return;
        }
        _switchingEnvironment = true;
        try
        {
            await _core.Environments.SetActiveAsync(target.Id);
            var list = await _core.Environments.ListAsync();
            ApplyEnvironments(list);
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
            RevertEnvironmentSelection();
        }
        catch (Exception)
        {
            ShowToast("环境切换失败，请重试", UiTone.Danger);
            RevertEnvironmentSelection();
        }
        finally
        {
            _switchingEnvironment = false;
        }
    }

    private void RevertEnvironmentSelection()
    {
        var activeIndex = _environments.FindIndex(e => e.IsActive);
        if (activeIndex < 0 && _environments.Count > 0) activeIndex = 0;
        _suppressEnvSelection = true;
        try
        {
            _selectedEnvironmentIndex = activeIndex;
            OnPropertyChanged(nameof(SelectedEnvironmentIndex));
        }
        finally
        {
            _suppressEnvSelection = false;
        }
    }

    private void UpdateActiveTlsSummary()
    {
        var active = ActiveEnvironment;
        var tls = active?.Tls;
        string tlsText;
        if (tls is null || (string.IsNullOrEmpty(tls.CertPath) && string.IsNullOrEmpty(tls.KeyPath) && string.IsNullOrEmpty(tls.CaPath)))
        {
            tlsText = "环境 TLS：未配置";
        }
        else
        {
            tlsText = "环境 TLS：" +
                $"{(string.IsNullOrEmpty(tls.CertPath) ? "未选证书" : "证书已选")} · " +
                $"{(string.IsNullOrEmpty(tls.KeyPath) ? "未选私钥" : "私钥已选")} · " +
                $"{(string.IsNullOrEmpty(tls.CaPath) ? "未选 CA" : "CA 已选")}";
        }
        ActiveTlsSummary =
            $"{tlsText} · 超时 {TimeoutSeconds} 秒 · 跟随重定向 {(FollowRedirects ? "开" : "关")} · 允许不安全证书 {(Insecure ? "开" : "关")}";
    }

    // ---------- 环境编辑器（A-34 ~ A-41） ----------

    private async Task EditActiveEnvironmentAsync()
    {
        if (!CanMutate) return;
        EnvironmentInfo? active;
        try
        {
            active = await _core.Environments.GetActiveAsync();
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
            return;
        }
        catch (Exception)
        {
            ShowToast("环境读取失败，请重试", UiTone.Danger);
            return;
        }
        if (active is null)
        {
            ShowToast("没有活动环境", UiTone.Warning);
            return;
        }
        _tlsPassphrases.TryGetValue(active.Id, out var passphrase);
        EnvEditor.LoadForEdit(active, passphrase);
        Modal = ActiveModal.EnvEditor;
    }

    private void OpenNewEnvironment()
    {
        if (!CanMutate) return;
        EnvEditor.LoadForNew();
        Modal = ActiveModal.EnvEditor;
    }

    private async Task SaveEnvironmentAsync(EnvEditorViewModel editor)
    {
        if (Modal != ActiveModal.EnvEditor || _modalBusy) return;
        _modalBusy = true;
        editor.ClearError();
        try
        {
            var id = await _core.Environments.SaveAsync(editor.BuildSaveInput());
            if (string.IsNullOrEmpty(editor.Passphrase))
            {
                _tlsPassphrases.Remove(id);
            }
            else
            {
                _tlsPassphrases[id] = editor.Passphrase;
            }
            CloseModal();
            await RefreshEnvironmentsAsync();
            ShowToast("环境已保存", UiTone.Success);
        }
        catch (TinyPostException ex)
        {
            editor.SetError(ex.Message);
        }
        catch (Exception)
        {
            editor.SetError("保存环境失败，请重试");
        }
        finally
        {
            _modalBusy = false;
        }
    }

    private async Task DeleteEnvironmentAsync(EnvEditorViewModel editor)
    {
        if (Modal != ActiveModal.EnvEditor || _modalBusy) return;
        if (editor.EditingId is not long id) return;
        _modalBusy = true;
        editor.ClearError();
        try
        {
            await _core.Environments.DeleteAsync(id);
            _tlsPassphrases.Remove(id);
            CloseModal();
            await RefreshEnvironmentsAsync();
            ShowToast("环境已删除", UiTone.Success);
        }
        catch (TinyPostException ex)
        {
            editor.SetError(ex.Message);
        }
        catch (Exception)
        {
            editor.SetError("删除环境失败，请重试");
        }
        finally
        {
            _modalBusy = false;
        }
    }

    private async Task ExportEnvironmentAsync(EnvEditorViewModel editor)
    {
        if (Modal != ActiveModal.EnvEditor) return;
        editor.ClearError();
        try
        {
            var json = await _core.ImportExport.ExportEnvironmentJsonAsync(editor.BuildExportInput());
            var path = await _fileDialog.SaveFileAsync(new SaveFileDialogOptions(
                "导出环境",
                editor.SuggestedExportFileName,
                JsonFilters()));
            if (path is null)
            {
                editor.SetInfo("已取消导出");
                ShowToast("已取消导出");
                return;
            }
            await _core.ImportExport.SaveTextFileAsync(path, json);
            editor.SetInfo("环境已导出");
            ShowToast("环境已导出", UiTone.Success);
        }
        catch (TinyPostException ex)
        {
            editor.SetError(ex.Message);
        }
        catch (Exception)
        {
            editor.SetError("导出环境失败，请重试");
        }
    }

    private async Task PickCertAsync(EnvEditorViewModel editor)
    {
        if (Modal != ActiveModal.EnvEditor) return;
        var path = await PickFileAsync(new OpenFileDialogOptions(
            "选择证书",
            new[] { new FileDialogFilter("证书", new[] { "pem", "crt", "cer" }) }));
        if (path is not null) editor.CertPath = path;
    }

    private async Task PickKeyAsync(EnvEditorViewModel editor)
    {
        if (Modal != ActiveModal.EnvEditor) return;
        var path = await PickFileAsync(new OpenFileDialogOptions(
            "选择私钥",
            new[] { new FileDialogFilter("私钥", new[] { "pem", "key" }) }));
        if (path is not null) editor.KeyPath = path;
    }

    private async Task PickCaAsync(EnvEditorViewModel editor)
    {
        if (Modal != ActiveModal.EnvEditor) return;
        var path = await PickFileAsync(new OpenFileDialogOptions(
            "选择 CA 证书",
            new[] { new FileDialogFilter("证书", new[] { "pem", "crt", "cer" }) }));
        if (path is not null) editor.CaPath = path;
    }

    // ---------- 平台文件对话框辅助 ----------

    private async Task<string?> PickFormFilePathAsync()
    {
        return await PickFileAsync(new OpenFileDialogOptions("选择文件", null));
    }

    private async Task<string?> PickFileAsync(OpenFileDialogOptions options)
    {
        try
        {
            return await _fileDialog.OpenFileAsync(options);
        }
        catch (Exception)
        {
            ShowToast("无法打开文件对话框，请重试", UiTone.Danger);
            return null;
        }
    }
}
