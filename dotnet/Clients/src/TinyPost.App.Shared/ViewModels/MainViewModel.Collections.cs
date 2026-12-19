using TinyPost.App.Shared.Display;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>P-01 侧栏：集合 / 请求项 / 历史 / 拖拽排序 / 参与运行开关。</summary>
public sealed partial class MainViewModel
{
    private bool _initialExpandDone;

    // ---------- 数据应用 ----------

    private void ApplyEnvironments(IReadOnlyList<EnvironmentInfo> environments)
    {
        _environments.Clear();
        _environments.AddRange(environments);

        Environments.Clear();
        foreach (var environment in _environments)
        {
            Environments.Add(new EnvironmentOptionViewModel(environment));
        }

        var activeIndex = _environments.FindIndex(e => e.IsActive);
        if (activeIndex < 0 && _environments.Count > 0) activeIndex = 0;
        _suppressEnvSelection = true;
        try
        {
            _selectedEnvironmentIndex = activeIndex;
            // 首启空库时 ComboBox 在 ItemsSource 填充后可能把 SelectedIndex 重置为 -1；无条件重通知，保证选中项显示
            OnPropertyChanged(nameof(SelectedEnvironmentIndex));
        }
        finally
        {
            _suppressEnvSelection = false;
        }
        UpdateActiveTlsSummary();
    }

    private void ApplyCollections(IReadOnlyList<CollectionInfo> collections)
    {
        _collections.Clear();
        _collections.AddRange(collections);
        _expandedCollectionIds.RemoveWhere(id => _collections.All(c => c.Id != id));
        if (!_initialExpandDone)
        {
            _initialExpandDone = true;
            foreach (var collection in _collections.Take(3))
            {
                _expandedCollectionIds.Add(collection.Id);
            }
        }
        RebuildCollectionNodes();
    }

    private void ApplySavedRequests(IReadOnlyList<SavedRequest> requests)
    {
        _savedRequests.Clear();
        _savedRequests.AddRange(requests);
        if (_selectedRequestId is long selected && _savedRequests.All(r => r.Id != selected))
        {
            _selectedRequestId = null;
        }
        RebuildCollectionNodes();
    }

    private void ApplyHistory(IReadOnlyList<HistoryEntry> history)
    {
        _history.Clear();
        _history.AddRange(history);
        if (_selectedHistoryId is long selected && _history.All(h => h.Id != selected))
        {
            _selectedHistoryId = null;
        }
        RebuildHistoryNodes();
    }

    private void RebuildCollectionNodes()
    {
        var query = SidebarSearch.Trim();
        var searchActive = query.Length > 0;

        var requestsByCollection = _savedRequests
            .Where(r => r.CollectionId.HasValue)
            .GroupBy(r => r.CollectionId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(r => r.SortOrder).ThenBy(r => r.Id).ToList());

        var nodes = new List<CollectionNodeViewModel>();
        foreach (var collection in _collections)
        {
            var all = requestsByCollection.TryGetValue(collection.Id, out var list)
                ? list
                : new List<SavedRequest>();

            var nameMatches = !searchActive || Matches(collection.Name, query);
            var visibleRequests = all
                .Where(r => !searchActive || Matches(r.Name, query) || Matches(r.Url, query))
                .ToList();
            var isVisible = !searchActive || nameMatches || visibleRequests.Count > 0;
            var isExpanded = searchActive || _expandedCollectionIds.Contains(collection.Id);

            var requestNodes = visibleRequests.Select(r => new RequestNodeViewModel(
                r,
                _selectedRequestId == r.Id,
                searchActive,
                query,
                OpenSavedRequest,
                node => _ = RenameSavedRequestAsync(node),
                node => _ = DuplicateSavedRequestAsync(node),
                node => _ = DeleteSavedRequestAsync(node),
                (node, value) => _ = OnRequestRunToggledAsync(node, value),
                () => CanMutate));

            var collectionNode = new CollectionNodeViewModel(
                collection,
                all.Count,
                isExpanded,
                isVisible,
                searchActive,
                requestNodes,
                ToggleCollectionExpand,
                node => _ = RunCollectionAsync(node),
                node => _ = ExportCollectionAsync(node),
                node => _ = RenameCollectionAsync(node),
                node => _ = DeleteCollectionAsync(node),
                () => CanMutate)
            {
                SearchQuery = query,
            };
            nodes.Add(collectionNode);
        }

        Collections.Clear();
        foreach (var node in nodes) Collections.Add(node);

        OnPropertyChanged(nameof(ShowCollectionsEmpty));
        OnPropertyChanged(nameof(ShowCollectionsNoMatch));
    }

