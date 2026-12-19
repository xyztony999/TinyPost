using TinyPost.App.Shared.Display;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>P-01 请求编辑器：保存/另存/复制 cURL/导入 cURL（P-03）/提取到变量（P-04）。</summary>
public sealed partial class MainViewModel
{
    private async Task SaveCurrentAsync()
    {
        if (!CanMutate) return;
        if (!Editor.IsBound || Editor.BoundSavedId is not long savedId || Editor.BoundCollectionId is not long collectionId)
        {
            await SaveAsAsync();
            return;
        }
        IsMutating = true;
        try
        {
            await PersistCurrentRequestAsync(savedId, collectionId, Editor.BoundName, overwrite: true);
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task SaveAsAsync()
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            if (_collections.Count == 0)
            {
                var createResult = await PromptAsync(new PromptDialogModel
                {
                    Title = "先创建一个集合",
                    HasInput = true,
                    InputLabel = "集合名称",
                    InputValue = "我的接口",
                    ConfirmLabel = "创建",
                    CancelLabel = "取消",
                });
                if (createResult is null) return;
                try
                {
                    var created = await _core.Collections.CreateAsync((createResult.Value ?? "").Trim());
                    ExpandCollection(created.Id);
                    await RefreshCollectionsAsync();
                }
                catch (TinyPostException ex)
                {
                    ShowToast(ex.Message, UiTone.Danger);
                    return;
                }
                catch (Exception)
                {
                    ShowToast("创建集合失败，请重试", UiTone.Danger);
                    return;
                }
            }

            IReadOnlyList<CollectionInfo> latest;
            try
            {
                latest = await _core.Collections.ListAsync();
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
                return;
            }
            catch (Exception)
            {
                ShowToast("集合列表读取失败，请重试", UiTone.Danger);
                return;
            }
            ApplyCollections(latest);
            if (latest.Count == 0) return;

            var defaultIndex = 0;
            if (Editor.BoundCollectionId is long boundCollectionId)
            {
                for (var i = 0; i < latest.Count; i++)
                {
                    if (latest[i].Id == boundCollectionId)
                    {
                        defaultIndex = i;
                        break;
                    }
                }
            }
            var defaultName = !string.IsNullOrWhiteSpace(Editor.BoundName)
                ? Editor.BoundName
                : DisplayFormats.MethodAndUrl(Editor.Method, Editor.Url).Trim();

            var result = await PromptAsync(new PromptDialogModel
            {
                Title = "另存为请求",
                HasChoice = true,
                ChoiceLabel = "目标集合",
                ChoiceOptions = latest.Select(c => c.Name).ToList(),
                SelectedChoiceIndex = defaultIndex,
                HasInput = true,
                InputLabel = "请求名称",
                InputValue = defaultName,
                ConfirmLabel = "保存",
                CancelLabel = "取消",
            });
            if (result is null) return;
            if (result.ChoiceIndex < 0 || result.ChoiceIndex >= latest.Count)
            {
                ShowToast("请选择目标集合", UiTone.Warning);
                return;
            }
            var target = latest[result.ChoiceIndex];
            var name = string.IsNullOrWhiteSpace(result.Value) ? defaultName : result.Value.Trim();
            await PersistCurrentRequestAsync(null, target.Id, name, overwrite: false);
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task<bool> PersistCurrentRequestAsync(long? id, long collectionId, string? name, bool overwrite)
    {
        var definition = Editor.BuildDefinition();
        var finalName = string.IsNullOrWhiteSpace(name)
            ? DisplayFormats.MethodAndUrl(definition.Method, definition.Url).Trim()
            : name;
        try
        {
            var saved = await _core.Collections.SaveRequestAsync(new SaveRequestInput
            {
                Id = id,
                CollectionId = collectionId,
                Name = finalName,
                Method = definition.Method,
                Url = definition.Url,
                Headers = definition.Headers,
                Body = definition.Body,
                Auth = definition.Auth,
                Query = definition.Query,
                Meta = definition.Meta,
            });
            _selectedRequestId = saved.Id;
            _selectedHistoryId = null;
            ExpandCollection(saved.CollectionId ?? collectionId);
            await RefreshSavedRequestsAsync();
            var collectionName = _collections.FirstOrDefault(c => c.Id == (saved.CollectionId ?? collectionId))?.Name ?? "";
            Editor.SetBinding(saved.Id, saved.CollectionId, saved.Name, collectionName);
            if (SelectedSidebarTabIndex != 0) SelectedSidebarTabIndex = 0;
            RebuildCollectionNodes();
            RebuildHistoryNodes();
            ShowToast(overwrite ? "已覆盖保存" : "已保存到集合", UiTone.Success);
            return true;
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
            return false;
        }
        catch (Exception)
        {
            ShowToast("保存请求失败，请重试", UiTone.Danger);
            return false;
        }
    }

    // ---------- A-27 复制 cURL ----------

    private async Task CopyCurlAsync()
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
            ShowToast("读取激活环境失败，请重试", UiTone.Danger);
            return;
        }

        try
        {
            IReadOnlyDictionary<string, string> variables = active is null
                ? new Dictionary<string, string>()
                : VariableRenderer.ToMap(active.Variables);

            var definition = Editor.BuildDefinition();
            var skipBody = definition.Method is HttpMethod.GET or HttpMethod.HEAD;

            var headers = definition.Headers
                .Where(h => !string.IsNullOrWhiteSpace(h.Key) && h.Enabled)
                .Select(h => new HeaderItem(
                    VariableRenderer.Render(h.Key, variables),
                    VariableRenderer.Render(h.Value, variables),
                    true))
                .ToList();
            headers = AuthApplier.Apply(headers, definition.Auth, variables).ToList();

            var url = VariableRenderer.Render(definition.Url.Trim(), variables);
            var body = skipBody ? "" : VariableRenderer.Render(definition.Body, variables);
            var bodyMode = skipBody ? BodyMode.Raw : definition.Meta.BodyMode;
            var formFields = skipBody
                ? new List<FormField>()
                : definition.Meta.FormFields
                    .Where(f => f.Enabled && !string.IsNullOrWhiteSpace(f.Key))
                    .Select(f => new FormField(
                        VariableRenderer.Render(f.Key, variables),
                        f.Type,
                        VariableRenderer.Render(f.Value, variables),
                        string.IsNullOrEmpty(f.FileName) ? null : VariableRenderer.Render(f.FileName, variables),
                        string.IsNullOrEmpty(f.ContentType) ? null : VariableRenderer.Render(f.ContentType, variables),
                        true))
                    .ToList();
            var urlEncodedFields = skipBody
                ? new List<UrlEncodedField>()
                : definition.Meta.UrlEncodedFields
                    .Where(f => f.Enabled && !string.IsNullOrWhiteSpace(f.Key))
                    .Select(f => new UrlEncodedField(
                        VariableRenderer.Render(f.Key, variables),
                        VariableRenderer.Render(f.Value, variables),
                        true))
                    .ToList();

            var curl = CurlBuilder.Build(new CurlExportInput
            {
                Method = definition.Method,
                Url = url,
                Headers = headers,
                Body = body,
                BodyMode = bodyMode,
                FormFields = formFields,
                UrlEncodedFields = urlEncodedFields,
            });

            try
            {
                await _clipboard.SetTextAsync(curl);
                ShowToast("已复制 cURL", UiTone.Success);
            }
            catch (Exception)
            {
                ShowToast("复制失败", UiTone.Danger);
            }
        }
        catch (Exception)
        {
            ShowToast("复制失败", UiTone.Danger);
        }
    }

    // ---------- A-28 导入 cURL（P-03） ----------

    private void OpenCurlImport()
    {
        if (!CanMutate) return;
        CurlImport.Reset();
        Modal = ActiveModal.CurlImport;
    }

    private async Task SubmitCurlImportAsync()
    {
        if (Modal != ActiveModal.CurlImport || _modalBusy) return;
        _modalBusy = true;
        try
        {
            CurlImport.ClearError();
            ParsedCurl parsed;
            try
            {
                parsed = CurlParser.Parse(CurlImport.Command ?? "");
            }
            catch (TinyPostException ex)
            {
                CurlImport.SetError(ex.Message);
                return;
            }
            catch (Exception)
            {
                CurlImport.SetError("导入失败，请检查 curl 命令后重试");
                return;
            }

            if (parsed.Insecure)
            {
                var next = new AppSettings(_settings.TimeoutMs, true, _settings.FollowRedirects);
                try
                {
                    await _core.Settings.SaveAsync(next);
                }
                catch (TinyPostException ex)
                {
                    CurlImport.SetError(ex.Message);
                    return;
                }
                catch (Exception)
                {
                    CurlImport.SetError("设置保存失败，请重试");
                    return;
                }
                _settings = next;
                _suppressSettingsSave = true;
                try
                {
                    SetInsecureCore(true);
                }
                finally
                {
                    _suppressSettingsSave = false;
                }
                UpdateActiveTlsSummary();
            }

            Editor.LoadFromCurl(parsed);
            CloseModal();
            ShowToast(
                parsed.Insecure ? "已导入 cURL，并允许不安全证书" : "已导入 cURL",
                UiTone.Success);
        }
        finally
        {
            _modalBusy = false;
        }
    }

    // ---------- A-25 手动提取到变量（P-04） ----------

    private void OpenExtractDialog()
    {
        if (!(CanMutate && Response.CanExtract)) return;
        ExtractDialog.Reset();
        Modal = ActiveModal.Extract;
    }

    private async Task SubmitExtractAsync()
    {
        if (Modal != ActiveModal.Extract || _modalBusy) return;
        var payload = Response.Payload;
        if (payload is null)
        {
            CloseModal();
            return;
        }
        _modalBusy = true;
        ExtractDialog.ClearError();
        try
        {
            var hits = await _core.Requests.ExtractToActiveEnvironmentAsync(
                new ExtractionInput(
                    payload.Body ?? "",
                    new[] { new ExtractRule(ExtractDialog.Path, ExtractDialog.Variable, true) }));
            Response.SetExtractionHits(hits);
            await RefreshEnvironmentsAsync();
            var first = hits.FirstOrDefault();
            if (first is not null && first.Ok)
            {
                ShowToast($"已写入 {first.Variable}", UiTone.Success);
            }
            CloseModal();
        }
        catch (TinyPostException ex)
        {
            ExtractDialog.SetError(ex.Message);
        }
        catch (Exception)
        {
            ExtractDialog.SetError("提取失败，请重试");
        }
        finally
        {
            _modalBusy = false;
        }
    }
}