    private void RebuildHistoryNodes()
    {
        var query = SidebarSearch.Trim();
        var searchActive = query.Length > 0;

        IEnumerable<HistoryEntry> filtered = _history;
        if (searchActive)
        {
            filtered = _history.Where(e =>
                Matches(e.Method.ToString(), query) ||
                Matches(e.Url, query) ||
                Matches(EnumLabels.HistoryStatusText(e.Status), query) ||
                Matches(EnumLabels.Label(e.StatusKind), query));
        }

        var nodes = filtered
            .Select(e => new HistoryNodeViewModel(
                e,
                _selectedHistoryId == e.Id,
                query,
                OpenHistoryEntry,
                () => CanMutate))
            .ToList();

        History.Clear();
        foreach (var node in nodes) History.Add(node);

        OnPropertyChanged(nameof(ShowHistoryEmpty));
        OnPropertyChanged(nameof(ShowHistoryNoMatch));
    }

    private void ToggleCollectionExpand(CollectionNodeViewModel node)
    {
        if (node.SearchActive) return;
        if (node.IsExpanded)
        {
            _expandedCollectionIds.Remove(node.Id);
            node.SetExpanded(false);
        }
        else
        {
            _expandedCollectionIds.Add(node.Id);
            node.SetExpanded(true);
        }
    }

    private void ExpandCollection(long collectionId)
    {
        _expandedCollectionIds.Add(collectionId);
    }

    // ---------- 刷新 ----------

    private async Task RefreshCollectionsAsync()
    {
        try
        {
            var list = await _core.Collections.ListAsync();
            ApplyCollections(list);
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
        }
        catch (Exception)
        {
            ShowToast("集合列表读取失败，请重试", UiTone.Danger);
        }
    }

    private async Task RefreshSavedRequestsAsync()
    {
        try
        {
            var list = await _core.Collections.ListRequestsAsync(null);
            ApplySavedRequests(list);
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
        }
        catch (Exception)
        {
            ShowToast("请求项读取失败，请重试", UiTone.Danger);
        }
    }

    private async Task RefreshCollectionsAndRequestsAsync()
    {
        await RefreshCollectionsAsync();
        await RefreshSavedRequestsAsync();
    }

    private async Task RefreshHistoryOnTabAsync()
    {
        await RefreshHistoryAsync();
    }

    // ---------- 集合操作（A-04 / A-05 / A-06 / A-07） ----------

    private async Task CreateCollectionAsync()
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var result = await PromptAsync(new PromptDialogModel
            {
                Title = "新建集合",
                HasInput = true,
                InputLabel = "集合名称",
                InputValue = "我的接口",
                ConfirmLabel = "创建",
                CancelLabel = "取消",
            });
            if (result is null) return;
            try
            {
                var created = await _core.Collections.CreateAsync((result.Value ?? "").Trim());
                ExpandCollection(created.Id);
                await RefreshCollectionsAsync();
                ShowToast("集合已创建", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("创建集合失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task RenameCollectionAsync(CollectionNodeViewModel node)
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var result = await PromptAsync(new PromptDialogModel
            {
                Title = "重命名集合",
                HasInput = true,
                InputLabel = "集合名称",
                InputValue = node.Name,
                ConfirmLabel = "重命名",
                CancelLabel = "取消",
            });
            if (result is null) return;
            var next = (result.Value ?? "").Trim();
            if (next == node.Name) return;
            try
            {
                await _core.Collections.RenameAsync(node.Id, next);
                if (Editor.BoundCollectionId == node.Id) Editor.UpdateBoundCollectionName(next);
                await RefreshCollectionsAsync();
                ShowToast("集合已重命名", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("重命名失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task DeleteCollectionAsync(CollectionNodeViewModel node)
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var confirmed = await ConfirmAsync("删除集合", "删除该集合及其全部请求？", "删除", "取消", isDanger: true);
            if (!confirmed) return;
            try
            {
                await _core.Collections.DeleteAsync(node.Id);
                _expandedCollectionIds.Remove(node.Id);
                var selected = _selectedRequestId is long sid
                    ? _savedRequests.FirstOrDefault(r => r.Id == sid)
                    : null;
                if (selected is not null && selected.CollectionId == node.Id) _selectedRequestId = null;
                if (Editor.BoundCollectionId == node.Id) Editor.ClearBinding();
                await RefreshCollectionsAndRequestsAsync();
                ShowToast("集合已删除", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("删除集合失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task ExportCollectionAsync(CollectionNodeViewModel node)
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            try
            {
                var json = await _core.ImportExport.ExportCollectionJsonAsync(node.Id);
                var path = await _fileDialog.SaveFileAsync(
                    new SaveFileDialogOptions("导出集合", $"{node.Name}.json", JsonFilters()));
                if (path is null)
                {
                    ShowToast("已取消导出");
                    return;
                }
                await _core.ImportExport.SaveTextFileAsync(path, json);
                ShowToast("集合已导出", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("导出集合失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }

    // ---------- 请求项操作（A-09 / A-12 / A-13 / A-14 / A-16 / A-15） ----------

    private void OpenSavedRequest(RequestNodeViewModel node)
    {
        if (!CanMutate) return;
        var saved = _savedRequests.FirstOrDefault(r => r.Id == node.Id);
        if (saved is null)
        {
            ShowToast("请求项不存在，已刷新列表", UiTone.Warning);
            _ = RefreshSavedRequestsAsync();
            return;
        }
        _selectedRequestId = saved.Id;
        _selectedHistoryId = null;
        var collectionName = _collections.FirstOrDefault(c => c.Id == saved.CollectionId)?.Name ?? "";
        Editor.LoadDefinition(new RequestDefinition
        {
            Method = saved.Method,
            Url = saved.Url,
            Headers = saved.Headers,
            Body = saved.Body,
            Auth = saved.Auth,
            Query = saved.Query,
            Meta = saved.Meta,
        });
        Editor.SetBinding(saved.Id, saved.CollectionId, saved.Name, collectionName);
        Editor.SetPreviewResponse(null, false);
        Response.Reset();
        RebuildCollectionNodes();
        RebuildHistoryNodes();
    }

    private async Task RenameSavedRequestAsync(RequestNodeViewModel node)
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var result = await PromptAsync(new PromptDialogModel
            {
                Title = "重命名请求",
                HasInput = true,
                InputLabel = "请求名称",
                InputValue = node.Name,
                ConfirmLabel = "重命名",
                CancelLabel = "取消",
            });
            if (result is null) return;
            var next = (result.Value ?? "").Trim();
            if (next == node.Name) return;
            try
            {
                await _core.Collections.RenameRequestAsync(node.Id, next);
                if (Editor.IsBound && Editor.BoundSavedId == node.Id) Editor.UpdateBoundName(next);
                await RefreshSavedRequestsAsync();
                ShowToast("请求已重命名", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("重命名失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task DuplicateSavedRequestAsync(RequestNodeViewModel node)
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var req = _savedRequests.FirstOrDefault(r => r.Id == node.Id);
            if (req is null)
            {
                await RefreshSavedRequestsAsync();
                return;
            }
            if (req.CollectionId is not long collectionId)
            {
                ShowToast("请先把请求放进集合", UiTone.Warning);
                return;
            }
            try
            {
                await _core.Collections.SaveRequestAsync(new SaveRequestInput
                {
                    Id = null,
                    CollectionId = collectionId,
                    Name = $"{req.Name} 副本",
                    Method = req.Method,
                    Url = req.Url,
                    Headers = req.Headers,
                    Body = req.Body,
                    Auth = req.Auth,
                    Query = req.Query,
                    Meta = req.Meta,
                    InsertAfterId = req.Id,
                });
                await RefreshSavedRequestsAsync();
                ShowToast("已复制请求", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("复制请求失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task DeleteSavedRequestAsync(RequestNodeViewModel node)
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var confirmed = await ConfirmAsync("删除请求", $"删除请求「{node.Name}」？", "删除", "取消", isDanger: true);
            if (!confirmed) return;
            try
            {
                await _core.Collections.DeleteRequestAsync(node.Id);
                if (_selectedRequestId == node.Id) _selectedRequestId = null;
                if (Editor.IsBound && Editor.BoundSavedId == node.Id) Editor.ClearBinding();
                await RefreshSavedRequestsAsync();
                ShowToast("请求已删除", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("删除请求失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task OnRequestRunToggledAsync(RequestNodeViewModel node, bool value)
    {
        var req = _savedRequests.FirstOrDefault(r => r.Id == node.Id);
        if (req is null)
        {
            await RefreshSavedRequestsAsync();
            return;
        }
        await SetRunEnabledForRequestAsync(req, value);
    }

    private void OnEditorRunEnabledChangedByUser(object? sender, bool value)
    {
        if (!Editor.IsBound || Editor.BoundSavedId is not long id) return;
        var req = _savedRequests.FirstOrDefault(r => r.Id == id);
        if (req is null) return;
        _ = SetRunEnabledForRequestAsync(req, value);
    }

    private async Task SetRunEnabledForRequestAsync(SavedRequest req, bool value)
    {
        if (req.CollectionId is not long collectionId)
        {
            await RefreshSavedRequestsAsync();
            return;
        }
        if ((req.Meta?.RunEnabled ?? true) == value)
        {
            if (Editor.IsBound && Editor.BoundSavedId == req.Id) Editor.SetRunEnabledSilently(value);
            return;
        }
        if (IsRestoring) return;
        IsMutating = true;
        try
        {
            var oldMeta = req.Meta ?? RequestMeta.Default;
            var meta = new RequestMeta
            {
                BodyMode = oldMeta.BodyMode,
                FormFields = oldMeta.FormFields,
                UrlEncodedFields = oldMeta.UrlEncodedFields,
                Extractors = oldMeta.Extractors,
                RunEnabled = value,
            };
            await _core.Collections.SaveRequestAsync(new SaveRequestInput
            {
                Id = req.Id,
                CollectionId = collectionId,
                Name = req.Name,
                Method = req.Method,
                Url = req.Url,
                Headers = req.Headers,
                Body = req.Body,
                Auth = req.Auth,
                Query = req.Query,
                Meta = meta,
            });
            if (Editor.IsBound && Editor.BoundSavedId == req.Id) Editor.SetRunEnabledSilently(value);
            await RefreshSavedRequestsAsync();
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
            if (Editor.IsBound && Editor.BoundSavedId == req.Id)
            {
                Editor.SetRunEnabledSilently(req.Meta?.RunEnabled ?? true);
            }
            await RefreshSavedRequestsAsync();
        }
        catch (Exception)
        {
            ShowToast("参与运行保存失败", UiTone.Danger);
            if (Editor.IsBound && Editor.BoundSavedId == req.Id)
            {
                Editor.SetRunEnabledSilently(req.Meta?.RunEnabled ?? true);
            }
            await RefreshSavedRequestsAsync();
        }
        finally
        {
            IsMutating = false;
        }
    }

    /// <summary>A-15 拖拽排序：RequestOrder.MoveId 计算新序 → ReorderRequestsAsync（乐观更新，失败重载回滚）。</summary>
    public async Task MoveRequestAsync(long activeId, long overId)
    {
        if (activeId == overId) return;
        if (IsSearchActive)
        {
            ShowToast("清除搜索后再排序", UiTone.Warning);
            return;
        }
        if (!CanMutate) return;
        var active = _savedRequests.FirstOrDefault(r => r.Id == activeId);
        if (active?.CollectionId is not long collectionId) return;
        var over = _savedRequests.FirstOrDefault(r => r.Id == overId);
        if (over?.CollectionId != collectionId) return;

        var ids = _savedRequests
            .Where(r => r.CollectionId == collectionId)
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Id)
            .Select(r => r.Id)
            .ToList();
        var ordered = RequestOrder.MoveId(ids, activeId, overId);
        if (ordered.SequenceEqual(ids)) return;

        // 乐观更新本地顺序
        var orderMap = ordered.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        for (var i = 0; i < _savedRequests.Count; i++)
        {
            var item = _savedRequests[i];
            if (item.CollectionId == collectionId && orderMap.TryGetValue(item.Id, out var order))
            {
                _savedRequests[i] = item with { SortOrder = order };
            }
        }
        RebuildCollectionNodes();

        IsMutating = true;
        try
        {
            await _core.Collections.ReorderRequestsAsync(collectionId, ordered);
            await RefreshSavedRequestsAsync();
        }
        catch (TinyPostException ex)
        {
            ShowToast($"排序保存失败：{ex.Message}", UiTone.Danger);
            await RefreshSavedRequestsAsync();
        }
        catch (Exception)
        {
            ShowToast("排序保存失败，请重试", UiTone.Danger);
            await RefreshSavedRequestsAsync();
        }
        finally
        {
            IsMutating = false;
        }
    }

    // ---------- 历史操作（A-42 / A-43 / A-44） ----------

    private void OpenHistoryEntry(HistoryNodeViewModel node)
    {
        if (!CanMutate) return;
        var entry = _history.FirstOrDefault(h => h.Id == node.Id);
        if (entry is null)
        {
            ShowToast("历史记录不存在，已刷新列表", UiTone.Warning);
            _ = RefreshHistoryAsync();
            return;
        }
        _selectedHistoryId = entry.Id;
        _selectedRequestId = null;
        Editor.LoadDefinition(new RequestDefinition
        {
            Method = entry.Method,
            Url = entry.Url,
            Headers = entry.RequestHeaders,
            Body = entry.RequestBody,
            Auth = entry.Auth,
            Query = entry.Query,
            Meta = entry.Meta,
        });
        Editor.ClearBinding();
        Response.LoadFromHistory(entry);
        Editor.SetPreviewResponse(entry.ResponseBody, false);
        RebuildCollectionNodes();
        RebuildHistoryNodes();
    }

    public async Task RefreshHistoryAsync()
    {
        try
        {
            var list = await _core.History.ListAsync(50);
            if (_selectedHistoryId is long selected && list.All(h => h.Id != selected))
            {
                _selectedHistoryId = null;
            }
            ApplyHistory(list);
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
        }
        catch (Exception)
        {
            ShowToast("历史记录读取失败，请重试", UiTone.Danger);
        }
    }

    private async Task ClearHistoryAsync()
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var confirmed = await ConfirmAsync("清空历史", "清空全部历史记录？", "清空", "取消", isDanger: true);
            if (!confirmed) return;
            try
            {
                await _core.History.ClearAsync();
                _selectedHistoryId = null;
                ApplyHistory(Array.Empty<HistoryEntry>());
                ShowToast("历史已清空", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("清空历史失败，请重试", UiTone.Danger);
            }
        }
        finally
        {
            IsMutating = false;
        }
    }
}
